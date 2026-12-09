using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class ListaPrecioEntityConfiguration : IEntityTypeConfiguration<ListaPrecioEntity>
{
    public void Configure(EntityTypeBuilder<ListaPrecioEntity> b)
    {
        b.ToTable("ListasPrecio"); b.HasKey(x => x.Id);
        b.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
        b.Property(x => x.SegmentoCliente).HasMaxLength(60);
        b.HasIndex(x => new { x.EmpresaId, x.IsActive, x.SegmentoCliente, x.VigenteDesde, x.VigenteHasta, x.Prioridad });
        b.HasOne<EmpresaEmisoraEntity>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
    }
}
