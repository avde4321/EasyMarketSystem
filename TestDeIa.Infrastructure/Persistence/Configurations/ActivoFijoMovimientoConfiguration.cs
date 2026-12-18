using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class ActivoFijoMovimientoConfiguration : IEntityTypeConfiguration<ActivoFijoMovimientoEntity>
{
    public void Configure(EntityTypeBuilder<ActivoFijoMovimientoEntity> b)
    {
        b.ToTable("ActivosFijosMovimientos");
        b.HasKey(x => x.Id);
        b.Property(x => x.Tipo).HasMaxLength(30).IsRequired();
        b.Property(x => x.Motivo).HasMaxLength(500);
        b.Property(x => x.Importe).HasPrecision(18, 2);
        b.HasOne<ActivoFijoEntity>().WithMany().HasForeignKey(x => x.ActivoFijoId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.EmpresaId, x.ActivoFijoId, x.Periodo }).IsUnique().HasFilter("[Periodo] IS NOT NULL");
    }
}
