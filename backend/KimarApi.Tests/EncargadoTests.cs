using System.Reflection;
using System.Security.Claims;
using KimarApi.Controllers;
using KimarApi.Models;
using KimarApi.Models.DTOs;
using KimarApi.Models.Entities;
using KimarApi.Services;
using KimarApi.Services.Facturacion;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KimarApi.Tests;

[TestClass]
public class EncargadoTests
{
    private static T Como<T>(T controller, Guid usuarioId, string rol = Roles.Encargado) where T : ControllerBase
    {
        controller.ControllerContext = new() { HttpContext = new DefaultHttpContext {
            User = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier, usuarioId.ToString()),
                new Claim(ClaimTypes.Role, rol), new Claim("rol", rol)], "test"))
        }};
        return controller;
    }

    private static bool Permitido<T>(string metodo, string rol)
        => typeof(T).GetCustomAttributes<AuthorizeAttribute>()
            .Concat(typeof(T).GetMethod(metodo)!.GetCustomAttributes<AuthorizeAttribute>())
            .All(a => a.Roles is null || a.Roles.Split(',').Contains(rol));

    [TestMethod]
    public void AutorizacionPermiteComercialYLogisticaSinAdministracion()
    {
        Assert.IsTrue(Roles.EsValido(Roles.Encargado));
        Assert.IsTrue(Permitido<PedidosController>(nameof(PedidosController.Create), Roles.Encargado));
        Assert.IsTrue(Permitido<PedidosController>(nameof(PedidosController.UpdateCompleto), Roles.Encargado));
        Assert.IsTrue(Permitido<VentasController>(nameof(VentasController.GetAll), Roles.Encargado));
        Assert.IsTrue(Permitido<VentasController>(nameof(VentasController.GetPreparacion), Roles.Encargado));
        Assert.IsFalse(Permitido<VentasController>(nameof(VentasController.GetPreparacion), Roles.Vendedor));
        foreach (var metodo in new[] { "GetAll", "GetRepartidores", "MarcarListo", "MarcarEntregado", "VolverAPreparacion", "Soltar", "AdjuntarDocumento", "GetDocumento" }) {
            Assert.IsTrue(Permitido<EntregasController>(metodo, Roles.Encargado), metodo);
            Assert.IsFalse(Permitido<EntregasController>(metodo, Roles.Vendedor), metodo);
        }
        Assert.IsFalse(Permitido<VentasController>(nameof(VentasController.Create), Roles.Encargado));
        Assert.IsFalse(Permitido<ClientesController>(nameof(ClientesController.Create), Roles.Encargado));
        Assert.IsTrue(Permitido<ComisionesController>(nameof(ComisionesController.Historial), Roles.Encargado));
        Assert.IsFalse(Permitido<ComisionesController>(nameof(ComisionesController.Preview), Roles.Encargado));
    }

    [TestMethod]
    public async Task CreaYEditaPedidoAjenoConservandoVendedorDelCliente()
    {
        await using var f = await Fixture.Create();
        f.Cliente.Vendedor = f.Venta.Vendedor;
        var propio = new Vendedor { Nombre = "Manolo", UsuarioId = f.User };
        var producto = new Producto { Nombre = "Langostino" };
        f.Db.AddRange(propio, producto); await f.Db.SaveChangesAsync();
        var req = new CreatePedidoRequest(f.Cliente.Id, propio.Id, FiscalRules.Hoy, "Pedido de otro vendedor",
            [new(producto.Id, producto.Nombre, 2, 100)], FiscalRules.Hoy.AddDays(1));
        var vendedor = Como(new PedidosController(f.Db), f.User, Roles.Vendedor);
        Assert.IsInstanceOfType(await vendedor.Create(req), typeof(ForbidResult));
        var encargado = Como(new PedidosController(f.Db), f.User);
        Assert.IsInstanceOfType(await encargado.Create(req), typeof(CreatedAtActionResult));
        var pedido = await f.Db.Pedidos.SingleAsync();
        Assert.AreEqual(f.Cliente.VendedorId, pedido.VendedorId);
        Assert.IsInstanceOfType(await encargado.GetById(pedido.Id), typeof(OkObjectResult));
        var otro = new Vendedor { Nombre = "Otro" };
        var cliente = new Cliente { Nombre = "Otra cartera", Vendedor = otro };
        f.Db.Add(cliente); await f.Db.SaveChangesAsync();
        Assert.IsInstanceOfType(await encargado.UpdateCompleto(pedido.Id, req with { ClienteId = cliente.Id }), typeof(OkObjectResult));
        Assert.AreEqual(otro.Id, pedido.VendedorId);
        Assert.AreEqual(cliente.Id, pedido.ClienteId);
        Assert.IsInstanceOfType(await encargado.UpdateCompleto(pedido.Id, req with { ClienteId = cliente.Id, VendedorId = propio.Id }), typeof(OkObjectResult));
        Assert.AreEqual(otro.Id, pedido.VendedorId);
        pedido.Estado = "confirmado"; await f.Db.SaveChangesAsync();
        Assert.IsInstanceOfType(await encargado.UpdateCompleto(pedido.Id, req), typeof(ConflictObjectResult));
    }

    [TestMethod]
    public async Task VeTodasLasCarterasPeroSoloSusComisiones()
    {
        await using var f = await Fixture.Create();
        f.Cliente.Vendedor = f.Venta.Vendedor;
        f.Db.Add(new Cobranza { Cliente = f.Cliente, Venta = f.Venta, Monto = 100 });
        await f.Db.SaveChangesAsync();
        var clientes = Como(new ClientesController(f.Db), f.User);
        Assert.IsInstanceOfType(await clientes.GetById(f.Cliente.Id), typeof(OkObjectResult));
        var ventas = Como(new VentasController(f.Db, null!, null!, null!), f.User);
        foreach (var cuenta in new[] { false, true }) {
            var rows = (IEnumerable<VentaDto>)((OkObjectResult)await ventas.GetAll(null, null, cuenta)).Value!;
            CollectionAssert.AreEqual(new[] { f.Venta.Id }, rows.Select(v => v.Id).ToArray());
        }
        Assert.IsInstanceOfType(await ventas.GetById(f.Venta.Id), typeof(OkObjectResult));
        Assert.IsInstanceOfType(await Como(new CobranzasController(f.Db, null!), f.User).Cuenta(f.Cliente.Id), typeof(OkObjectResult));
        var comisiones = Como(new ComisionesController(f.Db, null!), f.User);
        Assert.IsInstanceOfType(await comisiones.Saldos(f.Venta.VendedorId), typeof(NotFoundResult));
        var historial = (OkObjectResult)await comisiones.Historial(f.Venta.VendedorId);
        using var json = System.Text.Json.JsonDocument.Parse(System.Text.Json.JsonSerializer.Serialize(historial.Value));
        Assert.AreEqual(0, json.RootElement.GetProperty("total").GetInt32());
    }

    [TestMethod]
    public async Task SupervisaEntregasDeOtrosRepartidoresYEnviosExternos()
    {
        await using var f = await Fixture.Create();
        var repartidor = new Usuario { Nombre = "Repartidor", Email = "repartidor@test.invalid", Rol = Roles.Repartidor };
        f.Db.Add(repartidor);
        f.Venta.Repartidor = repartidor;
        f.Venta.EstadoEntrega = EstadosEntrega.Listo;
        var externo = new Venta { Cliente = f.Cliente, Vendedor = f.Venta.Vendedor, FechaEntrega = FiscalRules.Hoy,
            EstadoEntrega = EstadosEntrega.Listo, MedioEnvio = MediosEnvio.Uber };
        f.Db.Add(externo); await f.Db.SaveChangesAsync();
        var controller = Como(new EntregasController(f.Db, new EntregaService(f.Db, null!), null!), f.User);
        var rows = (IEnumerable<VentaEntregaDto>)((OkObjectResult)await controller.GetAll(FiscalRules.Hoy, FiscalRules.Hoy)).Value!;
        CollectionAssert.AreEquivalent(new[] { f.Venta.Id, externo.Id }, rows.Select(v => v.Id).ToArray());
        Assert.IsInstanceOfType(await controller.Soltar(f.Venta.Id), typeof(NoContentResult));
        Assert.IsNull(f.Venta.RepartidorId);
        Assert.IsInstanceOfType(await controller.MarcarEntregado(externo.Id, new(null, null, null)), typeof(NoContentResult));
        Assert.AreEqual(EstadosEntrega.Entregado, externo.EstadoEntrega);
    }

    [TestMethod]
    public async Task MigracionCambiaSoloRolDeManuelYConservaVinculos()
    {
        await using var f = await Fixture.Create();
        var migrator = f.Db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261203111714_AddConfiguracionFiscal");
        var usuario = await f.Db.Usuarios.FindAsync(f.User);
        usuario!.Email = "Manuel.Gonzalez@kimarcompany.com.ar";
        usuario.Rol = Roles.Vendedor;
        f.Venta.Vendedor.UsuarioId = f.User;
        f.Cliente.Vendedor = f.Venta.Vendedor;
        await f.Db.SaveChangesAsync();
        await migrator.MigrateAsync();
        await f.Db.Entry(usuario).ReloadAsync();
        Assert.AreEqual(Roles.Encargado, usuario.Rol);
        Assert.AreEqual(f.User, (await f.Db.Vendedores.AsNoTracking().SingleAsync()).UsuarioId);
        Assert.AreEqual(f.Venta.VendedorId, (await f.Db.Clientes.AsNoTracking().SingleAsync()).VendedorId);
        await migrator.MigrateAsync("20261203111714_AddConfiguracionFiscal");
        await f.Db.Entry(usuario).ReloadAsync();
        Assert.AreEqual(Roles.Vendedor, usuario.Rol);
    }
}
