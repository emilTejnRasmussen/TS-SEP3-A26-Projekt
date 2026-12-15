using System.Net;
using System.Security.Claims;
using DTO.Event;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using WebApp.Components.Pages;
using WebApp.Services;

namespace Tests_WebApp.Events;

public class JoinedEventsTests
{
    private BunitContext ctx = null!;
    private StubEventService service = null!;
    private StubAuthState auth = null!;

    private sealed class StubAuthState : AuthenticationStateProvider
    {
        public bool Authenticated { get; set; } = true;
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(
            new AuthenticationState(new ClaimsPrincipal(Authenticated
                ? new ClaimsIdentity([new Claim("sub", "1")], "test")
                : new ClaimsIdentity())));
    }

    private sealed class StubEventService : IEventService
    {
        public MyEventsResponse Response { get; set; } = new([], []);
        public Exception? Error { get; set; }
        public TaskCompletionSource<MyEventsResponse>? Pending { get; set; }
        public int Calls { get; private set; }

        public Task<MyEventsResponse> GetJoinedEventsAsync()
        {
            Calls++;
            if (Pending is not null) return Pending.Task;
            return Error is null ? Task.FromResult(Response) : Task.FromException<MyEventsResponse>(Error);
        }

        public List<EventOverviewResponse> WaitingList { get; set; } = [];
        public Exception? WaitingListError { get; set; }
        public int WaitingListCalls { get; private set; }

        public Task<List<EventOverviewResponse>> GetWaitingListEventsAsync()
        {
            WaitingListCalls++;
            return WaitingListError is null
                ? Task.FromResult(WaitingList)
                : Task.FromException<List<EventOverviewResponse>>(WaitingListError);
        }

        public Task<MyEventsResponse> GetMyEventsAsync() => throw new NotSupportedException();
        public Task<EventResponse> CreateAsync(CreateEventRequest request) => throw new NotSupportedException();
        public Task<EventResponse> UpdateAsync(long eventId, UpdateEventRequest request) => throw new NotSupportedException();
        public Task<EventResponse> CancelAsync(long eventId) => throw new NotSupportedException();
        public Task<EventBrowseResponse> BrowseAsync(EventBrowseRequest request) => throw new NotSupportedException();
        public Task<EventDetailsResponse> GetByIdAsync(long id) => throw new NotSupportedException();
    }

    [SetUp]
    public void SetUp()
    {
        ctx = new BunitContext();
        service = new StubEventService();
        auth = new StubAuthState();
        ctx.Services.AddSingleton<IEventService>(service);
        ctx.Services.AddSingleton<AuthenticationStateProvider>(auth);
    }

    [TearDown]
    public void TearDown() => ctx.Dispose();

    private static EventOverviewResponse Event(long id, DateTime date, EventStatus status = EventStatus.Active) =>
        new(id, $"Event {id}", "Beskrivelse", "Aarhus", date, status);

    private static string?[] Links(IRenderedComponent<JoinedEvents> cut, string section) =>
        cut.FindAll($"section[aria-labelledby={section}-events-heading] a")
            .Select(link => link.GetAttribute("href")).ToArray();

    private string CurrentUri => ctx.Services.GetRequiredService<NavigationManager>().Uri;

