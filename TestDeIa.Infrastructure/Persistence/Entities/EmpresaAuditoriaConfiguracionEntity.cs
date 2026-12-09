namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class EmpresaAuditoriaConfiguracionEntity : ITenantEntity
{
    public Guid EmpresaId { get; set; }
    public decimal DescuentoMaximoSinAprobacion { get; set; } = 10m;
    public bool RequerirPinParaCambioPrecio { get; set; } = true;
    public bool RequerirPinParaAjusteInventario { get; set; } = true;
    public bool RequerirPinParaAnulacion { get; set; } = true;
    public DateTimeOffset UpdatedAt { get; set; }
}
