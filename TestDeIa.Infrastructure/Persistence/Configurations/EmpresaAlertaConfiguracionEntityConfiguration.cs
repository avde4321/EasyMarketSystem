using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class EmpresaAlertaConfiguracionEntityConfiguration : IEntityTypeConfiguration<EmpresaAlertaConfiguracionEntity>
{
    public void Configure(EntityTypeBuilder<EmpresaAlertaConfiguracionEntity> builder)
    {
        builder.ToTable("EmpresaAlertaConfiguraciones");
        builder.HasKey(x => x.EmpresaId);
        builder.Property(x => x.CertificadoAvisoDias).HasDefaultValue(30);
        builder.Property(x => x.SriPendienteHoras).HasDefaultValue(2);
        builder.Property(x => x.RetencionPlazoDias).HasDefaultValue(5);
        builder.HasOne<EmpresaEmisoraEntity>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
    }
}
