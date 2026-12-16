using System.Security.Claims;
using DTO.Event;
using DTO.Participation;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using WebApp.Components.Pages;
using WebApp.Services;

namespace Tests_WebApp.Events;

public class EventDetailsTests
{
    private const long EventId = 7;

    private BunitContext ctx = null!;
    private StubEventService events = null!;
    private StubParticipationService participations = null!;

    private sealed class StubAuthState : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(
            new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "1")], "test"))));
    }

    private sealed class StubEventService : IEventService
    {
        public EventDetailsResponse Details { get; set; } = null!;
        public List<long> CancelledIds { get; } = [];
        public int DetailsRequests { get; private set; }

        public Task<EventDetailsResponse> GetByIdAsync(long id)
        {
            DetailsRequests++;
            return Task.FromResult(Details);
        }

        public Task<EventResponse> CancelAsync(long eventId)
        {
            CancelledIds.Add(eventId);
            return Task.FromResult(new EventResponse(
                Details.Id, Details.Title, Details.ShortDescription, Details.LongDescription,
                Details.Location, Details.MaxParticipants, Details.DateTime, [1], EventStatus.Cancelled));
        }

        public Task<EventResponse> CreateAsync(CreateEventRequest request) => throw new NotSupportedException();
        public Task<EventResponse> UpdateAsync(long eventId, UpdateEventRequest request) => throw new NotSupportedException();
        public Task<MyEventsResponse> GetMyEventsAsync() => throw new NotSupportedException();
        public Task<MyEventsResponse> GetJoinedEventsAsync() => throw new NotSupportedException();
        public Task<List<EventOverviewResponse>> GetWaitingListEventsAsync() => throw new NotSupportedException();
        public Task<EventBrowseResponse> BrowseAsync(EventBrowseRequest request) => throw new NotSupportedException();
    }

    private sealed class StubParticipationService : IParticipationService
    {
        public int Calls { get; private set; }

        public Task<ParticipationResponse> JoinAsync(long eventId)
        {
            Calls++;
            return Task.FromResult(new ParticipationResponse(eventId, "SignedUp", 0));
        }

        public Task<ParticipationResponse> CancelAsync(long eventId)
        {
            Calls++;
            return Task.FromResult(new ParticipationResponse(eventId, "Cancelled", 0));
        }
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

        public void Advance(TimeSpan amount)
        {
            now += amount;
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
        events = new StubEventService();
        participations = new StubParticipationService();
        ctx.Services.AddSingleton<IEventService>(events);
        ctx.Services.AddSingleton<IParticipationService>(participations);
        ctx.Services.AddSingleton<AuthenticationStateProvider>(new StubAuthState());
        var module = ctx.JSInterop.SetupModule("./Components/Components/ConfirmationDialog.razor.js");
        module.SetupVoid("show", _ => true).SetVoidResult();
        module.SetupVoid("close", _ => true).SetVoidResult();
    }

    [TearDown]
    public void TearDown() => ctx.Dispose();

    private static EventDetailsResponse Details(
        EventStatus status = EventStatus.Active,
        bool isHost = false,
        bool isSignedUp = false) =>
        new(EventId, "Fællesspisning", "Kort", "Lang", "Aarhus", 10, DateTime.Now.AddDays(2),
            [new HostResponse(1, "Vært Hansen")], 1, 9, isHost, isSignedUp, false, 0, false,
            isHost ? [] : null, status);

    private IRenderedComponent<EventDetails> Render() =>
        ctx.Render<EventDetails>(parameters => parameters.Add(p => p.Id, EventId));

    [Test]
    public void HostOfActiveUpcomingEvent_SeesEditLinkAlongsideCancellation()
    {
        events.Details = Details(isHost: true);

        var cut = Render();

        cut.WaitForAssertion(() =>
        {
            var edit = cut.Find("a[href='/events/7/edit']");
            Assert.That(edit.TextContent.Trim(), Is.EqualTo("Rediger event"));
            Assert.That(edit.ClassList, Does.Contain("btn"));
            Assert.That(cut.FindAll("button[aria-haspopup=dialog]"), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task EventReachesStartTime_RemovesEditAndCancellationWithoutReloading()
    {
        var clock = new ManualClock();
        events.Details = Details(isHost: true) with { DateTime = clock.GetLocalNow().DateTime.AddSeconds(1) };
        var cut = ctx.Render<EventDetails>(parameters => parameters
            .Add(p => p.Id, EventId)
            .Add(p => p.Clock, clock));
        Assert.That(cut.FindAll("a[href='/events/7/edit']"), Has.Count.EqualTo(1));
        Assert.That(cut.FindAll("button[aria-haspopup=dialog]"), Has.Count.EqualTo(1));

        await cut.InvokeAsync(() => clock.Advance(TimeSpan.FromSeconds(1)));

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.FindAll("a[href='/events/7/edit']"), Is.Empty);
            Assert.That(cut.FindAll("button[aria-haspopup=dialog]"), Is.Empty);
            Assert.That(events.DetailsRequests, Is.EqualTo(1));
            Assert.That(events.CancelledIds, Is.Empty);
            Assert.That(participations.Calls, Is.Zero);
        });
    }

    [TestCase(false, EventStatus.Active, 1)]
    [TestCase(true, EventStatus.Cancelled, 1)]
    [TestCase(true, EventStatus.Active, -1)]
    [TestCase(true, EventStatus.Unspecified, 1)]
    public void IneligibleEvent_OffersNoEditAction(bool isHost, EventStatus status, int daysUntilStart)
    {
        events.Details = Details(status, isHost) with { DateTime = DateTime.Now.AddDays(daysUntilStart) };

        var cut = Render();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.FindAll("a[href='/events/7/edit']"), Is.Empty);
            Assert.That(cut.Markup, Does.Not.Contain("Rediger event"));
        });
    }

    [Test]
    public void HostOfActiveEvent_SeesWorkingCancelButton()
    {
        events.Details = Details(isHost: true);

        var cut = Render();

        cut.WaitForAssertion(() =>
            Assert.That(cut.FindAll("button[aria-haspopup=dialog]"), Has.Count.EqualTo(1)));
    }

    [Test]
    public void HostCancelsEventFromDetailsPage_PageShowsEventAsCancelled()
    {
        events.Details = Details(isHost: true);
        var cut = Render();
        cut.WaitForAssertion(() => cut.Find("button[aria-haspopup=dialog]"));

        cut.Find("button[aria-haspopup=dialog]").Click();
        cut.Find("dialog .btn-primary").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.That(events.CancelledIds, Is.EqualTo(new[] { EventId }));
            Assert.That(cut.Find(".banner-content").TextContent, Is.EqualTo("Dette event er aflyst."));
            Assert.That(cut.Find("[role=status]").TextContent, Does.Contain("er aflyst"));
            Assert.That(cut.FindAll("button[aria-haspopup=dialog]"), Is.Empty);
            Assert.That(cut.FindAll("a[href='/events/7/edit']"), Is.Empty);
            Assert.That(cut.Find(".badge").TextContent, Is.EqualTo("Aflyst"));
            Assert.That(cut.Markup, Does.Not.Contain("ledige pladser"));
            Assert.That(events.DetailsRequests, Is.EqualTo(1));
        });
    }

    [Test]
    public void CancelledEvent_SignedUpUser_SeesCancelledStateWithoutParticipationButtons()
    {
        events.Details = Details(EventStatus.Cancelled, isSignedUp: true);

        var cut = Render();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Find(".banner-content").TextContent, Is.EqualTo("Dette event er aflyst."));
            Assert.That(cut.Find(".badge").TextContent, Is.EqualTo("Aflyst"));
            Assert.That(cut.Markup, Does.Not.Contain("Afmeld deltagelse"));
            Assert.That(cut.Markup, Does.Not.Contain("Du er tilmeldt"));
            Assert.That(cut.Markup, Does.Not.Contain("Tilmeld dig"));
            Assert.That(cut.Markup, Does.Not.Contain("ledige pladser"));
            Assert.That(participations.Calls, Is.Zero);
        });
    }

    [Test]
    public void CancelledEvent_Host_SeesNoCancelOrEditButton()
    {
        events.Details = Details(EventStatus.Cancelled, isHost: true);

        var cut = Render();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Eventet er aflyst"));
            Assert.That(cut.FindAll("button[aria-haspopup=dialog]"), Is.Empty);
            Assert.That(cut.Markup, Does.Not.Contain("Rediger event"));
        });
    }

    [Test]
    public void ActiveEvent_SignedUpUser_StillSeesCancelParticipationButton()
    {
        events.Details = Details(isSignedUp: true);

        var cut = Render();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Afmeld deltagelse"));
            Assert.That(cut.Markup, Does.Not.Contain("Dette event er aflyst."));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public void EventWithUnspecifiedStatus_OffersNoParticipationOrCancellationActions(bool isHost)
    {
        events.Details = Details(EventStatus.Unspecified, isHost: isHost, isSignedUp: !isHost);

        var cut = Render();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Ukendt status"));
            Assert.That(cut.Markup, Does.Not.Contain("ledige pladser"));
            Assert.That(cut.Markup, Does.Not.Contain("Afmeld deltagelse"));
            Assert.That(cut.Markup, Does.Not.Contain("Tilmeld dig"));
            Assert.That(cut.FindAll("button[aria-haspopup=dialog]"), Is.Empty);
            Assert.That(participations.Calls, Is.Zero);
        });
    }

    [Test]
    public void EventStartedInLocalTime_ParticipationCancellationIsDisabled()
    {
        events.Details = Details(isSignedUp: true) with { DateTime = DateTime.Now.AddMinutes(-30) };

        var cut = Render();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Find(".banner-content").TextContent, Does.Contain("Eventet er startet"));
            var cancel = cut.FindAll("button").Single(button => button.TextContent.Contains("Afmeld deltagelse"));
            Assert.That(cancel.HasAttribute("disabled"), Is.True);
            Assert.That(cut.Markup, Does.Not.Contain("ledige pladser"));
            Assert.That(participations.Calls, Is.Zero);
        });
    }
}
