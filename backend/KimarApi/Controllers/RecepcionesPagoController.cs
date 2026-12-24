using System.Security.Claims;
using KimarApi.Data;
using KimarApi.Models;
using KimarApi.Models.Entities;
using KimarApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KimarApi.Controllers;

public record RecepcionFoto(string ContentType, string ContenidoBase64);
public record NuevaRecepcion(Guid OperacionId, Guid ClienteId, DateOnly Fecha, decimal Monto, string FormaPago, string? Observaciones, RecepcionFoto? Foto, TimeOnly? Hora = null, List<RecepcionFoto>? Archivos = null, Guid? GrupoId = null);
public record ConfirmarRecepcion(string? Version = null, List<AplicacionPagoRequest>? Imputaciones = null, Guid? PagoExistenteId = null, Guid[]? Coincidencias = null);
public record AnularRecepcion(string Motivo);

[ApiController, Route("api/recepciones-pago"), Authorize(Roles = Roles.Comercial)]
public class RecepcionesPagoController(KimarDbContext db) : ControllerBase
{
    private Guid UsuarioId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool Gestion => User.FindFirst("rol")?.Value is "admin" or "gestor";
    private IQueryable<RecepcionPago> Consulta => db.RecepcionesPago.Where(r => Gestion || r.ReceptorId == UsuarioId);
    private object Map(RecepcionPago r) => new { r.Id, r.Numero, r.ClienteId, r.GrupoId, r.ClienteNombre, r.ReceptorId, r.ReceptorNombre, r.Fecha, r.Hora, r.Creado, r.Monto, r.FormaPago, r.Observaciones, r.Estado, r.ConfirmadorNombre, r.Confirmado, r.AnuladorNombre, r.Anulado, r.MotivoAnulacion, r.PagoId, pagoAnulado = db.PagosCliente.Any(p => p.Id == r.PagoId && p.AnuladoEn != null), tieneFoto = r.Foto != null || db.RecepcionPagoArchivos.Any(a => a.RecepcionPagoId == r.Id) };
    private async Task Bloquear() => await db.Database.ExecuteSqlRawAsync("LOCK TABLE \"Ventas\", \"ItemsVenta\", \"Cobranzas\", \"Vendedores\", \"PagosCliente\", \"RecepcionesPago\" IN SHARE ROW EXCLUSIVE MODE");

    private static string Version(List<Cobranza> deudas) => ComisionService.Hash(deudas.OrderBy(c => c.Id).Select(c => new { c.Id, saldo = CobranzaRules.Saldo(c) }));

