using TestDeIa.Domain.Modules.Personas.Entities;
using TestDeIa.Shared.Responses.Common;

namespace TestDeIa.Application.Modules.Personas.Ports.Out;

public interface IPersonaRepository
{
    Task<PagedResultResponse<Persona>> GetPagedAsync(string? term, int skip, int take, CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<Persona>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);

    Task<Persona?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Persona?> FindByIdentificacionAsync(string identificacion, CancellationToken cancellationToken = default);

    Task<bool> ExistsByIdentificacionAsync(string identificacion, Guid? excludedId = null, CancellationToken cancellationToken = default);

    Task<Persona> CreateAsync(Persona persona, CancellationToken cancellationToken = default);

    Task<Persona?> UpdateAsync(Persona persona, CancellationToken cancellationToken = default);
    Task<Persona?> GetForSecurityUserAsync(Guid userId, Guid personaId, CancellationToken cancellationToken = default);
    Task<Persona?> UpdateForSecurityUserAsync(Guid userId, Persona persona, CancellationToken cancellationToken = default);
}
