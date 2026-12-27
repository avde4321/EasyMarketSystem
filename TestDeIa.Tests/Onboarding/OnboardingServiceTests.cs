using TestDeIa.Application.Modules.Onboarding;
using TestDeIa.Domain.Modules.Onboarding;
using TestDeIa.Infrastructure.Persistence.Tenancy;
using Xunit;

namespace TestDeIa.Tests.Onboarding;

public sealed class OnboardingServiceTests
{
    [Theory]
    [InlineData(false, false, false, false, false, false, 0, false)]
    [InlineData(true, true, false, false, false, false, 2, false)]
    [InlineData(true, true, true, true, false, false, 4, true)]
    [InlineData(true, true, true, true, true, true, 6, true)]
    public async Task EvaluatesRealFactsAndEssentialSteps(bool fiscal, bool numbers, bool cert, bool inventory,
        bool channel, bool document, int count, bool complete)
    {
        var id = Guid.NewGuid();
        var repo = new Repository();
        repo.Facts[id] = new(fiscal, numbers, cert, false, inventory, channel, document);
        var state = await Service(repo, id).GetAsync(default);
        Assert.NotNull(state);
        Assert.Equal(6, state.Pasos.Count);
        Assert.Equal(count, state.PasosListos);
        Assert.Equal(complete, state.Completado);
        Assert.Equal(complete, state.FechaCompletado.HasValue);
        Assert.Equal(2, state.Pasos.Count(x => x.EsOpcional));
    }

    [Fact]
    public async Task VisibilityAndViewedAreTenantScopedAndDoNotChangeFacts()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid();
        var repo = new Repository();
        var facts = new OnboardingFacts(true, false, false, false, false, false, false);
        repo.Facts[a] = facts; repo.Facts[b] = new(false, false, false, false, false, false, false);
        var first = Service(repo, a); var second = Service(repo, b);
        Assert.True(await first.SetVisibilityAsync(true, default));
        Assert.True(await first.MarkViewedAsync("firma", default));
        Assert.False(await first.MarkViewedAsync("desconocido", default));
        Assert.True((await first.GetAsync(default))!.OmitidoTemporalmente);
        Assert.False((await second.GetAsync(default))!.OmitidoTemporalmente);
        Assert.Null((await second.GetAsync(default))!.UltimoPasoVisto);
        Assert.True(await first.SetVisibilityAsync(false, default));
        var state = (await first.GetAsync(default))!;
        Assert.False(state.OmitidoTemporalmente);
        Assert.Equal("firma", state.UltimoPasoVisto);
        Assert.Equal(1, state.PasosListos);
        Assert.Equal(facts, repo.Facts[a]);
    }

    [Fact]
    public async Task RejectsEmptyTenantAndPlatformOwner()
    {
        var repo = new Repository();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Service(repo, Guid.Empty).GetAsync(default));
        var owner = new OnboardingService(repo, new TenantContextAccessor { EmpresaId = Guid.NewGuid(), IsPlatformOwner = true });
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => owner.SetVisibilityAsync(true, default));
    }

    private static OnboardingService Service(Repository repo, Guid id) =>
        new(repo, new TenantContextAccessor { EmpresaId = id, UserId = Guid.NewGuid() });

    private sealed class Repository : IOnboardingRepository
    {
        public Dictionary<Guid, OnboardingFacts> Facts { get; } = [];
        private readonly Dictionary<Guid, OnboardingPreference> preferences = [];
        public Task<OnboardingFacts?> ReadFactsAsync(Guid id, CancellationToken ct) => Task.FromResult(Facts.GetValueOrDefault(id));
        public Task<OnboardingPreference?> ReadPreferenceAsync(Guid id, CancellationToken ct) => Task.FromResult(preferences.GetValueOrDefault(id));
        public Task SavePreferenceAsync(Guid id, OnboardingPreference value, Guid? actor, CancellationToken ct)
        { preferences[id] = value; return Task.CompletedTask; }
    }
}
