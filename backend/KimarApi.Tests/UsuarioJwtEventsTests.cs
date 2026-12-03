using System.Security.Claims;
using KimarApi.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KimarApi.Tests;

[TestClass]
public class UsuarioJwtEventsTests
{
    private static TokenValidatedContext Context(string? id) => new(new DefaultHttpContext(),
        new AuthenticationScheme("Bearer", null, typeof(JwtBearerHandler)), new JwtBearerOptions())
    {
        Principal = new ClaimsPrincipal(new ClaimsIdentity(id is null ? [] : [new Claim(ClaimTypes.NameIdentifier, id)], "Bearer"))
    };

    [TestMethod]
    public async Task RechazaUsuarioAusenteYPermiteUsuarioActual()
    {
        await using var f = await Fixture.Create();
        var handler = new UsuarioJwtEvents(f.Db);
        var context = Context(Guid.NewGuid().ToString());
        await handler.TokenValidated(context);
        Assert.IsNotNull(context.Result?.Failure);
        var actual = Context(f.User.ToString());
        await handler.TokenValidated(actual);
        Assert.IsNull(actual.Result?.Failure);
    }

    [TestMethod]
    public async Task RechazaUsuariosInactivosEIdentificadoresInvalidos()
    {
        await using var f = await Fixture.Create();
        var user = await f.Db.Usuarios.FindAsync(f.User);
        user!.Activo = false; await f.Db.SaveChangesAsync();
        var handler = new UsuarioJwtEvents(f.Db);
        foreach (var id in new string?[] { f.User.ToString(), "invalido", null })
        {
            var context = Context(id);
            await handler.TokenValidated(context);
            Assert.IsNotNull(context.Result?.Failure);
        }
    }
}
