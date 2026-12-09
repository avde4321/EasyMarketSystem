using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class EmpresaAuditoriaConfiguracionEntityConfiguration : IEntityTypeConfiguration<EmpresaAuditoriaConfiguracionEntity>
{
    public void Configure(EntityTypeBuilder<EmpresaAuditoriaConfiguracionEntity> builder)
    {
        builder.ToTable("EmpresaAuditoriaConfiguraciones");
        builder.HasKey(item => item.EmpresaId);
        builder.Property(item => item.DescuentoMaximoSinAprobacion).HasPrecision(9, 4).HasDefaultValue(10m);
        builder.Property(item => item.RequerirPinParaCambioPrecio).HasDefaultValue(true);
        builder.Property(item => item.RequerirPinParaAjusteInventario).HasDefaultValue(true);
        builder.Property(item => item.RequerirPinParaAnulacion).HasDefaultValue(true);
        builder.HasOne<EmpresaEmisoraEntity>().WithMany().HasForeignKey(item => item.EmpresaId).OnDelete(DeleteBehavior.Restrict);
    }
}
