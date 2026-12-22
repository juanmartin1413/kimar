using System.ComponentModel.DataAnnotations;

namespace KimarApi.Models.Entities;

public class CorreccionPago
{
    public Guid Id { get; set; }
    public Guid PagoId { get; set; }
    public Guid UsuarioId { get; set; }
    public DateTime Creado { get; set; } = DateTime.UtcNow;
    public bool Anulacion { get; set; }
    [MaxLength(500)] public string Motivo { get; set; } = "";
    [MaxLength(64)] public string Huella { get; set; } = "";
    public string Antes { get; set; } = "";
    public string Despues { get; set; } = "";
}
