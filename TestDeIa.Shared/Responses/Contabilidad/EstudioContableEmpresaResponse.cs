namespace TestDeIa.Shared.Responses.Contabilidad;

public sealed record EstudioContableEmpresaResponse(
    Guid EmpresaId,
    string RazonSocial,
    string Ruc,
    string? EstadoSri,
    DateTimeOffset? VencimientoCertificado,
    int CierresPendientes,
    string? EstadoSaas,
    DateTime? VencimientoSaas);
