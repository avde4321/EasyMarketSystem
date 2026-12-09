using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class EmpresaAlertaEntityConfiguration : IEntityTypeConfiguration<EmpresaAlertaEntity>
{
    public void Configure(EntityTypeBuilder<EmpresaAlertaEntity> builder)
    {
        builder.ToTable("EmpresaAlertas");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Clave).HasMaxLength(180).IsRequired();
        builder.Property(x => x.Severidad).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Modulo).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Titulo).HasMaxLength(180).IsRequired();
        builder.Property(x => x.Detalle).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.Enlace).HasMaxLength(300).IsRequired();
        builder.Property(x => x.Estado).HasMaxLength(20).IsRequired();
        builder.HasIndex(x => new { x.EmpresaId, x.Estado, x.Severidad, x.UltimaEvaluacionAt });
        builder.HasIndex(x => new { x.EmpresaId, x.Clave }).IsUnique().HasFilter("[Estado] <> 'Resuelta'");
        builder.HasOne<EmpresaEmisoraEntity>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
    }
}
