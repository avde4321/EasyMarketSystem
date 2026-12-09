using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class SaldoFavorCuentaEntityConfiguration : IEntityTypeConfiguration<SaldoFavorCuentaEntity>
{
    public void Configure(EntityTypeBuilder<SaldoFavorCuentaEntity> b)
    {
        b.ToTable("SaldoFavorCuentas"); b.HasKey(x => x.Id);
        b.Property(x => x.SaldoActual).HasPrecision(18, 2);
        b.HasIndex(x => new { x.EmpresaId, x.ClienteId }).IsUnique();
        b.HasOne<EmpresaEmisoraEntity>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
    }
}
