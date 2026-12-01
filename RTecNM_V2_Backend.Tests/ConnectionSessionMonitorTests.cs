using TecNM.Residency.Notifications;

namespace TecNM.Residency.Tests;

public sealed class ConnectionSessionMonitorTests
{
    [Fact]
    public async Task RevokedSessionAbortsAfterSuccessfulChecks()
    {
        var checks = 0;
        var aborted = 0;
        await ConnectionSessionMonitor.RunAsync(_ => Task.FromResult(++checks < 2),
            () => aborted++, TimeSpan.FromMilliseconds(1), CancellationToken.None);
        Assert.Equal(2, checks);
        Assert.Equal(1, aborted);
    }

    [Fact]
    public async Task ValidationExceptionFailsClosed()
    {
        var aborted = 0;
        await ConnectionSessionMonitor.RunAsync(_ => throw new InvalidOperationException(),
            () => aborted++, TimeSpan.FromMilliseconds(1), CancellationToken.None);
        Assert.Equal(1, aborted);
    }

    [Fact]
    public async Task DisconnectedConnectionStopsWithoutAbort()
    {
        using var disconnected = new CancellationTokenSource();
        var aborted = 0;
        var monitor = ConnectionSessionMonitor.RunAsync(_ => Task.FromResult(true),
            () => aborted++, TimeSpan.FromHours(1), disconnected.Token);
        disconnected.Cancel();
        await monitor;
        Assert.Equal(0, aborted);
    }
}
