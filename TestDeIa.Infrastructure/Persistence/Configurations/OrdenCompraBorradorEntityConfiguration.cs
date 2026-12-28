using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class OrdenCompraBorradorEntityConfiguration : IEntityTypeConfiguration<OrdenCompraBorradorEntity>, IEntityTypeConfiguration<OrdenCompraBorradorDetalleEntity>
{
    public void Configure(EntityTypeBuilder<OrdenCompraBorradorEntity> builder)
    {
        builder.ToTable("OrdenesCompraBorrador");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EmpresaId).IsRequired();
        builder.Property(x => x.Estado).HasMaxLength(20).IsRequired();
        builder.HasMany(x => x.Detalles).WithOne(x => x.Orden).HasForeignKey(x => x.OrdenCompraBorradorId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.EmpresaId, x.Estado, x.FechaCreacion });
    }

    public void Configure(EntityTypeBuilder<OrdenCompraBorradorDetalleEntity> builder)
    {
        builder.ToTable("OrdenesCompraBorradorDetalle");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EmpresaId).IsRequired();
        builder.Property(x => x.CantidadSugerida).HasPrecision(18, 4);
        builder.HasIndex(x => new { x.EmpresaId, x.OrdenCompraBorradorId });
        builder.HasOne<ProductoEntity>().WithMany().HasForeignKey(x => x.ProductoId).OnDelete(DeleteBehavior.Restrict);
    }
}
