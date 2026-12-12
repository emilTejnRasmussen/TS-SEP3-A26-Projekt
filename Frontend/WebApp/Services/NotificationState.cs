using Microsoft.AspNetCore.Components.Authorization;

namespace WebApp.Services;

public class NotificationState(INotificationService notifications, AuthenticationStateProvider authState)
{
    private int version;

    public int UnreadCount { get; private set; }

    public event Action? Changed;

    public async Task RefreshAsync()
    {
        var requestVersion = Interlocked.Increment(ref version);

        var state = await authState.GetAuthenticationStateAsync();
        if (state.User.Identity?.IsAuthenticated != true)
        {
            ApplyIfCurrent(requestVersion, 0);
            return;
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
        Interlocked.Increment(ref version);
        Apply(count);
    }

    public void MarkOneAsRead() => SetUnreadCount(UnreadCount - 1);

    private void ApplyIfCurrent(int requestVersion, int count)
    {
        if (requestVersion != Volatile.Read(ref version)) return;
        Apply(count);
    }

    private void Apply(int count)
    {
        var value = Math.Max(0, count);
        if (value == UnreadCount) return;

        UnreadCount = value;
        Changed?.Invoke();
    }
}
