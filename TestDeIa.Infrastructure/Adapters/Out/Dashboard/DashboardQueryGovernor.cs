using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace TestDeIa.Infrastructure.Adapters.Out.Dashboard;

public sealed class DashboardQueryGovernorOptions
{
    public int MaxConcurrency { get; set; } = 8;
    public int MaxPerEmpresa { get; set; } = 2;
    public int MaxQueue { get; set; } = 64;
    public int SampleSeconds { get; set; } = 2;
    public int MaxWaitSeconds { get; set; } = 15;
    public int SlowQueryMs { get; set; } = 1000;
}

public readonly record struct DashboardResourceSample(double? CpuPercent, double? MemoryPercent);
public readonly record struct DashboardGovernorSnapshot(int Limit, int Active, int Queued);

public interface IDashboardResourceSampler
{
    DashboardResourceSample Sample();
}

// Reads host/VM pressure, including SQL Server and IIS, rather than just API CPU.
public sealed class DashboardResourceSampler : IDashboardResourceSampler
{
    private ulong previousTotal, previousIdle;

    public DashboardResourceSample Sample()
    {
        try
        {
            ulong total, idle;
            double memory;
            if (OperatingSystem.IsWindows())
            {
                if (!GetSystemTimes(out var idleTime, out var kernel, out var user)) return default;
                idle = idleTime.Value;
                total = kernel.Value + user.Value;
                var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
                if (!GlobalMemoryStatusEx(ref status)) return default;
                memory = status.Load;
            }
            else if (OperatingSystem.IsLinux())
            {
                var cpu = File.ReadLines("/proc/stat").First().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var ticks = cpu.Skip(1).Take(8).Select(ulong.Parse).ToArray();
                if (ticks.Length < 4) return default;
                total = ticks.Aggregate(0UL, (a, b) => a + b);
                idle = ticks[3] + (ticks.Length > 4 ? ticks[4] : 0);
                var mem = File.ReadLines("/proc/meminfo").Where(x => x.StartsWith("MemTotal:") || x.StartsWith("MemAvailable:"))
                    .Select(x => ulong.Parse(x.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1])).ToArray();
                if (mem.Length != 2 || mem[0] == 0) return default;
                memory = 100d * (1d - (double)mem[1] / mem[0]);
            }
            else return default;

            double? cpuPercent = previousTotal > 0 && total > previousTotal && idle >= previousIdle
                ? Math.Clamp(100d * (1d - (double)(idle - previousIdle) / (total - previousTotal)), 0, 100) : null;
            previousTotal = total;
            previousIdle = idle;
            return new(cpuPercent, memory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or OverflowException)
        {
            return default;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint Low, High;
        public readonly ulong Value => ((ulong)High << 32) | Low;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length, Load;
        public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExtended;
    }
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out FileTime idle, out FileTime kernel, out FileTime user);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
}

// Process-wide bounded FIFO. Never changes the SQL connection pool or business transactions.
public sealed class DashboardQueryGovernor
{
    private static readonly Meter Meter = new("EasyMarket.DashboardQueries", "1.0");
    private static readonly Histogram<double> WaitMs = Meter.CreateHistogram<double>("dashboard.query.wait", "ms");
    private static readonly Histogram<double> DurationMs = Meter.CreateHistogram<double>("dashboard.query.duration", "ms");
    private static readonly Counter<long> Rejected = Meter.CreateCounter<long>("dashboard.query.rejected");
    private readonly object gate = new();
    private sealed record Waiter(Guid EmpresaId, TaskCompletionSource Ready);
    private readonly LinkedList<Waiter> queue = new();
    private readonly Dictionary<Guid, int> activeByEmpresa = new();
    private readonly IDashboardResourceSampler sampler;
    private readonly ILogger<DashboardQueryGovernor> logger;
    private readonly TimeProvider clock;
    private readonly int ceiling, maxQueue, maxPerEmpresa;
    private readonly int slowQueryMs;
    private readonly TimeSpan maxWait;
    private readonly TimeSpan sampleInterval;
    private int limit, active, healthySamples;
    private long lastSample;

    public DashboardQueryGovernor(IDashboardResourceSampler sampler, IOptions<DashboardQueryGovernorOptions> options,
        ILogger<DashboardQueryGovernor> logger, TimeProvider? clock = null)
    {
        this.sampler = sampler;
        this.logger = logger;
        this.clock = clock ?? TimeProvider.System;
        ceiling = Math.Clamp(Math.Min(options.Value.MaxConcurrency, Environment.ProcessorCount * 2), 1, 16);
        maxQueue = Math.Clamp(options.Value.MaxQueue, 1, 1024);
        maxPerEmpresa = Math.Clamp(options.Value.MaxPerEmpresa, 1, ceiling);
        sampleInterval = TimeSpan.FromSeconds(Math.Clamp(options.Value.SampleSeconds, 2, 60));
        maxWait = TimeSpan.FromSeconds(Math.Clamp(options.Value.MaxWaitSeconds, 1, 120));
        slowQueryMs = Math.Clamp(options.Value.SlowQueryMs, 100, 60000);
        limit = Math.Min(2, Math.Min(ceiling, Environment.ProcessorCount));
    }