    [Test]
    public void Events_AreShownAsCardsInServerOrderWithUpcomingFirst()
    {
        var now = DateTime.Now;
        service.Response = new MyEventsResponse(
            [Event(2, now.AddDays(1)), Event(1, now.AddDays(3))],
            [Event(4, now.AddDays(-1)), Event(3, now.AddDays(-5))]);

        var cut = ctx.Render<JoinedEvents>();

        var headings = cut.FindAll("h2").Select(h => h.TextContent).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(headings, Is.EqualTo(new[] { "Kommende events", "Tidligere events", "Venteliste" }));
            Assert.That(Links(cut, "upcoming"), Is.EqualTo(new[] { "/events/2", "/events/1" }));
            Assert.That(Links(cut, "past"), Is.EqualTo(new[] { "/events/4", "/events/3" }));
            Assert.That(cut.FindAll(".event-grid .event-card"), Has.Count.EqualTo(4));
        });
    }

    [Test]
    public void PastEvents_AreMarkedAsCompleted()
    {
        service.Response = new MyEventsResponse(
            [Event(1, DateTime.Now.AddDays(1))],
            [Event(2, DateTime.Now.AddDays(-1))]);

        var cut = ctx.Render<JoinedEvents>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("section[aria-labelledby=past-events-heading] .badge").TextContent,
                Is.EqualTo("Afsluttet"));
            Assert.That(cut.FindAll("section[aria-labelledby=upcoming-events-heading] .badge"), Is.Empty);
        });
    }

    [Test]
    public void CancelledEvent_IsMarkedAsCancelled()
    {
        service.Response = new MyEventsResponse([Event(1, DateTime.Now.AddDays(1), EventStatus.Cancelled)], []);

        var cut = ctx.Render<JoinedEvents>();

        Assert.That(cut.Find("section[aria-labelledby=upcoming-events-heading] .badge").TextContent,
            Is.EqualTo("Aflyst"));
    }

    [Test]
    public void NoJoinedEvents_ShowsEmptyStateWithoutSections()
    {
        var cut = ctx.Render<JoinedEvents>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[role=status]").TextContent, Is.EqualTo("Du er ikke tilmeldt nogen events endnu."));
            Assert.That(cut.FindAll("section"), Is.Empty);
            Assert.That(cut.FindAll("a[href='/events']"), Is.Not.Empty);
        });
    }

    [Test]
    public void OnlyPastEvents_ShowsEmptyTextForUpcomingSection()
    {
        service.Response = new MyEventsResponse([], [Event(1, DateTime.Now.AddDays(-1))]);

        var cut = ctx.Render<JoinedEvents>();

        Assert.That(cut.Find("section[aria-labelledby=upcoming-events-heading]").TextContent,
            Does.Contain("Du har ingen kommende events."));
    }

    [Test]
    public void WhileLoading_ShowsLoadingStatus()
    {
        service.Pending = new TaskCompletionSource<MyEventsResponse>();

        var cut = ctx.Render<JoinedEvents>();

        Assert.That(cut.Find("[role=status]").TextContent, Is.EqualTo("Henter dine tilmeldte events..."));

        service.Pending.SetResult(new MyEventsResponse([Event(1, DateTime.Now.AddDays(1))], []));
        cut.WaitForAssertion(() => Assert.That(Links(cut, "upcoming"), Is.EqualTo(new[] { "/events/1" })));
    }

    [Test]
    public void UnauthenticatedUser_IsRedirectedWithoutLoadingEvents()
    {
        auth.Authenticated = false;

        ctx.Render<JoinedEvents>();

        Assert.Multiple(() =>
        {
            Assert.That(CurrentUri, Does.EndWith("/login"));
            Assert.That(service.Calls, Is.Zero);
        });
    }

    [Test]
    public void UnauthorizedResponse_RedirectsToLogin()
    {
        service.Error = new ApiException("Internal details", HttpStatusCode.Unauthorized);

        ctx.Render<JoinedEvents>();

        Assert.That(CurrentUri, Does.EndWith("/login"));
    }

    [TestCase(HttpStatusCode.ServiceUnavailable, "Events er ikke tilgængelige lige nu. Prøv igen om lidt.")]
    [TestCase(HttpStatusCode.InternalServerError, "Events kunne ikke hentes. Prøv igen om lidt.")]
    public void ApiFailure_ShowsFriendlyMessageWithoutServerDetails(HttpStatusCode status, string expected)
    {
        service.Error = new ApiException("private server details", status);

        var cut = ctx.Render<JoinedEvents>();

        Assert.That(cut.Find("[role=alert]").TextContent, Is.EqualTo(expected));
    }

    [Test]
    public void NetworkFailure_ShowsErrorAndRetryReloadsEvents()
    {
        service.Error = new HttpRequestException("Internal connection details");
        var cut = ctx.Render<JoinedEvents>();
        Assert.That(cut.Find("[role=alert]").TextContent,
            Is.EqualTo("Der kunne ikke oprettes forbindelse til serveren. Prøv igen om lidt."));
        service.Error = null;
        service.Response = new MyEventsResponse([Event(1, DateTime.Now.AddDays(1))], []);

        cut.Find("button").Click();

        Assert.Multiple(() =>
        {
            Assert.That(service.Calls, Is.EqualTo(2));
            Assert.That(Links(cut, "upcoming"), Is.EqualTo(new[] { "/events/1" }));
            Assert.That(cut.FindAll("[role=alert]"), Is.Empty);
        });
    }

    private static string?[] WaitingListLinks(IRenderedComponent<JoinedEvents> cut) =>
        cut.FindAll("aside[aria-labelledby=waiting-list-heading] a")
            .Select(link => link.GetAttribute("href")).ToArray();

    [Test]
    public void WaitingList_IsShownAsCardsInItsOwnAside()
    {
        service.Response = new MyEventsResponse([Event(1, DateTime.Now.AddDays(1))], []);
        service.WaitingList = [Event(7, DateTime.Now.AddDays(2)), Event(8, DateTime.Now.AddDays(4))];

        var cut = ctx.Render<JoinedEvents>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("#waiting-list-heading").TextContent, Is.EqualTo("Venteliste"));
            Assert.That(WaitingListLinks(cut), Is.EqualTo(new[] { "/events/7", "/events/8" }));
            Assert.That(Links(cut, "upcoming"), Is.EqualTo(new[] { "/events/1" }));
        });
    }

    [Test]
    public void EmptyWaitingList_ShowsEmptyText()
    {
        service.Response = new MyEventsResponse([Event(1, DateTime.Now.AddDays(1))], []);

        var cut = ctx.Render<JoinedEvents>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("aside").TextContent,
                Does.Contain("Du er ikke på ventelisten til nogen events endnu."));
            Assert.That(WaitingListLinks(cut), Is.Empty);
        });
    }

    [Test]
    public void NoJoinedEvents_StillShowsWaitingList()
    {
        service.WaitingList = [Event(7, DateTime.Now.AddDays(2))];

        var cut = ctx.Render<JoinedEvents>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[role=status]").TextContent, Is.EqualTo("Du er ikke tilmeldt nogen events endnu."));
            Assert.That(WaitingListLinks(cut), Is.EqualTo(new[] { "/events/7" }));
        });
    }

    [Test]
    public void WaitingListFailure_ShowsErrorAndRetryReloadsBothLists()
    {
        service.WaitingListError = new HttpRequestException("Internal connection details");
        var cut = ctx.Render<JoinedEvents>();
        Assert.That(cut.Find("[role=alert]").TextContent,
            Is.EqualTo("Der kunne ikke oprettes forbindelse til serveren. Prøv igen om lidt."));
        service.WaitingListError = null;
        service.WaitingList = [Event(7, DateTime.Now.AddDays(2))];

        cut.Find("button").Click();

        Assert.Multiple(() =>
        {
            Assert.That(service.Calls, Is.EqualTo(2));
            Assert.That(service.WaitingListCalls, Is.EqualTo(2));
            Assert.That(WaitingListLinks(cut), Is.EqualTo(new[] { "/events/7" }));
            Assert.That(cut.FindAll("[role=alert]"), Is.Empty);
        });
    }
}
