namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class SriRecibidoLoteEntity : ITenantEntity
{
    public Guid Id { get; set; }
    public Guid EmpresaId { get; set; }
    public string NombreArchivo { get; set; } = string.Empty;
    public DateTimeOffset FechaImportacion { get; set; }
    public Guid? UsuarioImportacionId { get; set; }
    public int CantidadArchivos { get; set; }
    public int ComprobantesProcesados { get; set; }
    public int Errores { get; set; }
    public ICollection<SriComprobanteRecibidoEntity> Comprobantes { get; set; } = [];
}
