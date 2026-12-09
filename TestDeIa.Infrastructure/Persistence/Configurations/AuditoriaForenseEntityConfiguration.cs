using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class AuditoriaForenseEntityConfiguration : IEntityTypeConfiguration<AuditoriaForenseEntity>
{
    public void Configure(EntityTypeBuilder<AuditoriaForenseEntity> builder)
    {
        builder.ToTable("AuditoriaForense");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Accion).HasMaxLength(80).IsRequired();
        builder.Property(item => item.Entidad).HasMaxLength(120).IsRequired();
        builder.Property(item => item.ValoresAntesJson).HasColumnType("nvarchar(max)");
        builder.Property(item => item.ValoresDespuesJson).HasColumnType("nvarchar(max)");
        builder.Property(item => item.DireccionIp).HasMaxLength(64).IsUnicode(false);
        builder.Property(item => item.CorrelationId).HasMaxLength(64).IsUnicode(false).IsRequired();
        builder.HasIndex(item => new { item.EmpresaId, item.FechaUtc });
        builder.HasIndex(item => new { item.EmpresaId, item.Accion, item.FechaUtc });
        builder.HasOne<EmpresaEmisoraEntity>().WithMany().HasForeignKey(item => item.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SecurityUserEntity>().WithMany().HasForeignKey(item => item.UsuarioEjecutorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SecurityUserEntity>().WithMany().HasForeignKey(item => item.UsuarioAutorizadorId).OnDelete(DeleteBehavior.Restrict);
    }
}
