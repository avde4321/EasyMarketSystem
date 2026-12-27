namespace TestDeIa.Shared.Security;

public static class ContextualPinPurpose
{
    public const string CambioPrecio = "CambioPrecio";
    public const string AjusteInventario = "AjusteInventario";
    public const string AprobacionConteo = "AprobacionConteo";
    public const string Anulacion = "AnulacionProforma";
    public const string DescuentoAlto = "DescuentoAlto";
    public static bool IsValid(string? value) => value is CambioPrecio or AjusteInventario or AprobacionConteo or Anulacion or DescuentoAlto;
}

public sealed record ContextualPinResponse(Guid Id, string Purpose, Guid SupervisorId, string SupervisorName,
    Guid RecipientId, DateTimeOffset ExpiresAt, string Status);
public sealed record ContextualPinRecipient(Guid Id, string Name);
public sealed record CreateContextualPinRequest(string Purpose, Guid RecipientId, int DurationMinutes, string Pin);
