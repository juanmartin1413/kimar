namespace KimarApi.Models.Entities;

public class GrupoCobranza
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Nombre { get; set; } = "";
    public ICollection<MiembroCobranza> Miembros { get; set; } = [];
}

public class MiembroCobranza
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid GrupoCobranzaId { get; set; }
    public Guid ClienteId { get; set; }
    public Cliente Cliente { get; set; } = null!;
    public DateTime Desde { get; set; } = DateTime.UtcNow;
    public DateTime? Hasta { get; set; }
    public Guid UsuarioId { get; set; }
}

public class RevisionDeuda
{
    public Guid Id { get; set; }
    public Guid CobranzaId { get; set; }
    public Cobranza Cobranza { get; set; } = null!;
    public Guid UsuarioId { get; set; }
    public DateTime Registro { get; set; } = DateTime.UtcNow;
    public string Datos { get; set; } = "";
}
