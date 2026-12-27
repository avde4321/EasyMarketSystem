using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection;
using System.Text.Json;
using TestDeIa.Application.Common;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence;

public sealed class TestDeIaDbContext : DbContext
{
    private readonly ITenantContextAccessor tenantContextAccessor;
    private readonly CertificateProtection certificateProtection;
    private static readonly IDataProtectionProvider TestProtection = new EphemeralDataProtectionProvider();

    public async Task ProtectLegacyCertificatesAsync(CancellationToken cancellationToken)
    {
        if (!Database.IsSqlServer()) return;
        var ids = await Database.SqlQueryRaw<Guid>("SELECT [Id] AS [Value] FROM [CertificadosDigitalesEmpresa] WHERE [Clave] NOT LIKE N'dp:v1:%' OR SUBSTRING([Contenido],1,6) <> 0x454D4450313A").ToListAsync(cancellationToken);
        foreach (var id in ids)
        {
            var item = await Set<CertificadoDigitalEmpresaEntity>().IgnoreQueryFilters().SingleAsync(x => x.Id == id, cancellationToken);
            Entry(item).Property(x => x.Clave).IsModified = true;
            Entry(item).Property(x => x.Contenido).IsModified = true;
            await SaveChangesAsync(cancellationToken);
            Entry(item).State = EntityState.Detached;
        }
        var companies = await Database.SqlQueryRaw<Guid>("SELECT [Id] AS [Value] FROM [EmpresasEmisoras] WHERE ([CertificadoClave] IS NOT NULL AND [CertificadoClave] NOT LIKE N'dp:v1:%') OR ([CertificadoContenido] IS NOT NULL AND SUBSTRING([CertificadoContenido],1,6) <> 0x454D4450313A)").ToListAsync(cancellationToken);
        foreach (var id in companies)
        {
            var item = await Set<EmpresaEmisoraEntity>().IgnoreQueryFilters().SingleAsync(x => x.Id == id, cancellationToken);
            if (item.CertificadoClave is not null) Entry(item).Property(x => x.CertificadoClave).IsModified = true;
            if (item.CertificadoContenido is not null) Entry(item).Property(x => x.CertificadoContenido).IsModified = true;
            await SaveChangesAsync(cancellationToken);
            Entry(item).State = EntityState.Detached;
        }
    }

    public TestDeIaDbContext(DbContextOptions<TestDeIaDbContext> options, ITenantContextAccessor tenantContextAccessor, IDataProtectionProvider? protection = null)
        : base(options)
    {
        this.tenantContextAccessor = tenantContextAccessor;
        certificateProtection = new CertificateProtection(protection ?? TestProtection);
    }

    public DbSet<SecurityUserEntity> SecurityUsers => Set<SecurityUserEntity>();
    public DbSet<CatalogoEntity> Catalogos => Set<CatalogoEntity>();
    public DbSet<CatalogoItemEntity> CatalogoItems => Set<CatalogoItemEntity>();
    public DbSet<GeoRegionEntity> GeoRegiones => Set<GeoRegionEntity>();
    public DbSet<GeoProvinciaEntity> GeoProvincias => Set<GeoProvinciaEntity>();
    public DbSet<GeoCiudadEntity> GeoCiudades => Set<GeoCiudadEntity>();
    public DbSet<GeoSectorEntity> GeoSectores => Set<GeoSectorEntity>();

    public DbSet<SecurityRoleEntity> SecurityRoles => Set<SecurityRoleEntity>();
    public DbSet<SecurityPermisoEntity> SecurityPermisos => Set<SecurityPermisoEntity>();
    public DbSet<SecurityRolPermisoEntity> SecurityRolPermisos => Set<SecurityRolPermisoEntity>();
    public DbSet<SecurityAuditLogEntity> SecurityAuditLogs => Set<SecurityAuditLogEntity>();
    public DbSet<SaasPlanEntity> SaasPlanes => Set<SaasPlanEntity>();
    public DbSet<SaasSuscripcionEntity> SaasSuscripciones => Set<SaasSuscripcionEntity>();
    public DbSet<SaasPagoRegistroEntity> SaasPagoRegistros => Set<SaasPagoRegistroEntity>();
    public DbSet<SaasFacturaCupoEntity> SaasFacturaCupos => Set<SaasFacturaCupoEntity>();

    public DbSet<SecurityUserRoleEntity> SecurityUserRoles => Set<SecurityUserRoleEntity>();

