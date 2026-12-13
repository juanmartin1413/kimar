using System.ComponentModel.DataAnnotations;
namespace KimarApi.Models.Entities;
public class RecepcionPagoArchivo
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RecepcionPagoId { get; set; }
    public int Orden { get; set; }
    [MaxLength(30)] public string ContentType { get; set; } = "";
    public byte[] Contenido { get; set; } = [];
}
