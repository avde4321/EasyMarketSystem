using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Shared.Security;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class SecurityRoleEntityConfiguration : IEntityTypeConfiguration<SecurityRoleEntity>
{
    public void Configure(EntityTypeBuilder<SecurityRoleEntity> builder)
    {
        builder.ToTable("SecurityRoles");

        builder.HasKey(role => role.Id);

        builder.Property(role => role.Name)
            .HasMaxLength(80)
            .IsRequired();

        builder.Property(role => role.NormalizedName)
            .HasMaxLength(80)
            .IsRequired();

        builder.HasIndex(role => new { role.EmpresaId, role.NormalizedName })
            .IsUnique();

        builder.HasIndex(role => role.NormalizedName)
            .HasDatabaseName("IX_SecurityRoles_NormalizedName_Global")
            .HasFilter("[EmpresaId] IS NULL")
            .IsUnique();

        builder.HasOne(role => role.Empresa)
            .WithMany()
            .HasForeignKey(role => role.EmpresaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasData(
            new SecurityRoleEntity
            {
                Id = SecuritySeedIds.SuperAdministradorRoleId,
                Name = SecurityRoleNames.SuperAdministrador,
                NormalizedName = SecurityRoleNames.SuperAdministrador.ToUpperInvariant(),
                IsActive = true
            },
            new SecurityRoleEntity
            {
                Id = SecuritySeedIds.AdministradorEmpresaRoleId,
                Name = SecurityRoleNames.AdministradorEmpresa,
                NormalizedName = SecurityRoleNames.AdministradorEmpresa.ToUpperInvariant(),
                IsActive = true
            },
            new SecurityRoleEntity
            {
                Id = SecuritySeedIds.AdministradorRoleId,
                Name = SecurityRoleNames.Administrador,
                NormalizedName = SecurityRoleNames.Administrador.ToUpperInvariant(),
                IsActive = true
            },
            new SecurityRoleEntity
            {
                Id = SecuritySeedIds.GerenteRoleId,
                Name = SecurityRoleNames.Gerente,
                NormalizedName = SecurityRoleNames.Gerente.ToUpperInvariant(),
                IsActive = true
            },
            new SecurityRoleEntity
            {
                Id = SecuritySeedIds.CajeroRoleId,
                Name = SecurityRoleNames.Cajero,
                NormalizedName = SecurityRoleNames.Cajero.ToUpperInvariant(),
                IsActive = true
            },
            new SecurityRoleEntity
            {
                Id = SecuritySeedIds.AsesorComercialRoleId,
                Name = SecurityRoleNames.AsesorComercial,
                NormalizedName = SecurityRoleNames.AsesorComercial.ToUpperInvariant(),
                IsActive = true
            },
            new SecurityRoleEntity
            {
                Id = SecuritySeedIds.BodegueroRoleId,
                Name = SecurityRoleNames.Bodeguero,
                NormalizedName = SecurityRoleNames.Bodeguero.ToUpperInvariant(),
                IsActive = true
            },
            new SecurityRoleEntity
            {
                Id = SecuritySeedIds.ContadorRoleId,
                Name = SecurityRoleNames.Contador,
                NormalizedName = SecurityRoleNames.Contador.ToUpperInvariant(),
                IsActive = true
            });
    }
}
