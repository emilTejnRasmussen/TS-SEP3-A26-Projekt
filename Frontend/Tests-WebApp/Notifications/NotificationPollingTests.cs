using System.Security.Claims;
using DTO.Notification;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using WebApp.Components.Layout;
using WebApp.Services;
using Tests_WebApp.Fakes;

namespace Tests_WebApp.Notifications;

public class NotificationPollingTests
{
    private ManualClock clock = null!;
    private StubAuthState auth = null!;
    private StubNotificationService service = null!;
    private NotificationState state = null!;

    [SetUp]
    public void SetUp()
    {
        clock = new ManualClock();
        auth = new StubAuthState();
        service = new StubNotificationService();
        state = new NotificationState(service, auth, clock);
    }

    [TearDown]
    public void TearDown() => state.Dispose();

    [Test]
    public async Task Polling_RefreshesEveryFiveSeconds()
    {
        await state.RefreshAsync();
        service.UnreadCount = 3;

        clock.Advance(TimeSpan.FromSeconds(4));
        Assert.That(service.CountCalls, Is.EqualTo(1));

        clock.Advance(TimeSpan.FromSeconds(1));
        await WaitForAsync(() => state.UnreadCount == 3);

        service.UnreadCount = 4;
        clock.Advance(TimeSpan.FromSeconds(5));
        await WaitForAsync(() => state.UnreadCount == 4);
        Assert.That(service.CountCalls, Is.EqualTo(3));
    }

