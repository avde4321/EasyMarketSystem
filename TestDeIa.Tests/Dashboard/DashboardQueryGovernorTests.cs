using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TestDeIa.Infrastructure.Adapters.Out.Dashboard;
using Xunit;

namespace TestDeIa.Tests.Dashboard;

public sealed class DashboardQueryGovernorTests
{
    private sealed class Sampler : IDashboardResourceSampler
    {
        public DashboardResourceSample Value { get; set; } = new(20, 30);
        public DashboardResourceSample Sample() => Value;
    }

    private sealed class Clock : TimeProvider
    {
        private long timestamp = 1;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => timestamp;
        public void Advance() => timestamp += 3000;
    }

    private static DashboardQueryGovernor Create(Sampler sampler, Clock clock, int queue = 8) =>
        new(sampler, Options.Create(new DashboardQueryGovernorOptions { MaxConcurrency = 8, MaxPerEmpresa = 1, MaxQueue = queue }),
            NullLogger<DashboardQueryGovernor>.Instance, clock);

    [Fact]
    public async Task QueuesPerCompany_RejectsOverflow_AndReleasesCancelledWaiters()
    {
        var governor = Create(new(), new(), 1);
        var company = Guid.NewGuid();
        var release = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = governor.RunAsync(company, "first", () => release.Task, default);
        using var cancellation = new CancellationTokenSource();
        var waiting = governor.RunAsync(company, "waiting", () => Task.FromResult(2), cancellation.Token);
        Assert.Equal(1, governor.Snapshot().Queued);
        await Assert.ThrowsAsync<DashboardQueueFullException>(() =>
            governor.RunAsync(company, "overflow", () => Task.FromResult(3), default));
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        release.SetResult(1);
        Assert.Equal(1, await first);
        Assert.Equal(0, governor.Snapshot().Active);
        Assert.Equal(0, governor.Snapshot().Queued);
    }

    [Fact]
    public async Task PressureReducesLimit_AndHealthyQueuedSamplesRecoverIt()
    {
        var sampler = new Sampler();
        var clock = new Clock();
        var governor = Create(sampler, clock);
        var company = Guid.NewGuid();
        var release = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = governor.RunAsync(company, "first", () => release.Task, default);
        var initial = governor.Snapshot().Limit;
        sampler.Value = new(95, 90);
        clock.Advance();
        var waiting = governor.RunAsync(company, "waiting", () => Task.FromResult(2), default);
        Assert.Equal(Math.Max(1, initial - 1), governor.Snapshot().Limit);
        sampler.Value = new(20, 30);
        var more = new List<Task<int>>();
        for (var i = 0; i < 3; i++)
        {
            clock.Advance();
            more.Add(governor.RunAsync(company, "more", () => Task.FromResult(3), default));
        }
        Assert.Equal(Math.Max(1, initial - 1) + 1, governor.Snapshot().Limit);
        release.SetResult(1);
        await Task.WhenAll(more.Append(waiting).Append(first));
        Assert.Equal(0, governor.Snapshot().Active);
    }

    [Fact]
    public async Task EmptyCompanyAndFailedQueriesDoNotLeakSlots()
    {
        var governor = Create(new(), new());
        await Assert.ThrowsAsync<ArgumentException>(() => governor.RunAsync(Guid.Empty, "invalid", () => Task.FromResult(1), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => governor.RunAsync<int>(Guid.NewGuid(), "failure",
            () => Task.FromException<int>(new InvalidOperationException()), default));
        Assert.Equal(0, governor.Snapshot().Active);
    }
}
