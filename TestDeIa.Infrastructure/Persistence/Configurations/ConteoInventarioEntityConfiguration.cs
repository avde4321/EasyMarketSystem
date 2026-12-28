using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class ConteoInventarioEntityConfiguration : IEntityTypeConfiguration<ConteoInventarioEntity>, IEntityTypeConfiguration<ConteoInventarioDetalleEntity>
{
    public void Configure(EntityTypeBuilder<ConteoInventarioEntity> builder)
    {
        builder.ToTable("ConteosInventario");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EmpresaId).IsRequired();
        builder.Property(x => x.Estado).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Observacion).HasMaxLength(250);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasOne(x => x.Bodega).WithMany().HasForeignKey(x => x.BodegaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Detalles).WithOne(x => x.Conteo).HasForeignKey(x => x.ConteoInventarioId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.EmpresaId, x.BodegaId }).IsUnique().HasFilter("[Estado] = 'Abierto'");
        builder.HasIndex(x => new { x.EmpresaId, x.Estado, x.FechaApertura });
    }

    public void Configure(EntityTypeBuilder<ConteoInventarioDetalleEntity> builder)
    {
        builder.ToTable("ConteosInventarioDetalle");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EmpresaId).IsRequired();
        builder.Property(x => x.StockTeorico).HasPrecision(18, 4);
        builder.Property(x => x.CantidadContada).HasPrecision(18, 4);
        builder.Property(x => x.Diferencia).HasPrecision(18, 4);
        builder.HasOne(x => x.Producto).WithMany().HasForeignKey(x => x.ProductoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ConteoInventarioId, x.ProductoId }).IsUnique();
        builder.HasIndex(x => new { x.EmpresaId, x.ConteoInventarioId });
    }
}
