using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class PortalClienteTokenEntityConfiguration : IEntityTypeConfiguration<PortalClienteTokenEntity>
{
    public void Configure(EntityTypeBuilder<PortalClienteTokenEntity> builder)
    {
        builder.ToTable("PortalClienteTokens");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TokenProtegido).HasMaxLength(2000).IsRequired();
        builder.HasIndex(x => new { x.EmpresaId, x.ClienteId, x.ExpiraAt, x.RevocadoAt });
        builder.HasIndex(x => new { x.EmpresaId, x.ClienteId }).IsUnique().HasFilter("[RevocadoAt] IS NULL");
        builder.HasOne<EmpresaEmisoraEntity>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
    }
}
