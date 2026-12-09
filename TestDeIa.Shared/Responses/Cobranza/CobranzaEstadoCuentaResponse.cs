namespace TestDeIa.Shared.Responses.Cobranza;

public sealed record CobranzaEstadoCuentaResponse(string NombreCliente, string RazonSocialEmpresa, DateTimeOffset GeneradoAt, IReadOnlyList<CobranzaFacturaResponse> Facturas);
