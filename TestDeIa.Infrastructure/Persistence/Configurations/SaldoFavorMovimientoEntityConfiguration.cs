using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class SaldoFavorMovimientoEntityConfiguration : IEntityTypeConfiguration<SaldoFavorMovimientoEntity>
{
    public void Configure(EntityTypeBuilder<SaldoFavorMovimientoEntity> b)
    {
        b.ToTable("SaldoFavorMovimientos"); b.HasKey(x => x.Id);
        b.Property(x => x.Tipo).HasMaxLength(20).IsRequired();
        b.Property(x => x.ClaveIdempotencia).HasMaxLength(120).IsRequired();
        b.Property(x => x.Monto).HasPrecision(18, 2);
        b.Property(x => x.SaldoPosterior).HasPrecision(18, 2);
        b.HasIndex(x => new { x.EmpresaId, x.ClaveIdempotencia }).IsUnique();
        b.HasIndex(x => new { x.EmpresaId, x.ClienteId, x.CreatedAt });
        b.HasOne<SaldoFavorCuentaEntity>().WithMany().HasForeignKey(x => x.CuentaId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<FacturaEntity>().WithMany().HasForeignKey(x => x.FacturaId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<EmpresaEmisoraEntity>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
    }
}
