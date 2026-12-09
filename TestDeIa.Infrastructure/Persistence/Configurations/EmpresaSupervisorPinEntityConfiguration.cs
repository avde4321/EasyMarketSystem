using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class EmpresaSupervisorPinEntityConfiguration : IEntityTypeConfiguration<EmpresaSupervisorPinEntity>
{
    public void Configure(EntityTypeBuilder<EmpresaSupervisorPinEntity> builder)
    {
        builder.ToTable("EmpresaSupervisorPins");
        builder.HasKey(item => new { item.EmpresaId, item.UsuarioSupervisorId });
        builder.Property(item => item.PinHash).HasMaxLength(512).IsRequired();
        builder.HasIndex(item => new { item.EmpresaId, item.UsuarioSupervisorId }).IsUnique();
        builder.HasOne<EmpresaEmisoraEntity>().WithMany().HasForeignKey(item => item.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SecurityUserEntity>().WithMany().HasForeignKey(item => item.UsuarioSupervisorId).OnDelete(DeleteBehavior.Restrict);
    }
}
