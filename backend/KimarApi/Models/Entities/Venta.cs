using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace KimarApi.Models.Entities;

public class Venta
{
    public string? DireccionEntrega { get; set; }

    [ConcurrencyCheck] public DateTime? AnuladaEn { get; set; }
    public AnulacionVenta? Anulacion { get; set; }
    public bool EmitirFactura { get; set; }
    public Guid? OperacionId { get; set; }
    [MaxLength(64)] public string? HuellaOperacion { get; set; }
    public decimal Iva { get; set; }
    public decimal CreditoAplicado { get; set; }
    public ICollection<ComprobanteFiscal> Comprobantes { get; set; } = [];
    public TimeOnly? HoraEntregaDesde { get; set; }
    public TimeOnly? HoraEntregaHasta { get; set; }
    public int DiasPlazoPago { get; set; } = 15;
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid? PedidoId { get; set; }

    public Guid ClienteId { get; set; }

    public Guid VendedorId { get; set; }

    public DateOnly FechaEntrega { get; set; }

    [MaxLength(50)]
    public string? NroRemito { get; set; }

    [MaxLength(50)]
    public string? NroFactura { get; set; }

    public decimal Total { get; set; }

    [Required, MaxLength(20)]
    public string Estado { get; set; } = "debe"; // debe | cobrado_parcial | pagado

    [MaxLength(500)]
    public string? Observaciones { get; set; }

    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;

    // ── Entrega (ciclo independiente del cobro) ──────────────────────────────
    [Required, MaxLength(20)]
    public string EstadoEntrega { get; set; } = EstadosEntrega.Pendiente; // pendiente | listo | entregado

    // Usuario con rol repartidor. Null = sin asignar (cualquier repartidor puede tomarla).
    public Guid? RepartidorId { get; set; }

    // reparto | uber | remis. Con uber/remis RepartidorId siempre es null.
    [Required, MaxLength(20)]
    public string MedioEnvio { get; set; } = MediosEnvio.Reparto;

    public DateTime? FechaListo { get; set; }      // UTC
    public DateTime? FechaEntregado { get; set; }  // UTC

    // Navigation
    [ForeignKey(nameof(PedidoId))]
    public Pedido? Pedido { get; set; }

    [ForeignKey(nameof(RepartidorId))]
    public Usuario? Repartidor { get; set; }

    [ForeignKey(nameof(ClienteId))]
    public Cliente Cliente { get; set; } = null!;

    [ForeignKey(nameof(VendedorId))]
    public Vendedor Vendedor { get; set; } = null!;

    public ICollection<ItemVenta> Items { get; set; } = [];
    public ICollection<Cobranza> Cobranzas { get; set; } = [];
    public ICollection<MovimientoStock> MovimientosStock { get; set; } = [];
}
