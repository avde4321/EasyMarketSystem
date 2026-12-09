using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class PromocionPrecioDetalleEntityConfiguration : IEntityTypeConfiguration<PromocionPrecioDetalleEntity>
{
    public void Configure(EntityTypeBuilder<PromocionPrecioDetalleEntity> b)
    {
        b.ToTable("PromocionPrecioDetalles"); b.HasKey(x => x.Id);
        b.Property(x => x.CantidadRequerida).HasPrecision(18, 4);
        b.HasIndex(x => new { x.EmpresaId, x.PromocionId, x.ProductoId }).IsUnique();
        b.HasOne(x => x.Promocion).WithMany(x => x.Detalles).HasForeignKey(x => x.PromocionId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<ProductoEntity>().WithMany().HasForeignKey(x => x.ProductoId).OnDelete(DeleteBehavior.Restrict);
    }
}
