using System.Net;
using DTO.Event;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using WebApp.Components.Components;
using WebApp.Services;

namespace Tests_WebApp.Events;

public class EventCancellationButtonTests
{
    private BunitContext ctx = null!;
    private CancellationService service = null!;
    private ManualClock clock = null!;

    private sealed class CancellationService : IEventService
    {
        public int Calls { get; private set; }
        public Func<long, Task<EventResponse>> Handler { get; set; } = _ => throw new NotSupportedException();
        public Task<EventResponse> CancelAsync(long eventId)
        {
            Calls++;
            return Handler(eventId);
        }
        public Task<MyEventsResponse> GetMyEventsAsync() => throw new NotSupportedException();
        public Task<MyEventsResponse> GetJoinedEventsAsync() => throw new NotSupportedException();
        public Task<List<EventOverviewResponse>> GetWaitingListEventsAsync() => throw new NotSupportedException();
        public Task<EventResponse> CreateAsync(CreateEventRequest request) => throw new NotSupportedException();
        public Task<EventResponse> UpdateAsync(long eventId, UpdateEventRequest request) => throw new NotSupportedException();
        public Task<EventBrowseResponse> BrowseAsync(EventBrowseRequest request) => throw new NotSupportedException();
        public Task<EventDetailsResponse> GetByIdAsync(long id) => throw new NotSupportedException();
    }

    private sealed class ManualClock : TimeProvider
    {
        private DateTimeOffset now = new(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);
        private readonly List<ManualTimer> timers = [];
        public override DateTimeOffset GetUtcNow() => now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new ManualTimer(callback, state, now + dueTime);
            timers.Add(timer);
            return timer;
        }
        public void Advance(TimeSpan amount, bool fireTimers = true)
        {
            now += amount;
            if (!fireTimers) return;
            foreach (var timer in timers.ToArray())
            {
                if (!timer.Disposed && timer.Due <= now) timer.Fire();
            }
        }

