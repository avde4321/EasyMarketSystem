using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class EmpresaCobranzaConfiguracionEntityConfiguration : IEntityTypeConfiguration<EmpresaCobranzaConfiguracionEntity>
{
    public void Configure(EntityTypeBuilder<EmpresaCobranzaConfiguracionEntity> builder)
    {
        builder.ToTable("EmpresaCobranzaConfiguraciones");
        builder.HasKey(x => x.EmpresaId);
        builder.Property(x => x.DiasAvisoPrevio).HasDefaultValue(3);
        builder.Property(x => x.DiasFrecuenciaMora).HasDefaultValue(7);
        builder.Property(x => x.DiasCreditoPorDefecto).HasDefaultValue(0);
        builder.Property(x => x.DiasVigenciaToken).HasDefaultValue(30);
        builder.HasOne<EmpresaEmisoraEntity>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
    }
}