    [Test]
    public async Task RepeatedRefreshes_StartOnlyOnePollingLoop()
    {
        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => state.RefreshAsync()));

        Assert.That(clock.TimersCreated, Is.EqualTo(1));
        clock.Advance(TimeSpan.FromSeconds(5));
        await WaitForAsync(() => service.CountCalls == 6);
        Assert.That(clock.ActiveTimers, Is.EqualTo(1));
    }

    [Test]
    public async Task AnonymousUser_DoesNotStartPollingOrCallApi()
    {
        auth.Authenticated = false;
        state.SetUnreadCount(2);

        await state.RefreshAsync();
        clock.Advance(TimeSpan.FromSeconds(30));

        Assert.Multiple(() =>
        {
            Assert.That(service.CountCalls, Is.Zero);
            Assert.That(clock.TimersCreated, Is.Zero);
            Assert.That(state.UnreadCount, Is.Zero);
        });
    }

    [Test]
    public async Task Polling_WhenAuthenticationExpires_StopsWithoutCallingApi()
    {
        service.UnreadCount = 3;
        await state.RefreshAsync();
        auth.Authenticated = false;

        clock.Advance(TimeSpan.FromSeconds(5));
        await WaitForAsync(() => clock.ActiveTimers == 0);
        clock.Advance(TimeSpan.FromSeconds(30));

        Assert.Multiple(() =>
        {
            Assert.That(service.CountCalls, Is.EqualTo(1));
            Assert.That(state.UnreadCount, Is.Zero);
        });
    }

    [Test]
    public async Task SlowPollingRequest_DoesNotBlockCallerOrOverlapNextPoll()
    {
        await state.RefreshAsync();
        var response = new TaskCompletionSource<UnreadCountResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        service.PendingResponse = response.Task;

        clock.Advance(TimeSpan.FromSeconds(5));
        await WaitForAsync(() => service.CountCalls == 2);
        clock.Advance(TimeSpan.FromSeconds(20));

        Assert.That(service.CountCalls, Is.EqualTo(2));
        service.PendingResponse = null;
        response.SetResult(new UnreadCountResponse(2));
        await WaitForAsync(() => service.CountCalls == 3);
    }

    [TestCase("api")]
    [TestCase("http")]
    [TestCase("cancelled")]
    public async Task Polling_AfterExpectedError_KeepsCountAndContinues(string error)
    {
        service.UnreadCount = 2;
        await state.RefreshAsync();
        service.Error = error switch
        {
            "api" => new ApiException("unavailable"),
            "http" => new HttpRequestException("down"),
            _ => new TaskCanceledException()
        };

        clock.Advance(TimeSpan.FromSeconds(5));
        await WaitForAsync(() => service.CountCalls == 2);
        Assert.That(state.UnreadCount, Is.EqualTo(2));

        service.Error = null;
        service.UnreadCount = 4;
        clock.Advance(TimeSpan.FromSeconds(5));
        await WaitForAsync(() => state.UnreadCount == 4);
    }

    [Test]
    public async Task AuthenticationChanges_ThroughNavBar_StopAndRestartPolling()
    {
        using var ctx = new BunitContext();
        ctx.AddAuthorization().SetAuthorized("test");
        ctx.Services.AddSingleton<AuthenticationStateProvider>(auth);
        ctx.Services.AddSingleton<IAuthService>(new SpyAuthService());
        ctx.Services.AddSingleton(state);
        var nav = ctx.Render<NavBar>();
        Assert.That(clock.ActiveTimers, Is.EqualTo(1));

        var response = new TaskCompletionSource<UnreadCountResponse>();
        service.PendingResponse = response.Task;
        clock.Advance(TimeSpan.FromSeconds(5));
        await WaitForAsync(() => service.CountCalls == 2);
        var calls = service.CountCalls;
        await nav.InvokeAsync(() => auth.SetAuthenticated(false));
        await WaitForAsync(() => clock.ActiveTimers == 0);
        response.SetResult(new UnreadCountResponse(9));
        clock.Advance(TimeSpan.FromSeconds(30));

        Assert.Multiple(() =>
        {
            Assert.That(service.CountCalls, Is.EqualTo(calls));
            Assert.That(state.UnreadCount, Is.Zero);
        });

        service.PendingResponse = null;
        await nav.InvokeAsync(() => auth.SetAuthenticated(true));
        await WaitForAsync(() => service.CountCalls == calls + 1);
        Assert.That(clock.ActiveTimers, Is.EqualTo(1));
        clock.Advance(TimeSpan.FromSeconds(5));
        await WaitForAsync(() => service.CountCalls == calls + 2);
        Assert.That(clock.TimersCreated, Is.EqualTo(2));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task LogoutOrDisposal_CancelsPollingAndIgnoresPendingResponse(bool dispose)
    {
        service.UnreadCount = 2;
        await state.RefreshAsync();
        var response = new TaskCompletionSource<UnreadCountResponse>();
        service.PendingResponse = response.Task;
        var changed = 0;
        state.Changed += () => changed++;

        clock.Advance(TimeSpan.FromSeconds(5));
        await WaitForAsync(() => service.CountCalls == 2);
        if (dispose)
            state.Dispose();
        else
        {
            auth.Authenticated = false;
            await state.RefreshAsync();
        }

        await WaitForAsync(() => clock.ActiveTimers == 0);
        var changesAfterStop = changed;
        response.SetResult(new UnreadCountResponse(9));
        clock.Advance(TimeSpan.FromSeconds(30));
        await state.RefreshAsync();

        Assert.Multiple(() =>
        {
            Assert.That(service.CountCalls, Is.EqualTo(2));
            Assert.That(state.UnreadCount, Is.EqualTo(dispose ? 2 : 0));
            Assert.That(changed, Is.EqualTo(changesAfterStop));
            Assert.That(clock.ActiveTimers, Is.Zero);
        });
    }

    [Test]
    public async Task LogoutCountReset_DuringAuthenticationCheck_DoesNotPreventCancellation()
    {
        await state.RefreshAsync();
        auth.Authenticated = false;
        var anonymousState = await auth.GetAuthenticationStateAsync();
        var pendingAuth = new TaskCompletionSource<AuthenticationState>();
        auth.PendingState = pendingAuth.Task;
        var logoutRefresh = state.RefreshAsync();

        state.SetUnreadCount(0);
        pendingAuth.SetResult(anonymousState);
        await logoutRefresh;
        await WaitForAsync(() => clock.ActiveTimers == 0);

        Assert.That(service.CountCalls, Is.EqualTo(1));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task LateAuthenticationResult_CannotRestartPollingAfterLogoutOrDisposal(bool dispose)
    {
        var authenticatedState = await auth.GetAuthenticationStateAsync();
        var pendingAuth = new TaskCompletionSource<AuthenticationState>();
        auth.PendingState = pendingAuth.Task;
        var refresh = state.RefreshAsync();
        auth.PendingState = null;

        if (dispose)
            state.Dispose();
        else
        {
            auth.Authenticated = false;
            await state.RefreshAsync();
        }
        pendingAuth.SetResult(authenticatedState);
        await refresh;

        Assert.Multiple(() =>
        {
            Assert.That(service.CountCalls, Is.Zero);
            Assert.That(clock.TimersCreated, Is.Zero);
        });
    }

    [Test]
    public async Task ScopedServiceDisposal_CancelsPollingAndPreventsRestart()
    {
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(clock);
        services.AddSingleton<AuthenticationStateProvider>(auth);
        services.AddSingleton<INotificationService>(service);
        services.AddScoped<NotificationState>();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var scopedState = scope.ServiceProvider.GetRequiredService<NotificationState>();
        await scopedState.RefreshAsync();

        scope.Dispose();
        scope.Dispose();
        await WaitForAsync(() => clock.ActiveTimers == 0);
        await scopedState.RefreshAsync();
        clock.Advance(TimeSpan.FromSeconds(30));

        Assert.That(service.CountCalls, Is.EqualTo(1));
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        while (!condition()) await Task.Delay(1, timeout.Token);
    }

    private sealed class StubAuthState : AuthenticationStateProvider
    {
        public bool Authenticated { get; set; } = true;
        public Task<AuthenticationState>? PendingState { get; set; }
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => PendingState ?? Task.FromResult(
            new AuthenticationState(new ClaimsPrincipal(Authenticated
                ? new ClaimsIdentity([new Claim("sub", "1")], "test")
                : new ClaimsIdentity())));

        public void SetAuthenticated(bool authenticated)
        {
            Authenticated = authenticated;
            NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
        }
    }

    private sealed class StubNotificationService : INotificationService
    {
        private int countCalls;
        public int CountCalls => Volatile.Read(ref countCalls);
        public int UnreadCount { get; set; }
        public Exception? Error { get; set; }
        public Task<UnreadCountResponse>? PendingResponse { get; set; }
        public Task<UnreadCountResponse> GetUnreadCountAsync()
        {
            Interlocked.Increment(ref countCalls);
            return PendingResponse ?? (Error is null
                ? Task.FromResult(new UnreadCountResponse(UnreadCount))
                : Task.FromException<UnreadCountResponse>(Error));
        }

        public Task<NotificationListResponse> GetMyNotificationsAsync() => throw new NotSupportedException();
        public Task<NotificationResponse> MarkAsReadAsync(long notificationId) => throw new NotSupportedException();
    }

    private sealed class ManualClock : TimeProvider
    {
        private TimeSpan elapsed;
        private readonly List<ManualTimer> timers = [];
        public int TimersCreated => timers.Count;
        public int ActiveTimers => timers.Count(timer => !timer.Disposed);

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new ManualTimer(callback, state, elapsed + dueTime, period);
            timers.Add(timer);
            return timer;
        }

        public void Advance(TimeSpan amount)
        {
            elapsed += amount;
            foreach (var timer in timers.ToArray())
            {
                if (!timer.Disposed && timer.Due <= elapsed)
                {
                    while (timer.Due <= elapsed) timer.Due += timer.Period;
                    timer.Fire();
                }
            }
        }

        private sealed class ManualTimer(TimerCallback callback, object? state, TimeSpan due, TimeSpan period) : ITimer
        {
            public TimeSpan Due { get; set; } = due;
            public TimeSpan Period { get; } = period;
            private int disposed;
            public bool Disposed => Volatile.Read(ref disposed) != 0;
            public void Fire() => callback(state);
            public bool Change(TimeSpan dueTime, TimeSpan interval) => throw new NotSupportedException();
            public void Dispose() => Interlocked.Exchange(ref disposed, 1);
            public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
        }
    }
}
