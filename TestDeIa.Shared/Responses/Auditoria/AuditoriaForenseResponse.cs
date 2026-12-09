namespace TestDeIa.Shared.Responses.Auditoria;

public sealed record AuditoriaForenseResponse(
    Guid Id,
    Guid EmpresaId,
    Guid UsuarioEjecutorId,
    string Ejecutor,
    Guid UsuarioAutorizadorId,
    string Autorizador,
    string Accion,
    string Entidad,
    Guid? EntidadId,
    string? ValoresAntesJson,
    string? ValoresDespuesJson,
    string? DireccionIp,
    DateTimeOffset FechaUtc);
