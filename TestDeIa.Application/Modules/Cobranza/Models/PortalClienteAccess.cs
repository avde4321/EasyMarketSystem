namespace TestDeIa.Application.Modules.Cobranza.Models;

public sealed record PortalClienteAccess(Guid TokenId, Guid EmpresaId, Guid ClienteId, DateTimeOffset ExpiraAt);
