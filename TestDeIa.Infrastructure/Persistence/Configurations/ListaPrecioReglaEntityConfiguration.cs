using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class ListaPrecioReglaEntityConfiguration : IEntityTypeConfiguration<ListaPrecioReglaEntity>
{
    public void Configure(EntityTypeBuilder<ListaPrecioReglaEntity> b)
    {
        b.ToTable("ListaPrecioReglas"); b.HasKey(x => x.Id);
        b.Property(x => x.CantidadMinima).HasPrecision(18, 4);
        b.Property(x => x.PrecioUnitario).HasPrecision(18, 4);
        b.HasIndex(x => new { x.EmpresaId, x.ListaPrecioId, x.ProductoId, x.CantidadMinima }).IsUnique();
        b.HasOne(x => x.ListaPrecio).WithMany(x => x.Reglas).HasForeignKey(x => x.ListaPrecioId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<ProductoEntity>().WithMany().HasForeignKey(x => x.ProductoId).OnDelete(DeleteBehavior.Restrict);
    }
}
