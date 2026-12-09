namespace TestDeIa.Shared.Responses.Auditoria;

public sealed record AuditoriaConfiguracionResponse(
    decimal DescuentoMaximoSinAprobacion,
    bool RequerirPinParaCambioPrecio,
    bool RequerirPinParaAjusteInventario,
    bool RequerirPinParaAnulacion,
    bool TienePinSupervisor);
