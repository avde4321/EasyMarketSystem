using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class CajaCierreDetalleEntityConfiguration : IEntityTypeConfiguration<CajaCierreDetalleEntity>
{
    public void Configure(EntityTypeBuilder<CajaCierreDetalleEntity> builder)
    {
        builder.ToTable("CajaCierreDetalles");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.CodigoMedioPago).HasMaxLength(2).IsUnicode(false).IsRequired();
        builder.Property(item => item.Denominacion).HasPrecision(18, 4);
        builder.Property(item => item.MontoDeclarado).HasPrecision(18, 4);
        builder.HasIndex(item => new { item.EmpresaId, item.CajaSesionId });
        builder.HasOne<CajaSesionEntity>().WithMany(session => session.DetallesCierre).HasForeignKey(item => item.CajaSesionId).OnDelete(DeleteBehavior.Restrict);
    }
}
