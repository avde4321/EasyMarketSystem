using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class SriComprobanteRecibidoEntityConfiguration : IEntityTypeConfiguration<SriComprobanteRecibidoEntity>
{
    public void Configure(EntityTypeBuilder<SriComprobanteRecibidoEntity> builder)
    {
        builder.ToTable("SriComprobantesRecibidos");
        builder.HasKey(current => current.Id);
        builder.Property(current => current.ClaveAcceso).HasMaxLength(49).IsRequired();
        builder.Property(current => current.NumeroAutorizacion).HasMaxLength(49);
        builder.Property(current => current.RucEmisor).HasMaxLength(13).IsRequired();
        builder.Property(current => current.RazonSocialEmisor).HasMaxLength(300).IsRequired();
        builder.Property(current => current.RucReceptor).HasMaxLength(13).IsRequired();
        builder.Property(current => current.CodigoDocumento).HasMaxLength(2).IsRequired();
        builder.Property(current => current.NumeroDocumento).HasMaxLength(17).IsRequired();
        builder.Property(current => current.NumeroDocumentoSustento).HasMaxLength(17);
        builder.Property(current => current.ObservacionConciliacion).HasMaxLength(1000);
        builder.Property(current => current.BaseIva0).HasPrecision(18, 4);
        builder.Property(current => current.BaseIva5).HasPrecision(18, 4);
        builder.Property(current => current.BaseIva8).HasPrecision(18, 4);
        builder.Property(current => current.BaseIva15).HasPrecision(18, 4);
        builder.Property(current => current.IvaTotal).HasPrecision(18, 4);
        builder.Property(current => current.Total).HasPrecision(18, 4);
        builder.Property(current => current.RetencionRentaRecibida).HasPrecision(18, 4);
        builder.Property(current => current.RetencionIvaRecibida).HasPrecision(18, 4);
        builder.Property(current => current.TipoDocumento).HasConversion<byte>();
        builder.Property(current => current.EstadoConciliacion).HasConversion<byte>();
        builder.HasIndex(current => new { current.EmpresaId, current.ClaveAcceso }).IsUnique();
        builder.HasIndex(current => new { current.EmpresaId, current.EstadoConciliacion, current.FechaEmision });
        builder.HasOne<CompraEntity>()
            .WithMany()
            .HasForeignKey(current => current.CompraId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<FacturaEntity>()
            .WithMany()
            .HasForeignKey(current => current.FacturaId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<ComprobanteRetencionEntity>()
            .WithMany()
            .HasForeignKey(current => current.RetencionEmitidaId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
