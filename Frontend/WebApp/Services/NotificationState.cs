using Microsoft.AspNetCore.Components.Authorization;

namespace WebApp.Services;

public class NotificationState(
    INotificationService notifications,
    AuthenticationStateProvider authState,
    TimeProvider? timeProvider = null) : IDisposable
{
    private readonly object pollingLock = new();
    private CancellationTokenSource? pollingCancellation;
    private bool disposed;
    private int version;
    // Count updates must not invalidate an authentication check that stops polling.
    private int refreshVersion;

    public int UnreadCount { get; private set; }

    public event Action? Changed;

    public async Task RefreshAsync()
    {
        int requestVersion;
        int authenticationVersion;
        lock (pollingLock)
        {
            if (disposed) return;
            requestVersion = Interlocked.Increment(ref version);
            authenticationVersion = ++refreshVersion;
        }

        var state = await authState.GetAuthenticationStateAsync();
        lock (pollingLock)
        {
            if (disposed || authenticationVersion != refreshVersion) return;

            if (state.User.Identity?.IsAuthenticated != true)
            {
                StopPolling();
                ApplyIfCurrent(requestVersion, 0);
                return;
            }

            if (pollingCancellation is null)
            {
                pollingCancellation = new CancellationTokenSource();
                _ = PollAsync(pollingCancellation.Token);
            }
        }

        try
        {
            var response = await notifications.GetUnreadCountAsync();
            ApplyIfCurrent(requestVersion, response.UnreadCount);
        }
        catch (Exception e) when (e is ApiException or HttpRequestException or TaskCanceledException)
        {
        }
    }

    public void SetUnreadCount(int count)
    {
        lock (pollingLock)
        {
            if (disposed) return;
            Interlocked.Increment(ref version);
            Apply(count);
        }
    }

    public void MarkOneAsRead() => SetUnreadCount(UnreadCount - 1);

    private void ApplyIfCurrent(int requestVersion, int count)
    {
        lock (pollingLock)
        {
            if (disposed || requestVersion != Volatile.Read(ref version)) return;
            Apply(count);
        }
    }

    private async Task PollAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5), timeProvider ?? TimeProvider.System);
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                await RefreshAsync().WaitAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    // Called under pollingLock. Pending responses are invalidated by version.
    private void StopPolling()
    {
        pollingCancellation?.Cancel();
        pollingCancellation?.Dispose();
        pollingCancellation = null;
    }

    public void Dispose()
    {
        lock (pollingLock)
        {
            if (disposed) return;
            disposed = true;
            Interlocked.Increment(ref version);
            StopPolling();
        }
    }

    private void Apply(int count)
    {
        var value = Math.Max(0, count);
        if (value == UnreadCount) return;

        UnreadCount = value;
        Changed?.Invoke();
    }
}
