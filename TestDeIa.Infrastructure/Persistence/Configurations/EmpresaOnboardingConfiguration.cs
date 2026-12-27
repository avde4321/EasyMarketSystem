using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class EmpresaOnboardingConfiguration : IEntityTypeConfiguration<EmpresaOnboardingEntity>
{
    public void Configure(EntityTypeBuilder<EmpresaOnboardingEntity> builder)
    {
        builder.ToTable("EmpresaOnboarding");
        builder.HasKey(x => x.EmpresaId);
        builder.Property(x => x.EmpresaId).ValueGeneratedNever();
        builder.Property(x => x.UltimoPasoVisto).HasMaxLength(40);
        builder.HasOne<EmpresaEmisoraEntity>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Cascade);
    }
}
