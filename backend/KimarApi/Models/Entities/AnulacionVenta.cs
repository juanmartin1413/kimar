using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace KimarApi.Models.Entities;

[Index(nameof(OperacionId), IsUnique = true)]
public class AnulacionVenta
{
    [Key] public Guid VentaId { get; set; }
    public Venta Venta { get; set; } = null!;
    public Guid OperacionId { get; set; }
    public Guid UsuarioId { get; set; }
    public string Responsable { get; set; } = "";
    public string Motivo { get; set; } = "";
    public string Observaciones { get; set; } = "";
    public string? NcExterna { get; set; }
    public DateOnly FechaHecho { get; set; }
    public decimal Liberado { get; set; }
    public decimal DeudaCancelada { get; set; }
    public string HistorialJson { get; set; } = "[]";
    public string Huella { get; set; } = "";
}
