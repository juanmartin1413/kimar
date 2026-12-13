using System.ComponentModel.DataAnnotations;
namespace KimarApi.Models.Entities;
public class AplicacionSaldo
{
    public Guid Id { get; set; }
    public Guid PagoId { get; set; }
    public Guid UsuarioId { get; set; }
    public DateTime Creado { get; set; } = DateTime.UtcNow;
    [MaxLength(64)] public string Huella { get; set; } = "";
    public decimal Monto { get; set; }
}
