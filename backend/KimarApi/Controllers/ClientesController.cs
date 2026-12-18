using System.Security.Claims;
using KimarApi.Data;
using KimarApi.Models;
using KimarApi.Models.DTOs;
using KimarApi.Models.Entities;
using KimarApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KimarApi.Controllers;

[ApiController]
[Route("api/clientes")]
[Authorize]
public class ClientesController(KimarDbContext db) : ControllerBase
{
    const string ErrorEmails = "Ingresá hasta 4 direcciones de correo válidas, separadas por comas.";
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] Guid? vendedorId)
    {
        var rol = User.FindFirst("rol")?.Value;
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? Guid.Empty.ToString());

        var query = db.Clientes
            .Include(c => c.Vendedor)
            .Where(c => c.Activo)
            .AsQueryable();

        if (rol == "vendedor")
        {
            var vendedor = await db.Vendedores.FirstOrDefaultAsync(v => v.UsuarioId == userId);
            query = vendedor is null ? query.Where(c => false) : query.Where(c => c.VendedorId == vendedor.Id);
        }
        else if (vendedorId.HasValue)
        {
            query = query.Where(c => c.VendedorId == vendedorId);
        }

        var list = await query
            .OrderBy(c => c.Nombre)
            .Select(c => new ClienteDto(
                c.Id, c.Nombre, c.Calle, c.Altura, c.Localidad, c.Provincia,
                c.Telefono1, c.Telefono2, c.Email, c.Cuit,
                c.VendedorId, c.Vendedor != null ? c.Vendedor.Nombre : null,
                c.Activo, c.FechaCreacion, c.RequiereFactura, c.RazonSocial, c.DomicilioFiscal, c.CondicionIva, c.DiasPlazoPago, c.CodigoPostal, c.DireccionesAlternativas))
            .ToListAsync();

        return Ok(list);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var c = await db.Clientes.Include(x => x.Vendedor).FirstOrDefaultAsync(x => x.Id == id);
        if (c is null) return NotFound();
        if (User.FindFirst("rol")?.Value == "vendedor")
        {
            var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
            if (!await db.Vendedores.AnyAsync(v => v.UsuarioId == userId && v.Id == c.VendedorId)) return NotFound();
        }
        return Ok(new ClienteDto(c.Id, c.Nombre, c.Calle, c.Altura, c.Localidad, c.Provincia,
            c.Telefono1, c.Telefono2, c.Email, c.Cuit,
            c.VendedorId, c.Vendedor?.Nombre, c.Activo, c.FechaCreacion, c.RequiereFactura, c.RazonSocial, c.DomicilioFiscal, c.CondicionIva, c.DiasPlazoPago, c.CodigoPostal, c.DireccionesAlternativas));
    }

    [HttpPost]
    [Authorize(Roles = Roles.Gestion + "," + Roles.Encargado)]
    public async Task<IActionResult> Create([FromBody] CreateClienteRequest req)
    {
        if (req.DiasPlazoPago < 0 || req.DiasPlazoPago > 3650) return BadRequest(new { error = "El plazo debe ser entre 0 y 3650 días." });
        var emails = Destinatarios.Normalizar(req.Email, 4);
        if (!string.IsNullOrWhiteSpace(req.Email) && emails == null) return BadRequest(new { error = ErrorEmails });
        var cliente = new Cliente
        {
            DiasPlazoPago = req.DiasPlazoPago,
            Nombre = req.Nombre,
            DireccionesAlternativas = DireccionesEntrega.Normalizar(req.DireccionesAlternativas),
            RequiereFactura = req.RequiereFactura, RazonSocial = string.IsNullOrWhiteSpace(req.RazonSocial) ? req.Nombre : req.RazonSocial.Trim(), DomicilioFiscal = req.DomicilioFiscal, CondicionIva = req.CondicionIva,
            Calle = req.Calle,
            Altura = req.Altura,
            CodigoPostal = req.CodigoPostal,
            Localidad = req.Localidad,
            Provincia = req.Provincia,
            Telefono1 = req.Telefono1,
            Telefono2 = req.Telefono2,
            Email = emails,
            Cuit = req.Cuit,
            VendedorId = req.VendedorId
        };
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id = cliente.Id },
            new ClienteDto(cliente.Id, cliente.Nombre, cliente.Calle, cliente.Altura, cliente.Localidad,
                cliente.Provincia, cliente.Telefono1, cliente.Telefono2, cliente.Email, cliente.Cuit,
                cliente.VendedorId, null, cliente.Activo, cliente.FechaCreacion, cliente.RequiereFactura, cliente.RazonSocial, cliente.DomicilioFiscal, cliente.CondicionIva, cliente.DiasPlazoPago, cliente.CodigoPostal, cliente.DireccionesAlternativas));
    }

    [HttpPut("{id}")]
    [Authorize(Roles = Roles.Gestion + "," + Roles.Encargado)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateClienteRequest req)
    {
        var c = await db.Clientes.FindAsync(id);
        if (c is null) return NotFound();

        if (req.Activo.HasValue && req.Activo != c.Activo && User.FindFirst("rol")?.Value == Roles.Encargado) return Forbid();
        if (req.DiasPlazoPago is < 0 or > 3650) return BadRequest(new { error = "El plazo debe ser entre 0 y 3650 días." });
        if (req.DiasPlazoPago.HasValue) c.DiasPlazoPago = req.DiasPlazoPago.Value;
        if (req.RequiereFactura.HasValue) c.RequiereFactura = req.RequiereFactura.Value;
        var usarNombre = string.IsNullOrWhiteSpace(c.RazonSocial) || c.RazonSocial == c.Nombre;
        if (req.Nombre is not null) c.Nombre = req.Nombre;
        if (req.RazonSocial is not null)
            c.RazonSocial = string.IsNullOrWhiteSpace(req.RazonSocial) ? c.Nombre : req.RazonSocial.Trim();
        else if (usarNombre)
            c.RazonSocial = c.Nombre;
        if (req.DomicilioFiscal is not null) c.DomicilioFiscal = req.DomicilioFiscal;
        if (req.CondicionIva.HasValue) c.CondicionIva = req.CondicionIva;
        if (req.DireccionesAlternativas is not null) c.DireccionesAlternativas = DireccionesEntrega.Normalizar(req.DireccionesAlternativas);
        if (req.Calle is not null) c.Calle = req.Calle;
        if (req.Altura is not null) c.Altura = req.Altura;
        if (req.CodigoPostal is not null) c.CodigoPostal = req.CodigoPostal;
        if (req.Localidad is not null) c.Localidad = req.Localidad;
        if (req.Provincia is not null) c.Provincia = req.Provincia;
        if (req.Telefono1 is not null) c.Telefono1 = req.Telefono1;
        if (req.Telefono2 is not null) c.Telefono2 = req.Telefono2;
        if (req.Email is not null && req.Email != c.Email)
        {
            var emails = Destinatarios.Normalizar(req.Email, 4);
            if (!string.IsNullOrWhiteSpace(req.Email) && emails == null) return BadRequest(new { error = ErrorEmails });
            c.Email = emails;
        }
        if (req.Cuit is not null) c.Cuit = req.Cuit;
        if (req.VendedorId.HasValue) c.VendedorId = req.VendedorId;
        if (req.Activo.HasValue) c.Activo = req.Activo.Value;

        await db.SaveChangesAsync();
        return Ok(new ClienteDto(c.Id, c.Nombre, c.Calle, c.Altura, c.Localidad, c.Provincia,
            c.Telefono1, c.Telefono2, c.Email, c.Cuit, c.VendedorId, null, c.Activo, c.FechaCreacion, c.RequiereFactura, c.RazonSocial, c.DomicilioFiscal, c.CondicionIva, c.DiasPlazoPago, c.CodigoPostal, c.DireccionesAlternativas));
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "admin")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var c = await db.Clientes.FindAsync(id);
        if (c is null) return NotFound();
        c.Activo = false;
        await db.SaveChangesAsync();
        return NoContent();
    }
}