        private sealed class ManualTimer(TimerCallback callback, object? state, DateTimeOffset due) : ITimer
        {
            public DateTimeOffset Due { get; } = due;
            public bool Disposed { get; private set; }
            public void Fire() => callback(state);
            public bool Change(TimeSpan dueTime, TimeSpan period) => throw new NotSupportedException();
            public void Dispose() => Disposed = true;
            public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
        }
    }

    [SetUp]
    public void SetUp()
    {
        ctx = new BunitContext();
        service = new CancellationService();
        clock = new ManualClock();
        ctx.Services.AddSingleton<IEventService>(service);
        var module = ctx.JSInterop.SetupModule("./Components/Components/ConfirmationDialog.razor.js");
        module.SetupVoid("show", _ => true).SetVoidResult();
        module.SetupVoid("close", _ => true).SetVoidResult();
    }

    [TearDown]
    public void TearDown() => ctx.Dispose();

    private IRenderedComponent<EventCancellationButton> Render(EventStatus status = EventStatus.Active,
        int secondsUntilStart = 3600, Action<EventResponse>? onCancelled = null) =>
        ctx.Render<EventCancellationButton>(parameters => parameters
            .Add(c => c.EventId, 79)
            .Add(c => c.Title, "Fællesspisning")
            .Add(c => c.StartsAt, clock.GetLocalNow().DateTime.AddSeconds(secondsUntilStart))
            .Add(c => c.Status, status)
            .Add(c => c.Clock, clock)
            .Add(c => c.OnCancelled, response => onCancelled?.Invoke(response)));

    private EventResponse Cancelled(long id = 79, EventStatus status = EventStatus.Cancelled) =>
        new(id, "Fællesspisning", "Mad sammen", "", "Aarhus", 10,
            clock.GetLocalNow().DateTime.AddHours(1), [], status);

    [TestCase(EventStatus.Active, 1, true)]
    [TestCase(EventStatus.Active, 0, false)]
    [TestCase(EventStatus.Active, -1, false)]
    [TestCase(EventStatus.Cancelled, 3600, false)]
    [TestCase(EventStatus.Cancelled, -3600, false)]
    public void Controls_OnlyAppearForActiveEventsStrictlyBeforeStart(EventStatus status, int seconds, bool visible)
    {
        var cut = Render(status, seconds);

        Assert.That(cut.FindAll("button[aria-haspopup=dialog]"), Has.Count.EqualTo(visible ? 1 : 0));
        Assert.That(cut.FindAll("dialog"), Is.Empty);
        Assert.That(service.Calls, Is.Zero);
    }

    [Test]
    public async Task PendingCancellation_DisablesControlsAndRejectsDuplicateOrDismissCallbacks()
    {
        var pending = new TaskCompletionSource<EventResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        service.Handler = _ => pending.Task;
        EventResponse? cancelled = null;
        var cut = Render(onCancelled: response => cancelled = response);
        cut.Find("button[aria-haspopup=dialog]").Click();

        var submission = cut.Find("dialog .btn-primary").ClickAsync(new MouseEventArgs());

        cut.WaitForAssertion(() =>
        {
            Assert.That(service.Calls, Is.EqualTo(1));
            Assert.That(cut.FindAll("button"), Is.All.Matches<AngleSharp.Dom.IElement>(button => button.HasAttribute("disabled")));
            Assert.That(cut.Find("dialog [role=status]").TextContent, Is.EqualTo("Aflyser event..."));
            Assert.That(cut.Find("dialog").GetAttribute("aria-busy"), Is.EqualTo("true").IgnoreCase);
        });
        var dialog = cut.FindComponent<ConfirmationDialog>().Instance;
        await cut.InvokeAsync(() => dialog.OnConfirm.InvokeAsync());
        await cut.InvokeAsync(() => dialog.OnDismiss.InvokeAsync());
        Assert.That(service.Calls, Is.EqualTo(1));
        Assert.That(cut.FindAll("dialog"), Has.Count.EqualTo(1));
        Assert.That(cancelled, Is.Null);

        var updated = Cancelled();
        pending.SetResult(updated);
        await submission;

        cut.WaitForAssertion(() =>
        {
            Assert.That(cancelled, Is.SameAs(updated));
            Assert.That(cut.FindAll("button"), Is.Empty);
            Assert.That(cut.FindAll("dialog"), Is.Empty);
            Assert.That(cut.Find("[role=status]").TextContent, Does.Contain("aflyst"));
        });
    }

    [TestCase(HttpStatusCode.Forbidden, "ikke tilladelse")]
    [TestCase(HttpStatusCode.NotFound, "findes ikke længere")]
    [TestCase(HttpStatusCode.Conflict, "allerede være startet eller aflyst")]
    [TestCase(HttpStatusCode.BadRequest, "allerede være startet eller aflyst")]
    [TestCase(HttpStatusCode.InternalServerError, "kunne ikke aflyses")]
    public void ApiFailure_ShowsSafeMessageWithoutReportingSuccess(HttpStatusCode status, string message)
    {
        service.Handler = _ => Task.FromException<EventResponse>(new ApiException("private backend details", status));
        var callbackCount = 0;
        var cut = Render(onCancelled: _ => callbackCount++);
        cut.Find("button[aria-haspopup=dialog]").Click();
        cut.Find("dialog .btn-primary").Click();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[role=alert]").TextContent, Does.Contain(message).And.Not.Contain("private"));
            Assert.That(cut.Find("dialog .btn-primary").HasAttribute("disabled"), Is.False);
            Assert.That(cut.FindAll("[role=status]"), Is.Empty);
            Assert.That(callbackCount, Is.Zero);
        });
    }

    [Test]
    public void UnauthorizedCancellation_RedirectsToLoginWithCurrentPageAsReturnUrl()
    {
        var navigation = ctx.Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("/events/created");
        service.Handler = _ => Task.FromException<EventResponse>(new ApiException("private details", HttpStatusCode.Unauthorized));
        var cut = Render();
        cut.Find("button[aria-haspopup=dialog]").Click();
        cut.Find("dialog .btn-primary").Click();

        Assert.That(navigation.Uri, Does.EndWith("/login?returnUrl=%2Fevents%2Fcreated"));
    }

    [Test]
    public void EventStartsWhileDialogOpen_ConfirmationRechecksTimeWithoutCallingService()
    {
        var cut = Render(secondsUntilStart: 1);
        cut.Find("button[aria-haspopup=dialog]").Click();
        // Do not fire the timer: even before its callback runs, the click must recheck the boundary.
        clock.Advance(TimeSpan.FromSeconds(1), fireTimers: false);

        cut.Find("dialog .btn-primary").Click();

        Assert.That(service.Calls, Is.Zero);
        Assert.That(cut.Find("[role=alert]").TextContent, Does.Contain("kan ikke aflyses"));
        Assert.That(cut.FindAll("button[aria-haspopup=dialog]"), Is.Empty);
        cut.Find("[data-dialog-dismiss]").Click();
        Assert.That(cut.FindAll("dialog"), Is.Empty);
    }

    [Test]
    public async Task EventReachesStartTime_RemovesControlWithoutAnyUserAction()
    {
        var cut = Render(secondsUntilStart: 1);
        Assert.That(cut.FindAll("button[aria-haspopup=dialog]"), Has.Count.EqualTo(1));

        await cut.InvokeAsync(() => clock.Advance(TimeSpan.FromSeconds(1)));

        Assert.That(cut.FindAll("button[aria-haspopup=dialog]"), Is.Empty);
        Assert.That(service.Calls, Is.Zero);
    }

    [Test]
    public async Task EventStartsWhileDialogOpen_DisablesConfirmationButAllowsDismissal()
    {
        var cut = Render(secondsUntilStart: 1);
        cut.Find("button[aria-haspopup=dialog]").Click();

        await cut.InvokeAsync(() => clock.Advance(TimeSpan.FromSeconds(1)));

        Assert.That(cut.FindAll("button[aria-haspopup=dialog]"), Is.Empty);
        Assert.That(cut.Find("dialog .btn-primary").HasAttribute("disabled"), Is.True);
        Assert.That(cut.Find("[data-dialog-dismiss]").HasAttribute("disabled"), Is.False);
        Assert.That(cut.Find("[role=alert]").TextContent, Does.Contain("startet"));
        Assert.That(service.Calls, Is.Zero);

        cut.Find("[data-dialog-dismiss]").Click();
        Assert.That(cut.FindAll("dialog"), Is.Empty);
    }

    [TestCase(80, EventStatus.Cancelled)]
    [TestCase(79, EventStatus.Active)]
    public void UnexpectedCancellationResponse_DoesNotReportSuccess(long id, EventStatus status)
    {
        service.Handler = _ => Task.FromResult(Cancelled(id, status));
        var callbackCount = 0;
        var cut = Render(onCancelled: _ => callbackCount++);
        cut.Find("button[aria-haspopup=dialog]").Click();
        cut.Find("dialog .btn-primary").Click();

        Assert.That(callbackCount, Is.Zero);
        Assert.That(cut.Find("[role=alert]").TextContent, Does.Contain("kunne ikke aflyses"));
        Assert.That(cut.FindAll("[role=status]"), Is.Empty);
    }
}
