using System.ComponentModel.DataAnnotations;

namespace KimarApi.Models.Entities;

public class ConfiguracionFiscal
{
    public int Id { get; set; } = 1;
    [MaxLength(80)] public string EmisorId { get; set; } = "";
    [MaxLength(20)] public string Ambiente { get; set; } = "homologation";
    public Guid Version { get; set; }
    public Guid UsuarioId { get; set; }
    public DateTime ActualizadoEn { get; set; }
}

public class CambioConfiguracionFiscal
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UsuarioId { get; set; }
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
    [MaxLength(80)] public string EmisorAnterior { get; set; } = "";
    [MaxLength(20)] public string AmbienteAnterior { get; set; } = "";
    [MaxLength(80)] public string EmisorNuevo { get; set; } = "";
    [MaxLength(20)] public string AmbienteNuevo { get; set; } = "";
    public Guid Version { get; set; }
}