    public DbSet<SecurityUserEmpresaEntity> SecurityUserEmpresas => Set<SecurityUserEmpresaEntity>();
    public DbSet<EmpresaSupervisorPinEntity> EmpresaSupervisorPins => Set<EmpresaSupervisorPinEntity>();
    public DbSet<ContextualPinEntity> ContextualPins => Set<ContextualPinEntity>();
    public DbSet<EmpresaAuditoriaConfiguracionEntity> EmpresaAuditoriaConfiguraciones => Set<EmpresaAuditoriaConfiguracionEntity>();
    public DbSet<AuditoriaForenseEntity> AuditoriaForense => Set<AuditoriaForenseEntity>();
    public DbSet<ApiKeyEntity> ApiKeys => Set<ApiKeyEntity>();
    public DbSet<WebhookSubscriptionEntity> WebhookSubscriptions => Set<WebhookSubscriptionEntity>();
    public DbSet<WebhookDeliveryEntity> WebhookDeliveries => Set<WebhookDeliveryEntity>();

    public DbSet<ClienteEntity> Clientes => Set<ClienteEntity>();

    public DbSet<EmpleadoEntity> Empleados => Set<EmpleadoEntity>();
    public DbSet<ProveedorEntity> Proveedores => Set<ProveedorEntity>();
    public DbSet<ActivoFijoEntity> ActivosFijos => Set<ActivoFijoEntity>();
    public DbSet<CompraEntity> Compras => Set<CompraEntity>();
    public DbSet<CompraDetalleEntity> CompraDetalles => Set<CompraDetalleEntity>();
    public DbSet<FacturaCompraXmlLogEntity> FacturaCompraXmlLogs => Set<FacturaCompraXmlLogEntity>();
    public DbSet<SriRecibidoLoteEntity> SriRecibidoLotes => Set<SriRecibidoLoteEntity>();
    public DbSet<SriComprobanteRecibidoEntity> SriComprobantesRecibidos => Set<SriComprobanteRecibidoEntity>();
    public DbSet<EstudioMercadoCompraEntity> EstudiosMercadoCompra => Set<EstudioMercadoCompraEntity>();
    public DbSet<CuentaPorPagarEntity> CuentasPorPagar => Set<CuentaPorPagarEntity>();
    public DbSet<PagoCxPEntity> PagosCxP => Set<PagoCxPEntity>();
    public DbSet<MemoriaAnalisisFiscalEntity> MemoriasAnalisisFiscal => Set<MemoriaAnalisisFiscalEntity>();
    public DbSet<CuentaContableEntity> CuentasContables => Set<CuentaContableEntity>();
    public DbSet<PeriodoContableEntity> PeriodosContables => Set<PeriodoContableEntity>();
    public DbSet<AsientoContableEntity> AsientosContables => Set<AsientoContableEntity>();
    public DbSet<AsientoDetalleEntity> AsientosDetalle => Set<AsientoDetalleEntity>();
    public DbSet<CuentaBancariaEntity> CuentasBancarias => Set<CuentaBancariaEntity>();
    public DbSet<ExtractoBancarioHeaderEntity> ExtractoBancarioHeaders => Set<ExtractoBancarioHeaderEntity>();
    public DbSet<ExtractoBancarioDetalleEntity> ExtractoBancarioDetalles => Set<ExtractoBancarioDetalleEntity>();
    public DbSet<MovimientoTesoreriaEntity> MovimientosTesoreria => Set<MovimientoTesoreriaEntity>();

