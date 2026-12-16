using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace KimarApi.Models.Entities;

public static class VendedoresParaVenta
{
    public static IQueryable<Vendedor> HabilitadosParaVenta(this IQueryable<Vendedor> vendedores) =>
        vendedores.Where(v => v.Activo && (v.Usuario == null || (v.Usuario.Activo &&
            (v.Usuario.Rol == Roles.Admin || v.Usuario.Rol == Roles.Gestor ||
             v.Usuario.Rol == Roles.Vendedor || v.Usuario.Rol == Roles.Encargado))));
}

public class Vendedor
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required, MaxLength(100)]
    public string Nombre { get; set; } = string.Empty;

    public Guid? UsuarioId { get; set; }

    public bool Activo { get; set; } = true;
    public decimal? ComisionPorKg { get; set; }

    // Navigation
    [ForeignKey(nameof(UsuarioId))]
    public Usuario? Usuario { get; set; }

    public ICollection<Cliente> Clientes { get; set; } = [];
    public ICollection<Pedido> Pedidos { get; set; } = [];
    public ICollection<Venta> Ventas { get; set; } = [];
}