    public DashboardGovernorSnapshot Snapshot()
    {
        lock (gate) return new(limit, active, queue.Count);
    }

    public async Task<T> RunAsync<T>(Guid empresaId, string operation, Func<Task<T>> query, CancellationToken ct)
    {
        if (empresaId == Guid.Empty) throw new ArgumentException("Se requiere una empresa activa.", nameof(empresaId));
        ct.ThrowIfCancellationRequested();
        var wait = Stopwatch.StartNew();
        Waiter? waiter = null;
        LinkedListNode<Waiter>? node = null;
        lock (gate)
        {
            SampleIfDue();
            if (CanStart(empresaId) && queue.Count == 0) Start(empresaId);
            else
            {
                if (queue.Count >= maxQueue)
                {
                    Rejected.Add(1);
                    throw new DashboardQueueFullException();
                }
                waiter = new(empresaId, new(TaskCreationOptions.RunContinuationsAsynchronously));
                node = queue.AddLast(waiter);
                Dispatch();
            }
        }
        if (waiter is not null)
        {
            try { await waiter.Ready.Task.WaitAsync(maxWait, ct); }
            catch (Exception ex) when (ex is OperationCanceledException or TimeoutException)
            {
                lock (gate)
                {
                    if (node!.List is not null) queue.Remove(node);
                    else Finish(empresaId); // A slot was granted concurrently with cancellation.
                    Dispatch();
                }
                if (ex is TimeoutException) { Rejected.Add(1); throw new DashboardQueueFullException(); }
                throw;
            }
        }
        WaitMs.Record(wait.Elapsed.TotalMilliseconds, new KeyValuePair<string, object?>("operation", operation));
        var duration = Stopwatch.StartNew();
        try { ct.ThrowIfCancellationRequested(); return await query(); }
        finally
        {
            DurationMs.Record(duration.Elapsed.TotalMilliseconds, new KeyValuePair<string, object?>("operation", operation));
            if (duration.ElapsedMilliseconds >= slowQueryMs || wait.ElapsedMilliseconds - duration.ElapsedMilliseconds >= slowQueryMs)
                logger.LogInformation("Dashboard {Operation}: espera {WaitMs} ms, ejecución {DurationMs} ms.",
                    operation, Math.Max(0, wait.ElapsedMilliseconds - duration.ElapsedMilliseconds), duration.ElapsedMilliseconds);
            lock (gate) { Finish(empresaId); SampleIfDue(); Dispatch(); }
        }
    }

    private void SampleIfDue()
    {
        var now = clock.GetTimestamp();
        if (lastSample != 0 && clock.GetElapsedTime(lastSample, now) < sampleInterval) return;
        lastSample = now;
        var sample = sampler.Sample();
        var previousLimit = limit;
        if (sample.CpuPercent is >= 80 || sample.MemoryPercent is >= 85)
        {
            limit = Math.Max(1, limit - 1);
            healthySamples = 0;
        }
        else if (sample.CpuPercent is < 60 && sample.MemoryPercent is < 75 && queue.Count > 0)
        {
            if (++healthySamples >= 3) { limit = Math.Min(ceiling, limit + 1); healthySamples = 0; }
        }
        else healthySamples = 0;
        if (previousLimit != limit)
            logger.LogInformation("Dashboard concurrencia {PreviousLimit}->{Limit}; CPU {CpuPercent}%, memoria {MemoryPercent}%, cola {Queue}.",
                previousLimit, limit, sample.CpuPercent, sample.MemoryPercent, queue.Count);
        logger.LogDebug("Dashboard recursos: CPU {CpuPercent}%, memoria {MemoryPercent}%, límite {Limit}, activos {Active}, cola {Queue}.",
            sample.CpuPercent, sample.MemoryPercent, limit, active, queue.Count);
    }

    private void Dispatch()
    {
        var node = queue.First;
        while (active < limit && node is not null)
        {
            var next = node.Next;
            if (CanStart(node.Value.EmpresaId))
            {
                queue.Remove(node);
                Start(node.Value.EmpresaId);
                node.Value.Ready.TrySetResult();
            }
            node = next;
        }
    }

    private bool CanStart(Guid empresaId) => active < limit && activeByEmpresa.GetValueOrDefault(empresaId) < maxPerEmpresa;
    private void Start(Guid empresaId)
    {
        active++;
        activeByEmpresa[empresaId] = activeByEmpresa.GetValueOrDefault(empresaId) + 1;
    }
    private void Finish(Guid empresaId)
    {
        active--;
        var remaining = activeByEmpresa[empresaId] - 1;
        if (remaining == 0) activeByEmpresa.Remove(empresaId);
        else activeByEmpresa[empresaId] = remaining;
    }
}

public sealed class DashboardQueueFullException : Exception
{
    public DashboardQueueFullException() : base("El dashboard está ocupado. Intenta nuevamente en unos segundos.") { }
}