    public DbSet<EmpresaEmisoraEntity> EmpresasEmisoras => Set<EmpresaEmisoraEntity>();
    public DbSet<EmpresaPuntoEmisionEntity> EmpresaPuntosEmision => Set<EmpresaPuntoEmisionEntity>();
    public DbSet<CertificadoDigitalEmpresaEntity> CertificadosDigitalesEmpresa => Set<CertificadoDigitalEmpresaEntity>();
    public DbSet<EmpresaAlertaConfiguracionEntity> EmpresaAlertaConfiguraciones => Set<EmpresaAlertaConfiguracionEntity>();
    public DbSet<EmpresaAlertaEntity> EmpresaAlertas => Set<EmpresaAlertaEntity>();
    public DbSet<EmpresaCobranzaConfiguracionEntity> EmpresaCobranzaConfiguraciones => Set<EmpresaCobranzaConfiguracionEntity>();
    public DbSet<CobranzaGestionEntity> CobranzaGestiones => Set<CobranzaGestionEntity>();
    public DbSet<PortalClienteTokenEntity> PortalClienteTokens => Set<PortalClienteTokenEntity>();
    public DbSet<ListaPrecioEntity> ListasPrecio => Set<ListaPrecioEntity>();
    public DbSet<ListaPrecioReglaEntity> ListaPrecioReglas => Set<ListaPrecioReglaEntity>();
    public DbSet<PromocionPrecioEntity> PromocionesPrecio => Set<PromocionPrecioEntity>();
    public DbSet<PromocionPrecioDetalleEntity> PromocionPrecioDetalles => Set<PromocionPrecioDetalleEntity>();
    public DbSet<SaldoFavorCuentaEntity> SaldoFavorCuentas => Set<SaldoFavorCuentaEntity>();
    public DbSet<SaldoFavorMovimientoEntity> SaldoFavorMovimientos => Set<SaldoFavorMovimientoEntity>();
    public DbSet<EmpresaConfiguracionServiciosEntity> EmpresaConfiguracionServicios => Set<EmpresaConfiguracionServiciosEntity>();
    public DbSet<EmpresaSmtpConfiguracionEntity> EmpresaSmtpConfiguraciones => Set<EmpresaSmtpConfiguracionEntity>();
    public DbSet<TransaccionPagoDigitalEntity> TransaccionesPagosDigitales => Set<TransaccionPagoDigitalEntity>();
    public DbSet<WhatsAppNotificacionLogEntity> WhatsAppNotificacionesLog => Set<WhatsAppNotificacionLogEntity>();

    public DbSet<PersonaEntity> Personas => Set<PersonaEntity>();
    public DbSet<PersonaNaturalEntity> PersonasNaturales => Set<PersonaNaturalEntity>();
    public DbSet<EmpresaClienteEntity> EmpresasCliente => Set<EmpresaClienteEntity>();

    public DbSet<ProductoEntity> Productos => Set<ProductoEntity>();
    public DbSet<BodegaEntity> Bodegas => Set<BodegaEntity>();
    public DbSet<ProductoBodegaEntity> ProductosBodega => Set<ProductoBodegaEntity>();

    public DbSet<ConteoInventarioEntity> ConteosInventario => Set<ConteoInventarioEntity>();
    public DbSet<ConteoInventarioDetalleEntity> ConteosInventarioDetalle => Set<ConteoInventarioDetalleEntity>();
    public DbSet<OrdenCompraBorradorEntity> OrdenesCompraBorrador => Set<OrdenCompraBorradorEntity>();
    public DbSet<OrdenCompraBorradorDetalleEntity> OrdenesCompraBorradorDetalle => Set<OrdenCompraBorradorDetalleEntity>();

    public DbSet<KardexMovimientoEntity> KardexMovimientos => Set<KardexMovimientoEntity>();
    public DbSet<TransferenciaInventarioEntity> TransferenciasInventario => Set<TransferenciaInventarioEntity>();
    public DbSet<TransferenciaInventarioDetalleEntity> TransferenciasInventarioDetalle => Set<TransferenciaInventarioDetalleEntity>();

    public DbSet<FacturaEntity> Facturas => Set<FacturaEntity>();
    public DbSet<FacturaSecuencialEntity> FacturaSecuenciales => Set<FacturaSecuencialEntity>();
    public DbSet<CajaSesionEntity> CajaSesiones => Set<CajaSesionEntity>();
    public DbSet<CajaCierreDetalleEntity> CajaCierreDetalles => Set<CajaCierreDetalleEntity>();
    public DbSet<CajaMovimientoEntity> CajaMovimientos => Set<CajaMovimientoEntity>();
    public DbSet<FacturaPagoEntity> FacturaPagos => Set<FacturaPagoEntity>();

    public DbSet<FacturaDetalleEntity> FacturaDetalles => Set<FacturaDetalleEntity>();

