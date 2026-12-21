using Microsoft.EntityFrameworkCore;

namespace KimarApi.Models.Entities;

[Index(nameof(ComprobanteFiscalId), nameof(IntentoAutomatico), IsUnique = true)]
[Index(nameof(Estado), nameof(Programado))]
public class EnvioComprobante
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ComprobanteFiscalId { get; set; }
    public ComprobanteFiscal ComprobanteFiscal { get; set; } = null!;
    public int? IntentoAutomatico { get; set; }
    public string? Email { get; set; }
    public string Estado { get; set; } = "pendiente";
    public DateTime Programado { get; set; } = DateTime.UtcNow;
    public DateTime? Procesado { get; set; }
    public Guid? UsuarioId { get; set; }
    public Guid? CopiaDe { get; set; }
    public bool OmitirCbu { get; set; }
}
