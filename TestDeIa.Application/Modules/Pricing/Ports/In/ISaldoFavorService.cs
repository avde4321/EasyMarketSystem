using TestDeIa.Shared.Responses.Pricing;

namespace TestDeIa.Application.Modules.Pricing.Ports.In;

public interface ISaldoFavorService
{
    Task<SaldoFavorResponse> GetBalanceAsync(Guid clienteId, CancellationToken cancellationToken);
    Task CreditAuthorizedCreditNoteAsync(Guid empresaId, Guid notaCreditoId, CancellationToken cancellationToken);
}
