using KimarApi.Data;
using KimarApi.Models.Entities;
using KimarApi.Services.Facturacion;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KimarApi.Tests;

[TestClass]
public class EnviosComprobantesTests
{
    sealed class Reloj : TimeProvider
    {
        public DateTimeOffset Hora = DateTimeOffset.UtcNow.AddMinutes(1);
        public override DateTimeOffset GetUtcNow() => Hora;
    }

    sealed class Correo : ICorreoFiscal
    {
        public bool Aceptar;
        public bool Interrumpir;
        public Func<Task>? Durante;
        public List<CorreoFiscal> Mensajes = [];
        public async Task<bool> EnviarAsync(CorreoFiscal correo, Func<Task> antesDeEnviar, CancellationToken ct)
        {
            await antesDeEnviar();
            Mensajes.Add(correo);
            if (Durante != null) await Durante();
            if (Interrumpir) throw new IOException();
            return Aceptar;
        }
    }

    static async Task<ComprobanteFiscal> Preparar(Fixture f, string? email)
    {
        var c = Fixture.Document(f.Venta.Id, f.Cliente.Id);
        c.Ambiente = "production";
        foreach (var key in new[] { "CertificadoPath", "ClavePrivadaPath", "PuntoVenta" })
            f.Configuration["Facturacion:Emisores:sas:production:" + key] = f.Configuration["Facturacion:Emisores:sas:homologation:" + key];
        f.Configuration["ZohoMail:Automatico"] = "true";
        f.Cliente.Email = email;
        f.Db.Add(c);
        await f.Db.SaveChangesAsync();
        var processor = new FiscalProcessor(f.Db, new FakeArca(), f.Config, new FiscalPdf(f.Config), NullLogger<FiscalProcessor>.Instance, f.Configuration);
        await processor.ProcessAsync(c.Id, default);
        await processor.ProcessAsync(c.Id, default);
        return c;
    }

    [TestMethod]
    public async Task CuatroFallosSeparadosPorUnaHora()
    {
        await using var f = await Fixture.Create();
        var c = await Preparar(f, "cliente@example.invalid");
        var clock = new Reloj();
        var fake = new Correo();
        for (int i = 1; i <= 4; i++)
        {
            await using var db = new KimarDbContext(f.Options);
            var worker = new EnviosComprobantes(db, f.Config, fake, clock, NullLogger<EnviosComprobantes>.Instance);
            await worker.ProcesarAsync(c.Id, default);
            await worker.ProcesarAsync(c.Id, default);
            Assert.AreEqual(i, fake.Mensajes.Count);
            if (i < 4)
                Assert.AreEqual(clock.Hora.UtcDateTime.AddHours(1), (await db.EnviosComprobantes.SingleAsync(e => e.Estado == "pendiente")).Programado);
            clock.Hora = clock.Hora.AddHours(1);
        }
        Assert.AreEqual(4, await f.Db.EnviosComprobantes.CountAsync(e => e.Estado == "fallido"));
        Assert.IsFalse(await f.Db.EnviosComprobantes.AnyAsync(e => e.Estado == "pendiente"));
    }

