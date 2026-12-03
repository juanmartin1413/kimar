using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using KimarApi.Data;
using KimarApi.Models.DTOs;
using KimarApi.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace KimarApi.Services.Facturacion;

public record PerfilFiscalDisponible(string EmisorId, string Ambiente, EmisorFiscal? Emisor, string? Error);
public record CambiarConfiguracionFiscalRequest(string Ambiente, Guid Version,
    string CuitConfirmado, int PuntoVentaConfirmado, bool ConfirmarProduccion = false);
public record AdministracionFiscalDto(string EmisorId, string Ambiente, Guid Version, List<PerfilFiscalDisponible> Perfiles);

public class ConfiguracionFiscalService(KimarDbContext db, FiscalConfig config, IArcaClient arca)
{
    public AdministracionFiscalDto Obtener()
    {
        var actual = config.Seleccion;
        var perfiles = new List<PerfilFiscalDisponible>();
        foreach (var ambiente in new[] { "homologation", "production" })
        {
            EmisorFiscal? emisor = null;
            string? error = null;
            try { emisor = config.Emisor(FiscalConfig.EmisorSas, ambiente); ValidarCredenciales(emisor, ambiente); }
            catch (FiscalException ex) { error = ex.Message; }
            perfiles.Add(new(FiscalConfig.EmisorSas, ambiente, emisor, error));
        }
        return new(actual.EmisorId, actual.Ambiente, actual.Version, perfiles);
    }

    private void ValidarCredenciales(EmisorFiscal emisor, string ambiente)
    {
        var (certPem, keyPem) = config.Credentials(emisor.Id, ambiente, emisor.Cuit, emisor.PuntoVenta);
        try
        {
            using var cert = X509Certificate2.CreateFromPem(certPem, keyPem);
            using var rsa = cert.GetRSAPrivateKey();
            if (rsa is null) throw new FiscalException("El certificado debe tener una clave privada RSA compatible.");
            if (cert.NotBefore.ToUniversalTime() > DateTime.UtcNow || cert.NotAfter.ToUniversalTime() <= DateTime.UtcNow)
                throw new FiscalException("El certificado de este perfil está vencido o todavía no está vigente.");
        }
        catch (Exception ex) when (ex is CryptographicException or ArgumentException)
        { throw new FiscalException("El certificado y la clave privada de este perfil no son válidos o no coinciden."); }
    }

    public async Task<AdministracionFiscalDto> CambiarAsync(CambiarConfiguracionFiscalRequest req, Guid user, CancellationToken ct)
    {
        FiscalConfig.ValidateEnvironment(req.Ambiente);
        await using var gate = new FiscalLock(db, FiscalRules.LockKey("configuracion-fiscal"));
        if (!await gate.TryAcquireAsync(ct)) throw new FiscalException("Otro administrador está cambiando la configuración. Actualizá y volvé a intentar.");
        config.ReloadSelection();
        var actual = config.Seleccion;
        if (actual.Version != req.Version) throw new FiscalException("La configuración cambió. Actualizá la pantalla antes de guardar.");
        var emisor = config.Emisor(FiscalConfig.EmisorSas, req.Ambiente);
        if (FiscalRules.NormalizeCuit(req.CuitConfirmado) != emisor.Cuit || req.PuntoVentaConfirmado != emisor.PuntoVenta)
            throw new FiscalException("El CUIT o punto de venta cambió. Actualizá y revisá la configuración.");
        if (req.Ambiente == "production" && !req.ConfirmarProduccion)
            throw new FiscalException("Confirmá que se emitirán comprobantes reales y que el emisor está habilitado para facturas A comunes.");
        ValidarCredenciales(emisor, req.Ambiente);
        // Lectura: autenticar y consultar series FC A/NC A; nunca emitir una factura de prueba en producción.
        foreach (var tipo in new[] { 1, 3 })
        {
            try
            {
                await arca.UltimoAsync(new ComprobanteFiscal { EmisorId = emisor.Id, Ambiente = req.Ambiente,
                    CuitEmisor = emisor.Cuit, PuntoVenta = emisor.PuntoVenta, Tipo = tipo }, ct);
            }
            catch (Exception ex) when (ex is ArcaTransientException or HttpRequestException or TaskCanceledException or System.Xml.XmlException)
            { throw new FiscalException("No se pudo verificar la conexión con ARCA. Se conservó la configuración anterior; volvé a intentar."); }
        }
        var row = await db.ConfiguracionFiscal.SingleOrDefaultAsync(c => c.Id == 1, ct);
        if (row is null) { row = new(); db.ConfiguracionFiscal.Add(row); }
        row.EmisorId = FiscalConfig.EmisorSas; row.Ambiente = req.Ambiente; row.Version = Guid.NewGuid();
        row.UsuarioId = user; row.ActualizadoEn = DateTime.UtcNow;
        db.CambiosConfiguracionFiscal.Add(new() { UsuarioId = user, EmisorAnterior = actual.EmisorId,
            AmbienteAnterior = actual.Ambiente, EmisorNuevo = FiscalConfig.EmisorSas, AmbienteNuevo = req.Ambiente, Version = row.Version });
        await db.SaveChangesAsync(ct);
        config.ReloadSelection();
        return Obtener();
    }
}