    [HttpGet]
    public async Task<IActionResult> Listar(string estado = "pendiente", Guid? clienteId = null, Guid? receptorId = null, string? medio = null, DateOnly? desde = null, DateOnly? hasta = null, long? numero = null, string? confirmador = null, int pagina = 1)
    {
        if (pagina < 1 || desde > hasta || estado is not ("pendiente" or "historial" or "confirmado" or "anulado")) return BadRequest(new { error = "Revisá los filtros." });
        var q = Consulta.AsNoTracking();
        var pendienteGeneral = await q.Where(r => r.Estado == "pendiente").SumAsync(r => r.Monto);
        q = q.Where(r => estado == "historial" ? r.Estado != "pendiente" : r.Estado == estado);
        if (clienteId.HasValue) q = q.Where(r => r.ClienteId == clienteId || r.GrupoId == clienteId);
        if (receptorId.HasValue) q = q.Where(r => r.ReceptorId == receptorId);
        if (!string.IsNullOrEmpty(medio)) q = q.Where(r => r.FormaPago == medio);
        if (desde.HasValue) q = q.Where(r => r.Fecha >= desde);
        if (hasta.HasValue) q = q.Where(r => r.Fecha <= hasta);
        if (numero.HasValue) q = q.Where(r => r.Numero == numero);
        if (!string.IsNullOrWhiteSpace(confirmador)) q = q.Where(r => r.ConfirmadorNombre != null && r.ConfirmadorNombre.Contains(confirmador));
        var total = await q.CountAsync();
        var vigentes = q.Where(r => !db.PagosCliente.Any(p => p.Id == r.PagoId && p.AnuladoEn != null));
        var importe = await vigentes.SumAsync(r => r.Monto);
        var medios = await vigentes.GroupBy(r => r.FormaPago).Select(g => new { medio = g.Key, importe = g.Sum(r => r.Monto) }).ToListAsync();
        var orden = estado == "pendiente" ? q.OrderBy(r => r.Fecha).ThenBy(r => r.Numero) : q.OrderByDescending(r => r.Confirmado ?? r.Anulado ?? r.Creado).ThenByDescending(r => r.Numero);
        // Do not load photo payloads for lists.
        var items = await orden.Skip((pagina - 1) * 30).Take(30).Select(r => new { r.Id, r.Numero, r.ClienteId, r.GrupoId, r.ClienteNombre, r.ReceptorId, r.ReceptorNombre, r.Fecha, r.Hora, r.Creado, r.Monto, r.FormaPago, r.Estado, r.ConfirmadorNombre, r.Confirmado, r.AnuladorNombre, r.Anulado, r.MotivoAnulacion, r.PagoId, pagoAnulado = db.PagosCliente.Any(p => p.Id == r.PagoId && p.AnuladoEn != null), tieneFoto = r.Foto != null || db.RecepcionPagoArchivos.Any(a => a.RecepcionPagoId == r.Id) }).ToListAsync();
        var receptores = await Consulta.Select(r => new { id = r.ReceptorId, nombre = r.ReceptorNombre }).Distinct().ToListAsync();
        return Ok(new { total, pagina, importe, pendienteGeneral, medios, items, receptores });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Detalle(Guid id) { var r = await Consulta.SingleOrDefaultAsync(r => r.Id == id); return r == null ? NotFound() : Ok(Map(r)); }

    [HttpPost, RequestSizeLimit(115000000)]
    public async Task<IActionResult> Crear(NuevaRecepcion req)
    {
        if (req.OperacionId == Guid.Empty || req.Fecha == default || req.Fecha > ComisionService.Hoy || req.Monto <= 0 || req.Monto != decimal.Round(req.Monto, 2) || req.Monto > 9999999999999999.99m || req.FormaPago is not ("efectivo" or "cheque" or "transferencia") || req.Observaciones?.Length > 500) return BadRequest(new { error = "Revisá fecha, importe y medio de pago." });
        var entradas = req.Archivos ?? (req.Foto == null ? new List<RecepcionFoto>() : [req.Foto]);
        if (req.Archivos != null && req.Foto != null || entradas.Count > 10) return BadRequest(new { error = "Adjuntá hasta 10 archivos." });
        var archivos = new List<RecepcionPagoArchivo>();
        foreach (var entrada in entradas) {
            byte[] foto;
            if (entrada.ContentType is not ("application/pdf" or "image/jpeg" or "image/png" or "image/webp") || string.IsNullOrEmpty(entrada.ContenidoBase64) || entrada.ContenidoBase64.Length > 11200000) return BadRequest(new { error = "Adjuntá PDF, JPG, PNG o WebP de hasta 8 MB." });
            try { foto = Convert.FromBase64String(entrada.ContenidoBase64); } catch (FormatException) { return BadRequest(new { error = "Archivo inválido." }); }
            var valida = entrada.ContentType switch {
                "application/pdf" => foto.AsSpan().StartsWith("%PDF-"u8) && foto.AsSpan().LastIndexOf("%%EOF"u8) > 5,
                "image/jpeg" => foto.Length > 3 && foto[0] == 255 && foto[1] == 216 && foto[2] == 255,
                "image/png" => foto.Length > 8 && foto.AsSpan(0, 8).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10}),
                "image/webp" => foto.Length > 12 && System.Text.Encoding.ASCII.GetString(foto, 0, 4) == "RIFF" && System.Text.Encoding.ASCII.GetString(foto, 8, 4) == "WEBP",
                _ => false
            };
            if (!valida) return BadRequest(new { error = "El contenido no corresponde a un archivo admitido." });
            if (foto.Length == 0 || foto.Length > 8 * 1024 * 1024) return BadRequest(new { error = "Archivo inválido o demasiado grande." });
            archivos.Add(new RecepcionPagoArchivo { Orden = archivos.Count, ContentType = entrada.ContentType, Contenido = foto });
        }
        await using var tx = await db.Database.BeginTransactionAsync(); await Bloquear();
        var huella = req.GrupoId == null && req.Hora == null && req.Archivos == null
            ? ComisionService.Hash(new { req.OperacionId, req.ClienteId, req.Fecha, req.Monto, req.FormaPago, req.Observaciones, req.Foto })
            : req.GrupoId == null
                ? ComisionService.Hash(new { req.OperacionId, req.ClienteId, req.Fecha, req.Monto, req.FormaPago, req.Observaciones, req.Foto, req.Hora, req.Archivos })
                : ComisionService.Hash(req);
        var previo = await db.RecepcionesPago.SingleOrDefaultAsync(r => r.OperacionId == req.OperacionId);
        if (previo != null) return previo.ReceptorId == UsuarioId && previo.Huella == huella ? Ok(Map(previo)) : Conflict(new { error = "Operación registrada con otros datos." });
        var cliente = await db.Clientes.SingleOrDefaultAsync(c => c.Id == req.ClienteId && c.Activo);
        if (req.GrupoId != null && !Gestion) return Forbid();
        var grupo = req.GrupoId == null ? null : await db.GruposCobranza.SingleOrDefaultAsync(g => g.Id == req.GrupoId && g.Miembros.Any(m => m.Hasta == null));
        if (req.GrupoId != null ? grupo == null : cliente == null) return BadRequest(new { error = "Cliente no disponible." });
        if (User.FindFirst("rol")?.Value == "vendedor" && !await db.Vendedores.AnyAsync(v => v.UsuarioId == UsuarioId && v.Id == cliente!.VendedorId)) return Forbid();
        var r = new RecepcionPago { Numero = (await db.RecepcionesPago.MaxAsync(r => (long?)r.Numero) ?? 0) + 1, OperacionId = req.OperacionId, Huella = huella, GrupoId = grupo?.Id, ClienteId = grupo == null ? cliente!.Id : null, ClienteNombre = grupo?.Nombre ?? cliente!.Nombre, ReceptorId = UsuarioId, ReceptorNombre = await db.Usuarios.Where(u => u.Id == UsuarioId).Select(u => u.Nombre).SingleAsync(), Fecha = req.Fecha, Hora = req.Hora ?? TimeOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "America/Argentina/Buenos_Aires")), Monto = req.Monto, FormaPago = req.FormaPago, Observaciones = req.Observaciones, Foto = null, FotoContentType = null };
        db.RecepcionesPago.Add(r);
        foreach (var archivo in archivos) { archivo.RecepcionPagoId = r.Id; db.RecepcionPagoArchivos.Add(archivo); }
        await db.SaveChangesAsync(); await tx.CommitAsync(); return Ok(Map(r));
    }

    [HttpGet("{id:guid}/foto")]
    public async Task<IActionResult> Foto(Guid id) { var r = await Consulta.SingleOrDefaultAsync(r => r.Id == id); return r?.Foto == null ? NotFound() : Ok(new { contentType = r.FotoContentType, contenidoBase64 = Convert.ToBase64String(r.Foto) }); }

    [HttpGet("{id:guid}/archivos")]
    public async Task<IActionResult> Archivos(Guid id) {
        if (!await Consulta.AnyAsync(r => r.Id == id)) return NotFound();
        var archivos = await db.RecepcionPagoArchivos.Where(a => a.RecepcionPagoId == id).OrderBy(a => a.Orden).Select(a => new { a.Id, a.ContentType }).ToListAsync();
        var legacy = await Consulta.Where(r => r.Id == id && r.Foto != null).Select(r => new { r.Id, ContentType = r.FotoContentType! }).SingleOrDefaultAsync();
        if (legacy != null) archivos.Insert(0, legacy);
        return Ok(archivos);
    }

    [HttpGet("{id:guid}/archivos/{archivoId:guid}")]
    public async Task<IActionResult> Archivo(Guid id, Guid archivoId) {
        if (!await Consulta.AnyAsync(r => r.Id == id)) return NotFound();
        if (id == archivoId) return await Foto(id);
        var a = await db.RecepcionPagoArchivos.SingleOrDefaultAsync(a => a.Id == archivoId && a.RecepcionPagoId == id);
        return a == null ? NotFound() : Ok(new { a.ContentType, contenidoBase64 = Convert.ToBase64String(a.Contenido) });
    }

    [HttpGet("{id:guid}/pdf")]
    public async Task<IActionResult> Pdf(Guid id) { var r = await Consulta.SingleOrDefaultAsync(r => r.Id == id); return r == null ? NotFound() : File(RecepcionPagoPdf.Render(r), "application/pdf", $"Kimar-RP-{r.Numero:D8}.pdf"); }

    [HttpPost("{id:guid}/previsualizar"), Authorize(Roles = Roles.Gestion)]
    public async Task<IActionResult> Preview(Guid id) {
        var r = await db.RecepcionesPago.SingleOrDefaultAsync(r => r.Id == id);
        if (r == null) return NotFound();
        var deudas = await Cuentas.Deudas(db, r.ClienteId, r.GrupoId); var restante = r.Monto;
        var filas = CobranzaRules.OrdenarPendientes(deudas).Select(c => { var saldo = CobranzaRules.Saldo(c); var aplicar = Math.Min(restante, saldo); restante -= aplicar; return CobranzaRules.Fila(c, saldo, aplicar); }).ToList();
        var existentes = await Cuentas.Coincidencias(db, r.ClienteId, r.GrupoId, r.Monto, r.Fecha, r.FormaPago).Select(p => new { p.Id, p.Fecha, p.Monto }).ToListAsync();
        return Ok(new { version = Version(deudas), deudas = filas, saldoAFavor = restante, existentes });
    }

    [HttpPost("{id:guid}/confirmar"), Authorize(Roles = Roles.Gestion)]
    public async Task<IActionResult> Confirmar(Guid id, ConfirmarRecepcion req) {
        await using var tx = await db.Database.BeginTransactionAsync(); await Bloquear();
        var r = await db.RecepcionesPago.SingleOrDefaultAsync(r => r.Id == id);
        if (r == null) return NotFound();
        if (r.Estado == "confirmado") return Ok(Map(r));
        if (r.Estado != "pendiente") return Conflict(new { error = "La recepción está anulada." });
        if (req.Imputaciones?.Count > 0 || req.PagoExistenteId.HasValue) return BadRequest(new { error = "La distribucion se realiza desde Cobranzas. Actualiza la pantalla para confirmar solo el ingreso." });
        var coincidencias = await Cuentas.Coincidencias(db, r.ClienteId, r.GrupoId, r.Monto, r.Fecha, r.FormaPago).Select(p => p.Id).ToListAsync();
        if (coincidencias.Except(req.Coincidencias ?? []).Any())
            return Conflict(new { error = "Posible pago duplicado. Revisá las coincidencias antes de confirmar." });
        var pago = new PagoCliente { DuplicadoConfirmado = coincidencias.Count > 0, OperacionId = Guid.NewGuid(), Huella = ComisionService.Hash(req), ClienteId = r.ClienteId, GrupoId = r.GrupoId, UsuarioId = UsuarioId, Fecha = r.Fecha, FechaIngreso = ComisionService.Hoy, Monto = r.Monto, FormaPago = r.FormaPago, Observaciones = r.Observaciones };
        db.PagosCliente.Add(pago); r.PagoId = pago.Id;
        r.Estado = "confirmado"; r.Confirmado = DateTime.UtcNow; r.ConfirmadorId = UsuarioId; r.ConfirmadorNombre = await db.Usuarios.Where(u => u.Id == UsuarioId).Select(u => u.Nombre).SingleAsync();
        await db.SaveChangesAsync();
        await tx.CommitAsync(); return Ok(Map(r));
    }

    [HttpPost("{id:guid}/anular")]
    public async Task<IActionResult> Anular(Guid id, AnularRecepcion req) {
        if (string.IsNullOrWhiteSpace(req.Motivo) || req.Motivo.Length > 500) return BadRequest(new { error = "Ingresá un motivo de hasta 500 caracteres." });
        await using var tx = await db.Database.BeginTransactionAsync(); await Bloquear();
        var r = await Consulta.SingleOrDefaultAsync(r => r.Id == id);
        if (r == null) return NotFound();
        if (r.Estado == "anulado") return Ok(Map(r));
        if (r.Estado != "pendiente") return Conflict(new { error = "La recepción ya fue confirmada." });
        r.Estado = "anulado"; r.Anulado = DateTime.UtcNow; r.AnuladorId = UsuarioId; r.AnuladorNombre = await db.Usuarios.Where(u => u.Id == UsuarioId).Select(u => u.Nombre).SingleAsync(); r.MotivoAnulacion = req.Motivo.Trim();
        await db.SaveChangesAsync(); await tx.CommitAsync(); return Ok(Map(r));
    }
}
