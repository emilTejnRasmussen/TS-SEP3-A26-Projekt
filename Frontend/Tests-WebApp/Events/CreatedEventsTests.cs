using System.Net;
using System.Security.Claims;
using DTO.Event;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using WebApp.Components.Pages;
using WebApp.Services;

namespace Tests_WebApp.Events;

public class CreatedEventsTests
{
    private BunitContext ctx = null!;
    private StubEventService service = null!;
    private StubAuthState auth = null!;
    private JSRuntimeInvocationHandler closeDialog = null!;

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
        public Func<long, Task<EventResponse>> CancelHandler { get; set; } = _ => throw new NotSupportedException();
        public List<long> CancelledIds { get; } = [];
        public int Calls { get; private set; }
        public Task<MyEventsResponse> GetMyEventsAsync()
        {
            Calls++;
            return Error is null ? Task.FromResult(Response) : Task.FromException<MyEventsResponse>(Error);
        }
        public Task<MyEventsResponse> GetJoinedEventsAsync() => throw new NotSupportedException();
        public Task<List<EventOverviewResponse>> GetWaitingListEventsAsync() => throw new NotSupportedException();
        public Task<EventResponse> CreateAsync(CreateEventRequest request) => throw new NotSupportedException();
        public Task<EventResponse> UpdateAsync(long eventId, UpdateEventRequest request) => throw new NotSupportedException();
        public Task<EventResponse> CancelAsync(long eventId)
        {
            CancelledIds.Add(eventId);
            return CancelHandler(eventId);
        }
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
        var dialogModule = ctx.JSInterop.SetupModule("./Components/Components/ConfirmationDialog.razor.js");
        dialogModule.SetupVoid("show", _ => true).SetVoidResult();
        closeDialog = dialogModule.SetupVoid("close", _ => true).SetVoidResult();
    }

    [TearDown]
    public void TearDown()
    {
        closeDialog.Dispose();
        ctx.Dispose();
    }

    private static EventOverviewResponse Event(long id, DateTime date, EventStatus status = EventStatus.Active) =>
        new(id, $"Event {id}", "Beskrivelse", "Aarhus", date, status);

    [Test]
    public void Events_AreRepartitionedByStatusAndDateSortedAndDeduplicated()
    {
        var now = DateTime.Now;
        var cancelled = Event(3, now.AddDays(3), EventStatus.Cancelled);
        // Deliberately use unsorted and overlapping server collections: the page owns presentation groups.
        service.Response = new MyEventsResponse(
            [Event(2, now.AddDays(2)), cancelled, Event(6, now.AddDays(-2)), Event(4, now.AddDays(-1), EventStatus.Cancelled)],
            [Event(5, now.AddDays(-1)), Event(1, now.AddDays(1)), cancelled]);

        var cut = ctx.Render<CreatedEvents>();

        Assert.Multiple(() =>
        {
            Assert.That(Links(cut, "upcoming"), Is.EqualTo(new[] { "/events/1", "/events/2" }));
            Assert.That(Links(cut, "cancelled"), Is.EqualTo(new[] { "/events/3", "/events/4" }));
            Assert.That(Links(cut, "past"), Is.EqualTo(new[] { "/events/5", "/events/6" }));
            Assert.That(cut.FindAll(".event-card"), Has.Count.EqualTo(6));
            Assert.That(cut.FindAll("section[aria-labelledby=cancelled-events-heading] .badge")
                .Select(badge => badge.TextContent), Is.All.EqualTo("Aflyst"));
            Assert.That(cut.FindAll("section[aria-labelledby=past-events-heading] .badge")
                .Select(badge => badge.TextContent), Is.All.EqualTo("Afsluttet"));
        });
    }

    private static string?[] Links(IRenderedComponent<CreatedEvents> cut, string section) =>
        cut.FindAll($"section[aria-labelledby={section}-events-heading] a")
            .Select(link => link.GetAttribute("href")).ToArray();

    [Test]
    public void EmptyCollections_ShowDanishEmptyStateForEverySection()
    {
        var cut = ctx.Render<CreatedEvents>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("section[aria-labelledby=upcoming-events-heading]").TextContent, Does.Contain("Du har ingen kommende events."));
            Assert.That(cut.Find("section[aria-labelledby=cancelled-events-heading]").TextContent, Does.Contain("Du har ingen aflyste events."));
            Assert.That(cut.Find("section[aria-labelledby=past-events-heading]").TextContent, Does.Contain("Du har ingen tidligere events."));
        });
    }

    [Test]
    public void UnauthenticatedUser_IsRedirectedWithoutLoadingEvents()
    {
        auth.Authenticated = false;

        ctx.Render<CreatedEvents>();

        Assert.That(ctx.Services.GetRequiredService<NavigationManager>().Uri, Does.EndWith("/login"));
        Assert.That(service.Calls, Is.Zero);
    }

    [Test]
    public void UnauthorizedResponse_RedirectsToLogin()
    {
        service.Error = new ApiException("Internal details", HttpStatusCode.Unauthorized);

        ctx.Render<CreatedEvents>();

        Assert.That(ctx.Services.GetRequiredService<NavigationManager>().Uri, Does.EndWith("/login"));
    }

    [Test]
    public void NetworkFailure_ShowsSafeErrorAndRetryReloadsEvents()
    {
        service.Error = new HttpRequestException("Internal connection details");
        var cut = ctx.Render<CreatedEvents>();
        Assert.That(cut.Find("[role=alert]").TextContent,
            Is.EqualTo("Der kunne ikke oprettes forbindelse til serveren. Prøv igen om lidt."));
        service.Error = null;
        service.Response = new MyEventsResponse([Event(1, DateTime.Now.AddDays(1))], []);

        cut.Find("button").Click();

        Assert.That(service.Calls, Is.EqualTo(2));
        Assert.That(Links(cut, "upcoming"), Is.EqualTo(new[] { "/events/1" }));
        Assert.That(cut.FindAll("[role=alert]"), Is.Empty);
    }

    [Test]
    public void Cancellation_IsOutsideCardAndRequiresExplicitConfirmation()
    {
        service.Response = new MyEventsResponse(
            [Event(1, DateTime.Now.AddDays(1)), Event(2, DateTime.Now.AddDays(2), EventStatus.Cancelled)],
            [Event(3, DateTime.Now.AddDays(-1))]);
        var cut = ctx.Render<CreatedEvents>();
        var button = cut.Find("button[aria-haspopup=dialog]");

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("button[aria-haspopup=dialog]"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll("a button"), Is.Empty);
            Assert.That(button.ParentElement!.QuerySelector("a")!.GetAttribute("href"), Is.EqualTo("/events/1"));
            Assert.That(cut.FindAll("dialog"), Is.Empty);
        });

        button.Click();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("dialog").TextContent, Does.Contain("Event 1").And.Contain("permanent").And.Contain("kan ikke fortrydes"));
            Assert.That(service.CancelledIds, Is.Empty);
        });

        cut.Find("[data-dialog-dismiss]").Click();

        Assert.That(cut.FindAll("dialog"), Is.Empty);
        Assert.That(service.CancelledIds, Is.Empty);
        Assert.That(Links(cut, "upcoming"), Is.EqualTo(new[] { "/events/1" }));
    }

    [Test]
    public void SuccessfulCancellation_ImmediatelyMovesUpdatedEventAndDeduplicatesWithoutReload()
    {
        var date = DateTime.Now.AddDays(1);
        var active = Event(1, date);
        service.Response = new MyEventsResponse([active, Event(2, date.AddDays(1))], [active]);
        service.CancelHandler = id => Task.FromResult(new EventResponse(id, "Opdateret titel", "Ny beskrivelse",
            "", "Odense", 10, date, [], EventStatus.Cancelled));
        var cut = ctx.Render<CreatedEvents>();

        cut.Find("button[aria-label='Aflys eventet Event 1']").Click();
        cut.Find("dialog .btn-primary").Click();

        Assert.Multiple(() =>
        {
            Assert.That(service.CancelledIds, Is.EqualTo(new[] { 1L }));
            Assert.That(service.Calls, Is.EqualTo(1));
            Assert.That(Links(cut, "upcoming"), Is.EqualTo(new[] { "/events/2" }));
            Assert.That(Links(cut, "cancelled"), Is.EqualTo(new[] { "/events/1" }));
            Assert.That(cut.FindAll("a[href='/events/1']"), Has.Count.EqualTo(1));
            Assert.That(cut.Find("section[aria-labelledby=cancelled-events-heading]").TextContent,
                Does.Contain("Opdateret titel").And.Contain("Ny beskrivelse").And.Contain("Odense").And.Contain("Aflyst"));
            Assert.That(cut.Find("[role=status]").TextContent, Does.Contain("Opdateret titel").And.Contain("aflyst"));
            Assert.That(cut.FindAll("dialog"), Is.Empty);
        });
    }

    [Test]
    public void FailedCancellation_LeavesCardInPlaceAndAllowsRetry()
    {
        var date = DateTime.Now.AddDays(1);
        service.Response = new MyEventsResponse([Event(1, date)], []);
        service.CancelHandler = _ => Task.FromException<EventResponse>(new HttpRequestException("private server details"));
        var cut = ctx.Render<CreatedEvents>();
        cut.Find("button[aria-haspopup=dialog]").Click();
        cut.Find("dialog .btn-primary").Click();

        Assert.Multiple(() =>
        {
            Assert.That(Links(cut, "upcoming"), Is.EqualTo(new[] { "/events/1" }));
            Assert.That(Links(cut, "cancelled"), Is.Empty);
            Assert.That(cut.Find("[role=alert]").TextContent, Does.Contain("forbindelse").And.Not.Contain("private"));
            Assert.That(cut.FindAll("[role=status]"), Is.Empty);
            Assert.That(cut.Find("dialog .btn-primary").HasAttribute("disabled"), Is.False);
        });

        service.CancelHandler = id => Task.FromResult(new EventResponse(id, "Event 1", "Beskrivelse", "", "Aarhus",
            10, date, [], EventStatus.Cancelled));
        cut.Find("dialog .btn-primary").Click();

        Assert.That(service.CancelledIds, Is.EqualTo(new[] { 1L, 1L }));
        Assert.That(Links(cut, "cancelled"), Is.EqualTo(new[] { "/events/1" }));
        Assert.That(cut.FindAll("[role=alert]"), Is.Empty);
        Assert.That(service.Calls, Is.EqualTo(1));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void SuccessfulCancellation_StillMovesCardIfClosingDialogFails(bool timedOut)
    {
        closeDialog.SetException<Exception>(timedOut
            ? new TaskCanceledException("Browser did not respond")
            : new JSDisconnectedException("Browser disconnected"));
        var date = DateTime.Now.AddDays(1);
        service.Response = new MyEventsResponse([Event(1, date)], []);
        service.CancelHandler = id => Task.FromResult(new EventResponse(id, "Event 1", "Beskrivelse", "", "Aarhus",
            10, date, [], EventStatus.Cancelled));
        var cut = ctx.Render<CreatedEvents>();

        cut.Find("button[aria-haspopup=dialog]").Click();
        cut.Find("dialog .btn-primary").Click();

        Assert.That(Links(cut, "upcoming"), Is.Empty);
        Assert.That(Links(cut, "cancelled"), Is.EqualTo(new[] { "/events/1" }));
        Assert.That(cut.Find("[role=status]").TextContent, Does.Contain("aflyst"));
        Assert.That(service.CancelledIds, Is.EqualTo(new[] { 1L }));
        Assert.That(service.Calls, Is.EqualTo(1));
    }
}
