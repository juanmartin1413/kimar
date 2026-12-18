using KimarApi.Models;
using KimarApi.Models.Entities;
using KimarApi.Services;
using Microsoft.EntityFrameworkCore;

namespace KimarApi.Data.Seed;

public static class SeedData
{
    private const string PasswordInicial = "Lango2026*";

    // Usuarios operativos que deben existir siempre, también en una base ya poblada
    // (el seed completo solo corre sobre una DB vacía, así que estos se garantizan aparte).
    // EmailAnterior: si el usuario ya existe en la DB con un email viejo, se lo renombra en lugar de
    // crear uno nuevo (conserva Id, contraseña y todas las referencias).
    private static readonly (string Nombre, string Email, string Rol, string? EmailAnterior)[] UsuariosBase =
    [
        ("Depósito", "deposito@kimarcompany.com.ar", Roles.Deposito,   null),
        ("David",    "david@kimarcompany.com.ar",    Roles.Repartidor, "repartidor1@kimarcompany.com.ar"),
    ];

    public static async Task InitializeAsync(KimarDbContext db)
    {
        if (!await db.Usuarios.AnyAsync()) await SeedCompletoAsync(db);
        await AsegurarUsuariosBaseAsync(db);
    }

    // Idempotente: crea solo los usuarios base que falten (o renombra el que tenga el email anterior).
    // El hash BCrypt se paga únicamente al crear.
    private static async Task AsegurarUsuariosBaseAsync(KimarDbContext db)
    {
        var cambios = false;
        foreach (var (nombre, email, rol, emailAnterior) in UsuariosBase)
        {
            if (await db.Usuarios.AnyAsync(u => u.Email == email)) continue;

            var existente = emailAnterior is null
                ? null
                : await db.Usuarios.FirstOrDefaultAsync(u => u.Email == emailAnterior);

            if (existente is not null)
            {
                existente.Nombre = nombre;
                existente.Email  = email;
                existente.Rol    = rol;
            }
            else
            {
                db.Usuarios.Add(new Usuario { Nombre = nombre, Email = email, Rol = rol, PasswordHash = AuthService.HashPassword(PasswordInicial) });
            }
            cambios = true;
        }
        if (cambios) await db.SaveChangesAsync();
    }

    private static async Task SeedCompletoAsync(KimarDbContext db)
    {
        // ── Usuarios ──────────────────────────────────────────────────────────
        var uMarcos  = new Usuario { Nombre = "Marcos Monclus", Email = "marcos.monclus@kimarcompany.com.ar", PasswordHash = AuthService.HashPassword("Lango2026*"), Rol = "admin" };
        var uAilin   = new Usuario { Nombre = "Ailin Trigo",    Email = "ailin.trigo@kimarcompany.com.ar",    PasswordHash = AuthService.HashPassword("Lango2026*"), Rol = "gestor" };
        var uJuan    = new Usuario { Nombre = "Juan Roldan",    Email = "juan.roldan@kimarcompany.com.ar",    PasswordHash = AuthService.HashPassword("Lango2026*"), Rol = "admin" };
        var uLuciano = new Usuario { Nombre = "Luciano",        Email = "luciano@kimarcompany.com.ar",        PasswordHash = AuthService.HashPassword("Lango2026*"), Rol = "vendedor" };
        var uTiago   = new Usuario { Nombre = "Tiago Lopez",    Email = "tiago.lopez@kimarcompany.com.ar",    PasswordHash = AuthService.HashPassword("Lango2026*"), Rol = Roles.Deposito };
        var uManuel  = new Usuario { Nombre = "Manuel Gonzalez", Email = "manuel.gonzalez@kimarcompany.com.ar", PasswordHash = AuthService.HashPassword("Lango2026*"), Rol = Roles.Encargado };

        db.Usuarios.AddRange(uMarcos, uAilin, uJuan, uLuciano, uTiago, uManuel);

        // ── Vendedores ────────────────────────────────────────────────────────
        var vMarcos  = new Vendedor { Nombre = "Marcos",  UsuarioId = uMarcos.Id };
        var vLuciano = new Vendedor { Nombre = "Luciano", UsuarioId = uLuciano.Id, ComisionPorKg = 500 };
        var vTiago   = new Vendedor { Nombre = "Tiago",   UsuarioId = uTiago.Id };
        var vManuel  = new Vendedor { Nombre = "Manolo",  UsuarioId = uManuel.Id, ComisionPorKg = 500 };

        db.Vendedores.AddRange(vMarcos, vLuciano, vTiago, vManuel);

        // ── Proveedores ───────────────────────────────────────────────────────
        db.Proveedores.AddRange(
            new Proveedor { Nombre = "Noumar" },
            new Proveedor { Nombre = "Altamare" },
            new Proveedor { Nombre = "Moraira" },
            new Proveedor { Nombre = "Saona" },
            new Proveedor { Nombre = "Luis Figuemar" },
            new Proveedor { Nombre = "Pesce" },
            new Proveedor { Nombre = "Mare Pronto" },
            new Proveedor { Nombre = "Hernán Cutti" },
            new Proveedor { Nombre = "Baltazar" },
            new Proveedor { Nombre = "Kitty" },
            new Proveedor { Nombre = "Walter MDP" },
            new Proveedor { Nombre = "Lucas MDP" },
            new Proveedor { Nombre = "Méndez Jávea" },
            new Proveedor { Nombre = "Lucas Moya" },
            new Proveedor { Nombre = "Mardi" },
            new Proveedor { Nombre = "Jorge Lucero" },
            new Proveedor { Nombre = "Rodrigo Lango" },
            new Proveedor { Nombre = "Martín MDP" },
            new Proveedor { Nombre = "Juanjo Merlo" },
            new Proveedor { Nombre = "Iñaki MDP" },
            new Proveedor { Nombre = "Pato MDP" }
        );

        // ── Clientes ──────────────────────────────────────────────────────────
        db.Clientes.AddRange(ClientesSeed.GetAll(vMarcos.Id, vLuciano.Id, vManuel.Id));

        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlRawAsync(Migrations.ActualizarCatalogoDiciembre.Aplicar);
        await db.Database.ExecuteSqlRawAsync(Migrations.OrdenCatalogoDiciembre.Aplicar);
        await db.Database.ExecuteSqlRawAsync(Migrations.ActualizarClientesDiciembre.LeerActualizacion());
        await transaction.CommitAsync();
    }
}