    [TestMethod]
    public async Task ManualCoordinaConReintentoYExigeConfirmarCadaCopia()
    {
        await using var f = await Fixture.Create();
        f.Venta.NroRemito = "0001-00002858";
        var c = await Preparar(f, "cliente@example.invalid");
        var clock = new Reloj();
        var fake = new Correo();
        var service = new EnviosComprobantes(f.Db, f.Config, fake, clock, NullLogger<EnviosComprobantes>.Instance);
        await service.ProcesarAsync(c.Id, default);
        var solicitud = new SolicitarEnvio(Guid.NewGuid(), "otra@example.invalid", null);
        await service.SolicitarAsync(c.Id, solicitud, f.User, default);
        await service.SolicitarAsync(c.Id, solicitud, f.User, default);
        await service.ProcesarAsync(c.Id, default);
        Assert.IsTrue(await f.Db.EnviosComprobantes.AnyAsync(e => e.Estado == "pendiente" && e.IntentoAutomatico == 2));
        var segunda = solicitud with { SolicitudId = Guid.NewGuid() };
        await service.SolicitarAsync(c.Id, segunda, f.User, default);
        fake.Aceptar = true;
        fake.Durante = async () => {
            await using var otra = new KimarDbContext(f.Options);
            var concurrente = new EnviosComprobantes(otra, f.Config, fake, clock, NullLogger<EnviosComprobantes>.Instance);
            await Assert.ThrowsExceptionAsync<EnvioOcupado>(() => concurrente.SolicitarAsync(c.Id, solicitud, f.User, default));
        };
        await service.ProcesarAsync(c.Id, default);
        Assert.IsFalse(await f.Db.EnviosComprobantes.AnyAsync(e => e.Estado == "pendiente"));
        var copia = solicitud with { SolicitudId = Guid.NewGuid() };
        await Assert.ThrowsExceptionAsync<EnvioOcupado>(() => service.SolicitarAsync(c.Id, copia, f.User, default));
        await service.SolicitarAsync(c.Id, copia with { Confirmado = segunda.SolicitudId }, f.User, default);
        await service.ProcesarAsync(c.Id, default);
        StringAssert.Contains(fake.Mensajes.Last().Html, "una copia");
        foreach (var mensaje in fake.Mensajes)
        {
            StringAssert.Contains(mensaje.Asunto, "Remito 0001-00002858");
            StringAssert.Contains(mensaje.Html, "N.º 0001-00002858");
            StringAssert.Contains(mensaje.Html, "correspondiente a la venta del");
            StringAssert.Contains(mensaje.Html, "kimar-firma-email-v2.png");
            Assert.AreEqual(2, mensaje.Adjuntos.Count);
            Assert.AreEqual("Remito-0001-00002858.pdf", mensaje.Adjuntos[1].Nombre);
            CollectionAssert.AreEqual(KimarApi.Services.RemitoPdf.Render(f.Venta), mensaje.Adjuntos[1].Contenido);
        }
        CollectionAssert.AreEqual(await File.ReadAllBytesAsync(Path.Combine(f.Config.StorageRoot, c.RutaPdf!)), fake.Mensajes.Last().Adjuntos[0].Contenido);
        Assert.AreEqual("cliente@example.invalid", f.Cliente.Email);
    }

    [TestMethod]
    public async Task EsperaElPdfYRecuperaProcesoInterrumpidoSinVolverAEnviar()
    {
        await using var f = await Fixture.Create();
        var c = await Preparar(f, "cliente@example.invalid");
        var ruta = c.RutaPdf;
        c.RutaPdf = null;
        await f.Db.SaveChangesAsync();
        var fake = new Correo { Aceptar = true };
        var servicio = new EnviosComprobantes(f.Db, f.Config, fake, new Reloj(), NullLogger<EnviosComprobantes>.Instance);
        await servicio.ProcesarAsync(c.Id, default);
        Assert.AreEqual(0, fake.Mensajes.Count);
        var automatico = await f.Db.EnviosComprobantes.SingleAsync();
        Assert.AreEqual("pendiente", automatico.Estado);
        c.RutaPdf = ruta;
        await f.Db.SaveChangesAsync();
        await servicio.ProcesarAsync(c.Id, default);
        Assert.AreEqual("enviado", automatico.Estado);
        Assert.AreEqual(1, fake.Mensajes.Single().Adjuntos.Count);
        var manual = new EnvioComprobante { ComprobanteFiscalId = c.Id, Estado = "en_curso", Email = automatico.Email,
            Procesado = DateTime.UtcNow.AddHours(2), CopiaDe = automatico.Id };
        f.Db.EnviosComprobantes.Add(manual);
        await f.Db.SaveChangesAsync();
        await using var db = new KimarDbContext(f.Options);
        var reiniciado = new EnviosComprobantes(db, f.Config, fake, new Reloj(), NullLogger<EnviosComprobantes>.Instance);
        await reiniciado.ProcesarAsync(c.Id, default);
        Assert.AreEqual("sin_confirmar", (await db.EnviosComprobantes.FindAsync(manual.Id))!.Estado);
        Assert.AreEqual(1, fake.Mensajes.Count);
    }

    [TestMethod]
    public async Task SinEmailPermiteManualYUnResultadoInciertoRequiereConfirmacion()
    {
        await using var f = await Fixture.Create();
        var c = await Preparar(f, null);
        Assert.AreEqual("sin_email", (await f.Db.EnviosComprobantes.SingleAsync()).Estado);
        var fake = new Correo { Interrumpir = true };
        var service = new EnviosComprobantes(f.Db, f.Config, fake, new Reloj(), NullLogger<EnviosComprobantes>.Instance);
        var req = new SolicitarEnvio(Guid.NewGuid(), "test@example.invalid", null);
        await service.SolicitarAsync(c.Id, req, f.User, default);
        await service.ProcesarAsync(c.Id, default);
        await service.ProcesarAsync(c.Id, default);
        Assert.AreEqual(1, fake.Mensajes.Count);
        Assert.IsTrue(await f.Db.EnviosComprobantes.AnyAsync(e => e.Estado == "sin_confirmar"));
        await Assert.ThrowsExceptionAsync<EnvioOcupado>(() => service.SolicitarAsync(c.Id, req with { SolicitudId = Guid.NewGuid() }, f.User, default));
    }
}
