using TestDeIa.Application.Modules.Security.Ports.Out;
using TestDeIa.Application.Common;

namespace TestDeIa.Infrastructure.Security;

public sealed class CurrentUserAccessor : ICurrentUserAccessor
{
    private readonly ITenantContextAccessor tenantContextAccessor;

    public CurrentUserAccessor(ITenantContextAccessor tenantContextAccessor)
    {
        this.tenantContextAccessor = tenantContextAccessor;
    }

    public Guid? GetUserId()
    {
        return tenantContextAccessor.UserId;
    }

    public Guid GetRequiredUserId()
    {
        return tenantContextAccessor.UserId is { } id && id != Guid.Empty ? id
            : throw new InvalidOperationException("No existe un usuario autenticado en el contexto actual.");
    }

    public Guid GetRequiredEmpresaId()
    {
        return tenantContextAccessor.EmpresaId is { } id && id != Guid.Empty ? id
            : throw new InvalidOperationException("No existe una empresa activa en el contexto actual.");
    }
}
