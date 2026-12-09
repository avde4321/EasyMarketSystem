using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Persistence.Configurations;

public sealed class WebhookSubscriptionEntityConfiguration : IEntityTypeConfiguration<WebhookSubscriptionEntity>
{
    public void Configure(EntityTypeBuilder<WebhookSubscriptionEntity> b)
    {
        b.ToTable("WebhookSubscriptions"); b.HasKey(x => x.Id);
        b.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
        b.Property(x => x.UrlDestino).HasMaxLength(2048).IsRequired();
        b.Property(x => x.SecretoProtegido).HasMaxLength(4000).IsRequired();
        b.Property(x => x.EventosJson).HasMaxLength(500).IsRequired();
        b.HasIndex(x => new { x.EmpresaId, x.IsActive });
        b.HasOne<EmpresaEmisoraEntity>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
    }
}
