using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class ApiKeyEntityConfiguration : IEntityTypeConfiguration<ApiKeyEntity>
{
    public void Configure(EntityTypeBuilder<ApiKeyEntity> b)
    {
        b.ToTable("ApiKeys"); b.HasKey(x => x.Id);
        b.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
        b.Property(x => x.HashLlave).HasMaxLength(64).IsRequired();
        b.Property(x => x.PrefijoVisible).HasMaxLength(24).IsRequired();
        b.Property(x => x.ScopesJson).HasMaxLength(500).IsRequired();
        b.HasIndex(x => x.HashLlave).IsUnique();
        b.HasIndex(x => new { x.EmpresaId, x.PrefijoVisible }).IsUnique();
        b.HasOne<EmpresaEmisoraEntity>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
    }
}
