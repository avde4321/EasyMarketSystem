namespace TestDeIa.Application.Modules.Cobranza.Models;

public sealed record CobranzaAviso(Guid EmpresaId, Guid FacturaId, string NombreCliente, string? Email, string? Telefono,
    string NumeroComprobante, decimal Saldo, string Etapa, string IdempotencyKey, string? PortalUrl,
    bool EnviarEmail, bool EnviarWhatsApp);

public sealed record CobranzaAvisoResultado(string Estado, string Canal, string Resultado);
