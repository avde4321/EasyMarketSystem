using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class SriRecibidoLoteEntityConfiguration : IEntityTypeConfiguration<SriRecibidoLoteEntity>
{
    public void Configure(EntityTypeBuilder<SriRecibidoLoteEntity> builder)
    {
        builder.ToTable("SriRecibidoLotes");
        builder.HasKey(current => current.Id);
        builder.Property(current => current.NombreArchivo).HasMaxLength(260).IsRequired();
        builder.HasIndex(current => new { current.EmpresaId, current.FechaImportacion });
        builder.HasMany(current => current.Comprobantes)
            .WithOne(current => current.Lote)
            .HasForeignKey(current => current.LoteId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
