using Microsoft.EntityFrameworkCore;
using KimarApi.Models.Entities;

namespace KimarApi.Data;

public class KimarDbContext(DbContextOptions<KimarDbContext> options) : DbContext(options)
{
    public DbSet<ConfiguracionFiscal> ConfiguracionFiscal => Set<ConfiguracionFiscal>();
    public DbSet<CambioConfiguracionFiscal> CambiosConfiguracionFiscal => Set<CambioConfiguracionFiscal>();
    public DbSet<ComisionDocumento> ComisionDocumentos => Set<ComisionDocumento>();
    public DbSet<ComisionDetalle> ComisionDetalles => Set<ComisionDetalle>();
    public DbSet<ComisionAplicacion> ComisionAplicaciones => Set<ComisionAplicacion>();
    public DbSet<ComprobanteFiscal> ComprobantesFiscales => Set<ComprobanteFiscal>();
    public DbSet<IntentoFiscal> IntentosFiscales => Set<IntentoFiscal>();
    public DbSet<EnvioComprobante> EnviosComprobantes => Set<EnvioComprobante>();
    public DbSet<RenglonFiscalLibre> RenglonesFiscalesLibres => Set<RenglonFiscalLibre>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Vendedor> Vendedores => Set<Vendedor>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<Proveedor> Proveedores => Set<Proveedor>();
    public DbSet<Pedido> Pedidos => Set<Pedido>();
    public DbSet<ItemPedido> ItemsPedido => Set<ItemPedido>();
    public DbSet<AnulacionVenta> AnulacionesVenta => Set<AnulacionVenta>();
    public DbSet<Venta> Ventas => Set<Venta>();
    public DbSet<ItemVenta> ItemsVenta => Set<ItemVenta>();
    public DbSet<AplicacionSaldo> AplicacionesSaldo => Set<AplicacionSaldo>();
    public DbSet<RecepcionPagoArchivo> RecepcionPagoArchivos => Set<RecepcionPagoArchivo>();
    public DbSet<RecepcionPago> RecepcionesPago => Set<RecepcionPago>();
    public DbSet<CorreccionPago> CorreccionesPago => Set<CorreccionPago>();
    public DbSet<PagoCliente> PagosCliente => Set<PagoCliente>();
    public DbSet<ImputacionPago> ImputacionesPago => Set<ImputacionPago>();
    public DbSet<GrupoCobranza> GruposCobranza => Set<GrupoCobranza>();
    public DbSet<MiembroCobranza> MiembrosCobranza => Set<MiembroCobranza>();
    public DbSet<RevisionDeuda> RevisionesDeuda => Set<RevisionDeuda>();
    public DbSet<Cobranza> Cobranzas => Set<Cobranza>();
    public DbSet<CompromisoProv> CompromisosProveedor => Set<CompromisoProv>();
    public DbSet<CuotaProv> CuotasProveedor => Set<CuotaProv>();
    public DbSet<ProductoProveedor> ProductosProveedores => Set<ProductoProveedor>();
    public DbSet<MovimientoStock> MovimientosStock => Set<MovimientoStock>();
    public DbSet<StockPorProducto> StockPorProducto => Set<StockPorProducto>();
    public DbSet<StockRealRegistrado> StockRealRegistrado => Set<StockRealRegistrado>();
    public DbSet<Calidad> Calidades => Set<Calidad>();
    public DbSet<GastoFijo> GastosFijos => Set<GastoFijo>();
    public DbSet<InstanciaGasto> InstanciasGasto => Set<InstanciaGasto>();
    public DbSet<ContadorRemito> ContadoresRemito => Set<ContadorRemito>();
    public DbSet<FormaPagoProveedor> FormasPagoProveedor => Set<FormaPagoProveedor>();
    public DbSet<TramoPago> TramosPago => Set<TramoPago>();
    public DbSet<Compra> Compras => Set<Compra>();
    public DbSet<ItemCompra> ItemsCompra => Set<ItemCompra>();
    public DbSet<Adjunto> Adjuntos => Set<Adjunto>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.Entity<RecepcionPagoArchivo>().HasOne<RecepcionPago>().WithMany().HasForeignKey(a => a.RecepcionPagoId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<RecepcionPagoArchivo>().HasIndex(a => new { a.RecepcionPagoId, a.Orden }).IsUnique();
        model.Entity<RecepcionPago>().HasIndex(r => r.Numero).IsUnique();
        model.Entity<RecepcionPago>().HasIndex(r => r.OperacionId).IsUnique();
        model.Entity<RecepcionPago>().HasIndex(r => r.PagoId).IsUnique();
        model.Entity<RecepcionPago>().HasIndex(r => new { r.ReceptorId, r.Estado, r.Fecha });
        model.Entity<RecepcionPago>().HasOne<Cliente>().WithMany().HasForeignKey(r => r.ClienteId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<RecepcionPago>().HasOne<Usuario>().WithMany().HasForeignKey(r => r.ReceptorId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<RecepcionPago>().HasOne<PagoCliente>().WithMany().HasForeignKey(r => r.PagoId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ConfiguracionFiscal>().Property(c => c.Id).ValueGeneratedNever();
        model.Entity<ConfiguracionFiscal>().ToTable(t => t.HasCheckConstraint("CK_ConfiguracionFiscal_Unica", "\"Id\" = 1"));
        model.Entity<Cliente>().Property(c => c.DiasPlazoPago).HasDefaultValue(15).ValueGeneratedNever();
        model.Entity<PagoCliente>().HasIndex(p => p.OperacionId).IsUnique();
        model.Entity<PagoCliente>().HasOne(p => p.Cliente).WithMany().HasForeignKey(p => p.ClienteId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<PagoCliente>().HasOne<Usuario>().WithMany().HasForeignKey(p => p.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ImputacionPago>().HasOne(i => i.Pago).WithMany(p => p.Imputaciones).HasForeignKey(i => i.PagoId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ImputacionPago>().HasOne(i => i.Cobranza).WithMany(c => c.Imputaciones).HasForeignKey(i => i.CobranzaId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ImputacionPago>().HasIndex(i => new { i.PagoId, i.CobranzaId });
        model.Entity<ImputacionPago>().HasOne<AplicacionSaldo>().WithMany().HasForeignKey(i => i.AplicacionSaldoId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<AplicacionSaldo>().HasOne<PagoCliente>().WithMany().HasForeignKey(i => i.PagoId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Venta>().HasIndex(v => v.OperacionId).IsUnique();
        model.Entity<ComisionDocumento>().HasIndex(d => d.Numero).IsUnique();
        model.Entity<ComisionDocumento>().HasIndex(d => d.OperacionId).IsUnique();
        model.Entity<ComisionDocumento>().HasOne(d => d.Vendedor).WithMany().HasForeignKey(d => d.VendedorId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ComisionDocumento>().HasOne<ComisionDocumento>().WithMany().HasForeignKey(d => d.OrigenId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ComisionDocumento>().HasOne<Usuario>().WithMany().HasForeignKey(d => d.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ComisionDetalle>().HasOne(d => d.Documento).WithMany(d => d.Detalles).HasForeignKey(d => d.DocumentoId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ComisionDetalle>().HasOne(d => d.Venta).WithMany().HasForeignKey(d => d.VentaId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ComisionAplicacion>().HasOne(a => a.Documento).WithMany(d => d.Aplicaciones).HasForeignKey(a => a.DocumentoId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ComisionAplicacion>().HasOne(a => a.Anticipo).WithMany().HasForeignKey(a => a.AnticipoId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ComprobanteFiscal>().HasIndex(c => new { c.Ambiente, c.CuitEmisor, c.PuntoVenta, c.Tipo, c.Numero }).IsUnique();
        model.Entity<ComprobanteFiscal>().HasIndex(c => new { c.Estado, c.ProximoIntento });
        model.Entity<ComprobanteFiscal>().HasIndex(c => c.ComprobanteOrigenId).IsUnique();
        model.Entity<ComprobanteFiscal>().HasIndex(c => c.ReemplazaId).IsUnique();
        model.Entity<ComprobanteFiscal>().HasIndex(c => c.OperacionLibreId).IsUnique();
        model.Entity<ComprobanteFiscal>().HasIndex(c => new { c.Origen, c.Fecha });
        model.Entity<ComprobanteFiscal>().HasIndex(c => c.ReceptorCuit);
        model.Entity<RenglonFiscalLibre>().HasOne(r => r.ComprobanteFiscal).WithMany(c => c.RenglonesLibres).HasForeignKey(r => r.ComprobanteFiscalId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<RenglonFiscalLibre>().HasIndex(r => new { r.ComprobanteFiscalId, r.Orden }).IsUnique();
        model.Entity<RenglonFiscalLibre>().HasIndex(r => r.ProductoId);
        model.Entity<ComprobanteFiscal>().HasOne(c => c.Venta).WithMany(v => v.Comprobantes).HasForeignKey(c => c.VentaId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<IntentoFiscal>().HasOne(i => i.ComprobanteFiscal).WithMany(c => c.Historial).HasForeignKey(i => i.ComprobanteFiscalId).OnDelete(DeleteBehavior.Restrict);

        // Unique constraints
        model.Entity<Usuario>().HasIndex(u => u.Email).IsUnique();

        // StockPorProducto: antes 1 fila por producto (unique en ProductoId). Ahora puede haber
        // varias filas por producto cuando tiene variantes de Calidad. Postgres no colapsa NULLs
        // en un Ã­ndice Ãºnico compuesto, asÃ­ que se modela con dos Ã­ndices Ãºnicos parciales:
        // - a lo sumo 1 fila "sin calidad" (CalidadId IS NULL) por producto (comportamiento de siempre)
        // - a lo sumo 1 fila por (producto, calidad) cuando CalidadId no es null
        model.Entity<StockPorProducto>()
            .HasIndex(s => s.ProductoId)
            .HasDatabaseName("IX_StockPorProducto_ProductoId_SinCalidad")
            .HasFilter("\"CalidadId\" IS NULL")
            .IsUnique();

        model.Entity<StockPorProducto>()
            .HasIndex(s => new { s.ProductoId, s.CalidadId })
            .HasDatabaseName("IX_StockPorProducto_ProductoId_CalidadId")
            .HasFilter("\"CalidadId\" IS NOT NULL")
            .IsUnique();

        model.Entity<Calidad>().HasIndex(c => new { c.ProductoId, c.Nombre }).IsUnique();
        model.Entity<Calidad>().HasIndex(c => c.ProductoId);

        // FormaPagoProveedor: a lo sumo una versiÃ³n vigente (FechaHasta IS NULL) por proveedor.
        // Cambiar la condiciÃ³n pactada es siempre "cerrar la vigente + crear una nueva", nunca un
        // update in-place, para que las Compras viejas sigan apuntando a la versiÃ³n que usaron.
        model.Entity<FormaPagoProveedor>()
            .HasIndex(f => f.ProveedorId)
            .HasDatabaseName("IX_FormaPagoProveedor_ProveedorId_Vigente")
            .HasFilter("\"FechaHasta\" IS NULL")
            .IsUnique();

        // A lo sumo un compromiso de pago por compra (los compromisos manuales, sin Compra, no tienen este lÃ­mite)
        model.Entity<CompromisoProv>().HasIndex(c => c.CompraId).IsUnique();

        model.Entity<Compra>().HasIndex(c => new { c.ProveedorId, c.FechaRecepcion });

        model.Entity<Adjunto>().HasIndex(a => new { a.EntidadTipo, a.EntidadId });

        // Fila Ãºnica (Id = 1) que lleva el correlativo del remito digital
        model.Entity<ContadorRemito>().HasData(new ContadorRemito { Id = 1, Ultimo = 0 });

        // Performance indexes
        model.Entity<Cliente>().HasIndex(c => c.VendedorId);
        model.Entity<Pedido>().HasIndex(p => new { p.ClienteId, p.VendedorId });
        model.Entity<Pedido>().HasIndex(p => p.Estado);
        model.Entity<Venta>().HasIndex(v => new { v.ClienteId, v.Estado });
        model.Entity<Venta>().HasIndex(v => v.FechaEntrega);                        // preparaciÃ³n y entregas filtran por fecha
        model.Entity<Venta>().HasIndex(v => new { v.EstadoEntrega, v.RepartidorId }); // "mis pedidos" del repartidor
        model.Entity<MiembroCobranza>().HasIndex(m => m.ClienteId).IsUnique().HasFilter("\"Hasta\" IS NULL");
        model.Entity<GrupoCobranza>().HasIndex(g => g.Nombre).IsUnique();
        model.Entity<Cobranza>().HasIndex(c => c.FacturaLibreId).IsUnique();
        model.Entity<Cobranza>().HasOne(c => c.FacturaLibre).WithMany().OnDelete(DeleteBehavior.Restrict);
        model.Entity<CorreccionPago>().HasOne<PagoCliente>().WithMany(p => p.Correcciones).HasForeignKey(c => c.PagoId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<PagoCliente>().ToTable(t => t.HasCheckConstraint("CK_PagoTitular", "num_nonnulls(\"ClienteId\", \"GrupoId\") = 1"));
        model.Entity<RecepcionPago>().ToTable(t => t.HasCheckConstraint("CK_RecepcionTitular", "num_nonnulls(\"ClienteId\", \"GrupoId\") = 1"));
        model.Entity<Cobranza>().HasIndex(c => new { c.VentaId, c.Estado });
        model.Entity<MovimientoStock>().HasIndex(m => new { m.ProductoId, m.Fecha });

        // Precision for money fields
        foreach (var prop in model.Model.GetEntityTypes()
            .SelectMany(e => e.GetProperties())
            .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)))
        {
            prop.SetPrecision(18);
            prop.SetScale(2);
        }

        // Avoid cascade delete cycles
        model.Entity<Venta>()
            .HasOne(v => v.Pedido)
            .WithOne(p => p.Venta)
            .HasForeignKey<Venta>(v => v.PedidoId)
            .OnDelete(DeleteBehavior.SetNull);

        // Si se elimina el usuario repartidor, la venta queda "sin asignar" en vez de borrarse
        model.Entity<Venta>()
            .HasOne(v => v.Repartidor)
            .WithMany()
            .HasForeignKey(v => v.RepartidorId)
            .OnDelete(DeleteBehavior.SetNull);

        model.Entity<MovimientoStock>()
            .HasOne(m => m.Venta)
            .WithMany(v => v.MovimientosStock)
            .HasForeignKey(m => m.VentaId)
            .OnDelete(DeleteBehavior.SetNull);

        model.Entity<MovimientoStock>()
            .HasOne(m => m.Proveedor)
            .WithMany(p => p.MovimientosStock)
            .HasForeignKey(m => m.ProveedorId)
            .OnDelete(DeleteBehavior.SetNull);

        model.Entity<MovimientoStock>()
            .HasOne(m => m.Compra)
            .WithMany(c => c.MovimientosStock)
            .HasForeignKey(m => m.CompraId)
            .OnDelete(DeleteBehavior.SetNull);

        model.Entity<CompromisoProv>()
            .HasOne(c => c.Compra)
            .WithOne(c => c.Compromiso)
            .HasForeignKey<CompromisoProv>(c => c.CompraId)
            .OnDelete(DeleteBehavior.SetNull);

        model.Entity<Cobranza>()
            .HasOne(c => c.Venta)
            .WithMany(v => v.Cobranzas)
            .HasForeignKey(c => c.VentaId)
            .OnDelete(DeleteBehavior.SetNull);

        model.Entity<StockPorProducto>()
            .HasOne(s => s.Calidad)
            .WithMany(c => c.Stocks)
            .HasForeignKey(s => s.CalidadId)
            .OnDelete(DeleteBehavior.SetNull);

        model.Entity<MovimientoStock>()
            .HasOne(m => m.Calidad)
            .WithMany(c => c.Movimientos)
            .HasForeignKey(m => m.CalidadId)
            .OnDelete(DeleteBehavior.SetNull);

        model.Entity<ItemVenta>()
            .HasOne(i => i.Calidad)
            .WithMany(c => c.ItemsVenta)
            .HasForeignKey(i => i.CalidadId)
            .OnDelete(DeleteBehavior.SetNull);

        model.Entity<ItemCompra>()
            .HasOne(i => i.Calidad)
            .WithMany(c => c.ItemsCompra)
            .HasForeignKey(i => i.CalidadId)
            .OnDelete(DeleteBehavior.SetNull);

        model.Entity<StockRealRegistrado>()
            .HasOne(s => s.Calidad)
            .WithMany()
            .HasForeignKey(s => s.CalidadId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
