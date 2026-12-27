using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class ContextualPinEntityConfiguration : IEntityTypeConfiguration<ContextualPinEntity>
{
    public void Configure(EntityTypeBuilder<ContextualPinEntity> builder)
    {
        builder.ToTable("ContextualPins");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Purpose).HasMaxLength(64).IsRequired();
        builder.Property(x => x.PinHash).HasMaxLength(512).IsRequired();
        builder.Property(x => x.State).IsConcurrencyToken();
        builder.HasIndex(x => new { x.EmpresaId, x.RecipientId, x.Purpose, x.State });
        builder.HasOne<EmpresaEmisoraEntity>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SecurityUserEntity>().WithMany().HasForeignKey(x => x.SupervisorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SecurityUserEntity>().WithMany().HasForeignKey(x => x.RecipientId).OnDelete(DeleteBehavior.Restrict);
    }
}
