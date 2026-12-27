using TestDeIa.Shared.Security;

namespace TestDeIa.Application.Common;

public static class ContextualPinPolicy
{
    public static void ValidateIssue(CreateContextualPinRequest request)
    {
        if (!ContextualPinPurpose.IsValid(request.Purpose) || request.DurationMinutes is < 1 or > 60 || request.RecipientId == Guid.Empty)
            throw new ArgumentException("Indica un propósito válido, destinatario y vigencia de 1 a 60 minutos.");
        if (request.Pin is null || request.Pin.Length is < 6 or > 12 || request.Pin.Any(c => c is < '0' or > '9'))
            throw new ArgumentException("El PIN debe contener de 6 a 12 dígitos numéricos.");
    }
}
