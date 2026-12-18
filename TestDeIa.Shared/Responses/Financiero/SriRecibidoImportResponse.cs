namespace TestDeIa.Shared.Responses.Financiero;

public sealed class SriRecibidoImportResponse
{
    public Guid LoteId { get; set; }
    public int ArchivosRecibidos { get; set; }
    public int ComprobantesInsertados { get; set; }
    public int ComprobantesActualizados { get; set; }
    public int Duplicados { get; set; }
    public int Errores { get; set; }
    public IReadOnlyCollection<string> Mensajes { get; set; } = Array.Empty<string>();
}
