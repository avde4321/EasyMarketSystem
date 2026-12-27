using TestDeIa.Application.Common;
using TestDeIa.Domain.Modules.Security;
using TestDeIa.Shared.Security;
using TestDeIa.Shared.Validation;
using Xunit;

namespace TestDeIa.Tests.Security;

public sealed class TemporalAndContextualPinTests
{
    [Fact]
    public void Days_AreInclusiveAndRejectMissingInvertedOrExcessiveRanges()
    {
        var start = new DateTime(2026, 1, 1);
        Assert.Null(TemporalRangePolicy.ValidateDays(start, start.AddDays(29), 30));
        Assert.NotNull(TemporalRangePolicy.ValidateDays(start, start.AddDays(30), 30));
        Assert.NotNull(TemporalRangePolicy.ValidateDays(start, start.AddDays(-1), 30));
        Assert.NotNull(TemporalRangePolicy.ValidateDays(start, null, 30));
        Assert.Null(TemporalRangePolicy.ValidateDays(null, null, 30));
    }

    [Fact]
    public void Hours_UseElapsedTimeAndRejectInversionAndOverflow()
    {
        var start = DateTimeOffset.Parse("2026-01-01T10:00:00Z");
        Assert.Null(TemporalRangePolicy.ValidateHours(start, start.AddHours(24), 24));
        Assert.NotNull(TemporalRangePolicy.ValidateHours(start, start.AddHours(25), 24));
        Assert.NotNull(TemporalRangePolicy.ValidateHours(start, start.AddMinutes(-1), 24));
    }

    [Fact]
    public void Pin_RequiresMatchingTenantRecipientSupervisorPurposeAndLiveUnusedState()
    {
        var company = Guid.NewGuid(); var recipient = Guid.NewGuid(); var supervisor = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow; var expiry = now.AddMinutes(5); const string purpose = ContextualPinPurpose.Anulacion;
        bool Check(Guid c, Guid r, string p, int state, DateTimeOffset until) => ContextualPinRules.IsUsable(c, r, supervisor, p, now,
            company, recipient, supervisor, purpose, state, until);
        Assert.True(Check(company, recipient, purpose, 0, expiry));
        Assert.False(Check(Guid.NewGuid(), recipient, purpose, 0, expiry));
        Assert.False(Check(company, Guid.NewGuid(), purpose, 0, expiry));
        Assert.False(Check(company, recipient, ContextualPinPurpose.CambioPrecio, 0, expiry));
        Assert.False(Check(company, recipient, purpose, 0, now));
        Assert.False(Check(company, recipient, purpose, 1, expiry));
        Assert.False(Check(company, recipient, purpose, 2, expiry));
        Assert.Throws<ArgumentException>(() => ContextualPinPolicy.ValidateIssue(new(purpose, recipient, 61, "12345678")));
        Assert.Throws<ArgumentException>(() => ContextualPinPolicy.ValidateIssue(new("Otro", recipient, 5, "12345678")));
    }
}
