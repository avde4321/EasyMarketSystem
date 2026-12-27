namespace TestDeIa.Domain.Modules.Security;

public static class ContextualPinRules
{
    public static bool IsUsable(Guid company, Guid recipient, Guid supervisor, string purpose, DateTimeOffset now,
        Guid storedCompany, Guid storedRecipient, Guid storedSupervisor, string storedPurpose, int state, DateTimeOffset expiresAt) =>
        company != Guid.Empty && recipient != Guid.Empty && supervisor != Guid.Empty &&
        company == storedCompany && recipient == storedRecipient && supervisor == storedSupervisor &&
        string.Equals(purpose, storedPurpose, StringComparison.Ordinal) && state == 0 && now < expiresAt;
}
