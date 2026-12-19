using System.ComponentModel.DataAnnotations;

namespace KimarApi.Models.Entities;

public class RecepcionPago
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public long Numero { get; set; }
    public Guid OperacionId { get; set; }
    [MaxLength(64)] public string Huella { get; set; } = "";
    public Guid? GrupoId { get; set; }
    public GrupoCobranza? Grupo { get; set; }
    public Guid? ClienteId { get; set; }
    [MaxLength(300)] public string ClienteNombre { get; set; } = "";
    public Guid ReceptorId { get; set; }
    [MaxLength(300)] public string ReceptorNombre { get; set; } = "";
    public DateOnly Fecha { get; set; }
    public TimeOnly? Hora { get; set; }
    public DateTime Creado { get; set; } = DateTime.UtcNow;
    public decimal Monto { get; set; }
    [MaxLength(20)] public string FormaPago { get; set; } = "efectivo";
    [MaxLength(500)] public string? Observaciones { get; set; }
    [MaxLength(20)] public string Estado { get; set; } = "pendiente";
    public Guid? ConfirmadorId { get; set; }
    [MaxLength(300)] public string? ConfirmadorNombre { get; set; }
    public DateTime? Confirmado { get; set; }
    public Guid? AnuladorId { get; set; }
    [MaxLength(300)] public string? AnuladorNombre { get; set; }
    public DateTime? Anulado { get; set; }
    [MaxLength(500)] public string? MotivoAnulacion { get; set; }
    public Guid? PagoId { get; set; }
    public byte[]? Foto { get; set; }
    [MaxLength(30)] public string? FotoContentType { get; set; }
}
