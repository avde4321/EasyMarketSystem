using TestDeIa.Shared.Requests.Pricing;
using TestDeIa.Shared.Responses.Pricing;

namespace TestDeIa.Application.Modules.Pricing.Ports.In;

public interface IPricingService
{
    Task<PriceCartResponse> ResolveAsync(PriceCartRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<PriceListResponse>> GetListsAsync(CancellationToken cancellationToken);
    Task SaveListAsync(SavePriceListRequest request, CancellationToken cancellationToken);
    Task DeleteListAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<PromotionResponse>> GetPromotionsAsync(CancellationToken cancellationToken);
    Task SavePromotionAsync(SavePromotionRequest request, CancellationToken cancellationToken);
    Task DeletePromotionAsync(Guid id, CancellationToken cancellationToken);
}
