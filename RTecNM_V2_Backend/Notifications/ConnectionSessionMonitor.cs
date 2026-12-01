namespace TecNM.Residency.Notifications;

public static class ConnectionSessionMonitor
{
    public static async Task RunAsync(Func<CancellationToken, Task<bool>> validate, Action abort,
        TimeSpan interval, CancellationToken disconnected)
    {
        try
        {
            while (true)
            {
                await Task.Delay(interval, disconnected);
                if (!await validate(disconnected))
                {
                    if (!disconnected.IsCancellationRequested) abort();
                    return;
                }
            }
        }
        catch (OperationCanceledException) when (disconnected.IsCancellationRequested) { }
        catch
        {
            if (!disconnected.IsCancellationRequested) abort();
        }
    }
}
