namespace TestDeIa.Domain.Modules.Financiero.Enums;

public enum EstadoConciliacionSri : byte
{
    PendienteDeRegistrar = 0,
    RegistradoEnCompras = 1,
    SinRetencionEmitida = 2,
    Diferencia = 3,
    Anulado = 4,
    PendienteDeXml = 5,
    RetencionGeneradaPendiente = 6,
    Conciliado = 7
}
