using System.Security.Claims;
using KimarApi.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;

namespace KimarApi.Services;

// Un token firmado puede seguir vigente después de reiniciar la base o desactivar un usuario.
public class UsuarioJwtEvents(KimarDbContext db) : JwtBearerEvents
{
    public override async Task TokenValidated(TokenValidatedContext context)
    {
        if (!Guid.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ||
            !await db.Usuarios.AsNoTracking().AnyAsync(u => u.Id == id && u.Activo, context.HttpContext.RequestAborted))
        {
            context.Fail("La sesión ya no es válida. Volvé a iniciar sesión.");
        }
    }
}
