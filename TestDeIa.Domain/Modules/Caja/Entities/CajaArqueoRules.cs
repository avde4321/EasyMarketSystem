namespace TestDeIa.Domain.Modules.Caja.Entities;

public static class CajaArqueoRules
{
    public static decimal CalcularDiferencia(decimal declarado, decimal esperado) => Math.Round(declarado - esperado, 2, MidpointRounding.AwayFromZero);
}
