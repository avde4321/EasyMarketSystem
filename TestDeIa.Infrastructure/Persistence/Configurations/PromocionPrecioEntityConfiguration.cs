using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class PromocionPrecioEntityConfiguration : IEntityTypeConfiguration<PromocionPrecioEntity>
{
    public void Configure(EntityTypeBuilder<PromocionPrecioEntity> b)
    {
        b.ToTable("PromocionesPrecio"); b.HasKey(x => x.Id);
        b.Property(x => x.Nombre).HasMaxLength(120).IsRequired();
        b.Property(x => x.SegmentoCliente).HasMaxLength(60);
        b.Property(x => x.TipoBeneficio).HasMaxLength(20).IsRequired();
        b.Property(x => x.ValorBeneficio).HasPrecision(18, 4);
        b.HasIndex(x => new { x.EmpresaId, x.IsActive, x.VigenteDesde, x.VigenteHasta });
        b.HasOne<EmpresaEmisoraEntity>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
    }
}