    public DbSet<FacturaSriEventoEntity> FacturaSriEventos => Set<FacturaSriEventoEntity>();
    public DbSet<ComprobanteCabeceraEntity> ComprobanteCabecera => Set<ComprobanteCabeceraEntity>();
    public DbSet<ComprobanteDetalleEntity> ComprobanteDetalle => Set<ComprobanteDetalleEntity>();
    public DbSet<ColaProcesamientoSriEntity> ColaProcesamientoSRI => Set<ColaProcesamientoSriEntity>();
    public DbSet<DocumentoAdjuntoEntity> DocumentosAdjuntos => Set<DocumentoAdjuntoEntity>();
    public DbSet<SriEstadoComprobanteEntity> SriEstadosComprobante => Set<SriEstadoComprobanteEntity>();
    public DbSet<SriCatalogoErrorEntity> SriCatalogoErrores => Set<SriCatalogoErrorEntity>();
    public DbSet<SriHistorialEstadoComprobanteEntity> SriHistorialEstadosComprobante => Set<SriHistorialEstadoComprobanteEntity>();
    public DbSet<ProformaEntity> Proformas => Set<ProformaEntity>();
    public DbSet<ProformaDetalleEntity> ProformaDetalles => Set<ProformaDetalleEntity>();
    public DbSet<ComprobanteRetencionEntity> ComprobantesRetencion => Set<ComprobanteRetencionEntity>();
    public DbSet<ComprobanteRetencionDetalleEntity> ComprobanteRetencionDetalles => Set<ComprobanteRetencionDetalleEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TestDeIaDbContext).Assembly);
        modelBuilder.Entity<EmpresaOnboardingEntity>()
            .HasQueryFilter(x => x.EmpresaId == tenantContextAccessor.EmpresaId);
        var protection = certificateProtection;
        modelBuilder.Entity<CertificadoDigitalEmpresaEntity>().Property(x => x.Clave)
            .HasMaxLength(1024).HasConversion(v => protection.ProtectPassword(v), v => protection.ReadPassword(v));
        modelBuilder.Entity<CertificadoDigitalEmpresaEntity>().Property(x => x.Contenido)
            .HasConversion(v => protection.ProtectContent(v), v => protection.ReadContent(v));
        modelBuilder.Entity<EmpresaEmisoraEntity>().Property(x => x.CertificadoClave)
            .HasMaxLength(1024).HasConversion(v => protection.ProtectPassword(v!), v => protection.ReadPassword(v));
        modelBuilder.Entity<EmpresaEmisoraEntity>().Property(x => x.CertificadoContenido)
            .HasConversion(v => protection.ProtectContent(v!), v => protection.ReadContent(v));
        modelBuilder.Entity<SecurityRoleEntity>()
            .HasQueryFilter(role => role.EmpresaId == null || role.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<SecurityRolPermisoEntity>()
            .HasQueryFilter(link => tenantContextAccessor.IsSystemContext || link.Role.EmpresaId == null || link.Role.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<SaasPagoRegistroEntity>()
            .HasQueryFilter(x => tenantContextAccessor.IsSystemContext || x.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<SaasFacturaCupoEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<NumeracionHistorialEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<EmpresaSmtpConfiguracionEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<SriRecibidoLoteEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<SriComprobanteRecibidoEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<ConteoInventarioEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<OrdenCompraBorradorEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<ConteoInventarioDetalleEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<OrdenCompraBorradorDetalleEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);

        modelBuilder.Entity<PersonaEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<PersonaNaturalEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<EmpresaClienteEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<ClienteEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<EmpleadoEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<ProveedorEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<ActivoFijoEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<ActivoFijoMovimientoEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<CompraEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<CompraDetalleEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.Compra.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<FacturaCompraXmlLogEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<EstudioMercadoCompraEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<CuentaPorPagarEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<PagoCxPEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.CuentaPorPagar.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<MemoriaAnalisisFiscalEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<CuentaContableEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<PeriodoContableEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<AsientoContableEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<AsientoDetalleEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.AsientoContable.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<CuentaBancariaEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<ExtractoBancarioHeaderEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.CuentaBancaria.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<ExtractoBancarioDetalleEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<MovimientoTesoreriaEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<ProductoEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<BodegaEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<ProductoBodegaEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<KardexMovimientoEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<TransferenciaInventarioEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<TransferenciaInventarioDetalleEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.TransferenciaInventario.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<FacturaEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<CajaSesionEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<CajaCierreDetalleEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<CajaMovimientoEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<FacturaPagoEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<FacturaDetalleEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.Factura.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<FacturaSriEventoEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.Factura.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<FacturaSecuencialEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<ComprobanteCabeceraEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<ComprobanteDetalleEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.ComprobanteCabecera.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<ColaProcesamientoSriEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<DocumentoAdjuntoEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<SriHistorialEstadoComprobanteEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<ProformaEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<ProformaDetalleEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.Proforma.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<ComprobanteRetencionEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<ComprobanteRetencionDetalleEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.ComprobanteRetencion.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<SecurityUserEntity>()
            .HasQueryFilter(entity =>
                tenantContextAccessor.IsSystemContext ||
                entity.EmpresasAcceso.Any(link => link.EmpresaId == tenantContextAccessor.EmpresaId && link.IsActive));
        modelBuilder.Entity<SecurityAuditLogEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<SaasSuscripcionEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<SecurityUserRoleEntity>()
            .HasQueryFilter(entity =>
                tenantContextAccessor.IsSystemContext ||
                entity.User.EmpresasAcceso.Any(link => link.EmpresaId == tenantContextAccessor.EmpresaId && link.IsActive));
        modelBuilder.Entity<SecurityUserEmpresaEntity>()
            .HasQueryFilter(entity =>
                tenantContextAccessor.IsSystemContext ||
                entity.EmpresaId == tenantContextAccessor.EmpresaId ||
                (tenantContextAccessor.UserId.HasValue && entity.SecurityUserId == tenantContextAccessor.UserId.Value));
        modelBuilder.Entity<EmpresaSupervisorPinEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<ContextualPinEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<EmpresaAuditoriaConfiguracionEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<AuditoriaForenseEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<ApiKeyEntity>().HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<WebhookSubscriptionEntity>().HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<WebhookDeliveryEntity>().HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<SecurityUserPuntoEmisionEntity>()
            .HasQueryFilter(entity =>
                tenantContextAccessor.IsSystemContext ||
                entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<EmpresaEmisoraEntity>()
            .HasQueryFilter(entity =>
                tenantContextAccessor.IsSystemContext ||
                (!tenantContextAccessor.IsPlatformOwner && tenantContextAccessor.IsApiKeyContext && entity.Id == tenantContextAccessor.EmpresaId) ||
                (!tenantContextAccessor.IsPlatformOwner && tenantContextAccessor.UserId.HasValue && entity.UserAssignments.Any(link => link.SecurityUserId == tenantContextAccessor.UserId.Value && link.IsActive)));
        modelBuilder.Entity<EmpresaPuntoEmisionEntity>()
            .HasQueryFilter(entity =>
                tenantContextAccessor.IsSystemContext ||
                (!tenantContextAccessor.IsPlatformOwner && tenantContextAccessor.UserId.HasValue && entity.Empresa.UserAssignments.Any(link => link.SecurityUserId == tenantContextAccessor.UserId.Value && link.IsActive)));
        modelBuilder.Entity<CertificadoDigitalEmpresaEntity>()
            .HasQueryFilter(entity =>
                tenantContextAccessor.IsSystemContext ||
                (!tenantContextAccessor.IsPlatformOwner && tenantContextAccessor.UserId.HasValue && entity.Empresa.UserAssignments.Any(link => link.SecurityUserId == tenantContextAccessor.UserId.Value && link.IsActive)));
        modelBuilder.Entity<EmpresaConfiguracionServiciosEntity>()
            .HasQueryFilter(entity =>
                tenantContextAccessor.IsSystemContext ||
                (!tenantContextAccessor.IsPlatformOwner && tenantContextAccessor.UserId.HasValue && entity.Empresa.UserAssignments.Any(link => link.SecurityUserId == tenantContextAccessor.UserId.Value && link.IsActive)));
        modelBuilder.Entity<TransaccionPagoDigitalEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<WhatsAppNotificacionLogEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<EmpresaAlertaConfiguracionEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<EmpresaAlertaEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<EmpresaCobranzaConfiguracionEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<CobranzaGestionEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<PortalClienteTokenEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<ListaPrecioEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<ListaPrecioReglaEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<PromocionPrecioEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<PromocionPrecioDetalleEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<SaldoFavorCuentaEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
        modelBuilder.Entity<SaldoFavorMovimientoEntity>()
            .HasQueryFilter(entity => tenantContextAccessor.IsSystemContext || entity.EmpresaId == tenantContextAccessor.EmpresaId);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnforceForensicAppendOnly();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnforceForensicAppendOnly();
        await QueueWebhookEventsAsync(cancellationToken);
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private async Task QueueWebhookEventsAsync(CancellationToken cancellationToken)
    {
        var events = new List<(Guid EmpresaId, Guid EventId, string Name, object Payload)>();
        foreach (var entry in ChangeTracker.Entries<FacturaEntity>().Where(x => x.State == EntityState.Modified && x.Property(y => y.Estado).IsModified))
        {
            if (entry.Property(x => x.Estado).OriginalValue != entry.Entity.Estado && entry.Entity.Estado.ToString().Equals("AUTORIZADO", StringComparison.OrdinalIgnoreCase))
                events.Add((entry.Entity.EmpresaId, entry.Entity.Id, "invoice.authorized", new { facturaId = entry.Entity.Id, entry.Entity.Secuencial, entry.Entity.ClaveAcceso, entry.Entity.NumeroAutorizacion, entry.Entity.Total, entry.Entity.FechaEmision }));
        }
        foreach (var entry in ChangeTracker.Entries<KardexMovimientoEntity>().Where(x => x.State == EntityState.Added))
            events.Add((entry.Entity.EmpresaId, entry.Entity.Id, "stock.changed", new { entry.Entity.ProductoId, entry.Entity.BodegaId, entry.Entity.StockAnterior, entry.Entity.StockNuevo, entry.Entity.FechaMovimiento, entry.Entity.Concepto }));
        foreach (var eventEntry in ChangeTracker.Entries<FacturaSriEventoEntity>().Where(x => x.State == EntityState.Added && x.Entity.Estado.ToString().Equals("AUTORIZADO", StringComparison.OrdinalIgnoreCase)))
        {
            if (!tenantContextAccessor.EmpresaId.HasValue && !tenantContextAccessor.IsSystemContext) continue;
            var invoiceQuery = Facturas.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.Id == eventEntry.Entity.FacturaId && x.EmpresaId != Guid.Empty);
            if (tenantContextAccessor.EmpresaId.HasValue) invoiceQuery = invoiceQuery.Where(x => x.EmpresaId == tenantContextAccessor.EmpresaId.Value);
            var invoice = await invoiceQuery
                .Select(x => new { x.Id, x.EmpresaId, x.Secuencial, x.ClaveAcceso, x.NumeroAutorizacion, x.Total, x.FechaEmision })
                .SingleOrDefaultAsync(cancellationToken);
            if (invoice is not null)
                events.Add((invoice.EmpresaId, invoice.Id, "invoice.authorized", new { facturaId = invoice.Id, invoice.Secuencial, invoice.ClaveAcceso, invoice.NumeroAutorizacion, invoice.Total, invoice.FechaEmision }));
        }
        if (events.Count == 0) return;

        foreach (var batch in events.GroupBy(x => x.EmpresaId))
        {
            if (batch.Key == Guid.Empty) continue;
            var subscriptions = await WebhookSubscriptions.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.EmpresaId == batch.Key && x.IsActive).ToListAsync(cancellationToken);
            var tenantEvents = batch.GroupBy(x => (x.EventId, x.Name)).Select(x => x.First()).ToArray();
            if (subscriptions.Count == 0 || tenantEvents.Length == 0) continue;
            var eventIds = tenantEvents.Select(x => x.EventId).Distinct().ToArray();
            var subscriptionIds = subscriptions.Select(x => x.Id).ToArray();
            var existing = await WebhookDeliveries.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.EmpresaId == batch.Key && eventIds.Contains(x.EventId) && subscriptionIds.Contains(x.SubscriptionId))
                .Select(x => new { x.SubscriptionId, x.EventId }).ToListAsync(cancellationToken);
            var knownPairs = existing.Select(x => (x.SubscriptionId, x.EventId)).ToHashSet();
            foreach (var item in tenantEvents)
            foreach (var subscription in subscriptions)
            {
                if (!JsonSerializer.Deserialize<string[]>(subscription.EventosJson)!.Contains(item.Name, StringComparer.OrdinalIgnoreCase)) continue;
                if (!knownPairs.Add((subscription.Id, item.EventId))) continue;
                var payload = JsonSerializer.Serialize(new { id = item.EventId, type = item.Name, occurredAt = DateTimeOffset.UtcNow, empresaId = item.EmpresaId, data = item.Payload });
                WebhookDeliveries.Add(new WebhookDeliveryEntity { Id = Guid.NewGuid(), EmpresaId = item.EmpresaId, SubscriptionId = subscription.Id, EventId = item.EventId, Evento = item.Name, PayloadJson = payload, Estado = "Pendiente", ProximoIntentoAt = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow });
            }
        }
    }

    private void EnforceForensicAppendOnly()
    {
        if (ChangeTracker.Entries<AuditoriaForenseEntity>().Any(entry => entry.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("La bitácora forense es inmutable: solo permite inserciones.");
        }
    }
}



