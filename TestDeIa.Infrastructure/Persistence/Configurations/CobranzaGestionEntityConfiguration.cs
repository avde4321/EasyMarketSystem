using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class CobranzaGestionEntityConfiguration : IEntityTypeConfiguration<CobranzaGestionEntity>
{
    public void Configure(EntityTypeBuilder<CobranzaGestionEntity> builder)
    {
        builder.ToTable("CobranzaGestiones");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TipoGestion).HasMaxLength(30).IsRequired();
        builder.Property(x => x.Etapa).HasMaxLength(30);
        builder.Property(x => x.Canal).HasMaxLength(20);
        builder.Property(x => x.ClaveIdempotencia).HasMaxLength(180);
        builder.Property(x => x.Estado).HasMaxLength(30).IsRequired();
        builder.Property(x => x.Resultado).HasMaxLength(1200);
        builder.Property(x => x.Observacion).HasMaxLength(1000);
        builder.Property(x => x.PromesaMonto).HasPrecision(18, 2);
        builder.HasIndex(x => new { x.EmpresaId, x.ClaveIdempotencia }).IsUnique().HasFilter("[ClaveIdempotencia] IS NOT NULL");
        builder.HasIndex(x => new { x.EmpresaId, x.ClienteId, x.FechaGestion });
        builder.HasIndex(x => new { x.EmpresaId, x.FacturaId, x.FechaGestion });
        builder.HasOne<EmpresaEmisoraEntity>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FacturaEntity>().WithMany().HasForeignKey(x => x.FacturaId).OnDelete(DeleteBehavior.Restrict);
    }
}
