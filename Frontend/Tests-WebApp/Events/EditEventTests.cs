using System.Globalization;
using System.Net;
using System.Security.Claims;
using DTO.Event;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using WebApp.Components.Pages;
using WebApp.Services;

namespace Tests_WebApp.Events;

public class EditEventTests
{
    private const long EventId = 7;
    private static readonly DateTime OriginalDate = new(2099, 1, 2, 18, 30, 0);
    private static readonly DateTime UpdatedDate = new(2099, 2, 3, 19, 45, 0);
    private BunitContext ctx = null!;
    private StubEventService events = null!;
    private StubAuthState auth = null!;
    private NavigationManager navigation = null!;

    private sealed class StubAuthState : AuthenticationStateProvider
    {
        public bool Authenticated { get; set; } = true;
        public Func<Task<AuthenticationState>>? Handler { get; set; }
        public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
            Handler?.Invoke() ?? Task.FromResult(State(Authenticated));

        public static AuthenticationState State(bool authenticated) =>
            new(new ClaimsPrincipal(authenticated
                ? new ClaimsIdentity([new Claim("sub", "1")], "test")
                : new ClaimsIdentity()));
    }

    private sealed class StubEventService : IEventService
    {
        public EventDetailsResponse Details { get; set; } = new(
            EventId, "Fællesspisning", "Mad sammen", "Medbring en ret", "Aarhus", 10, OriginalDate,
            [new HostResponse(1, "Vært Hansen")], 3, 7, true, false, false, 0, false, [], EventStatus.Active);
        public Exception? LoadError { get; set; }
        public List<long> LoadedIds { get; } = [];
        public List<(long Id, UpdateEventRequest Request)> Updates { get; } = [];
        public Func<long, UpdateEventRequest, Task<EventResponse>>? UpdateHandler { get; set; }
        public Func<long, Task<EventDetailsResponse>>? GetHandler { get; set; }

        public Task<EventDetailsResponse> GetByIdAsync(long id)
        {
            LoadedIds.Add(id);
            return GetHandler?.Invoke(id)
                   ?? (LoadError is null ? Task.FromResult(Details) : Task.FromException<EventDetailsResponse>(LoadError));
        }

        public Task<EventResponse> UpdateAsync(long eventId, UpdateEventRequest request)
        {
            Updates.Add((eventId, new UpdateEventRequest
            {
                Title = request.Title, ShortDescription = request.ShortDescription,
                LongDescription = request.LongDescription, Location = request.Location,
                MaxParticipants = request.MaxParticipants, DateTime = request.DateTime
            }));
            return UpdateHandler?.Invoke(eventId, request) ?? Task.FromResult(Updated(eventId, request));
        }

        public static EventResponse Updated(long id, UpdateEventRequest request) => new(
            id, request.Title, request.ShortDescription, request.LongDescription, request.Location,
            request.MaxParticipants, request.DateTime, [1], EventStatus.Active);

        public Task<EventResponse> CreateAsync(CreateEventRequest request) => throw new NotSupportedException();
        public Task<EventResponse> CancelAsync(long eventId) => throw new NotSupportedException();
        public Task<MyEventsResponse> GetMyEventsAsync() => throw new NotSupportedException();
        public Task<MyEventsResponse> GetJoinedEventsAsync() => throw new NotSupportedException();
        public Task<List<EventOverviewResponse>> GetWaitingListEventsAsync() => throw new NotSupportedException();
        public Task<EventBrowseResponse> BrowseAsync(EventBrowseRequest request) => throw new NotSupportedException();
    }

    [SetUp]
    public void SetUp()
    {
        ctx = new BunitContext();
        events = new StubEventService();
        auth = new StubAuthState();
        ctx.Services.AddSingleton<IEventService>(events);
        ctx.Services.AddSingleton<AuthenticationStateProvider>(auth);
        navigation = ctx.Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo($"/events/{EventId}/edit");
    }

    [TearDown]
    public void TearDown() => ctx.Dispose();

    private IRenderedComponent<EditEvent> Render() =>
        ctx.Render<EditEvent>(parameters => parameters.Add(page => page.Id, EventId));

    private static string Format(DateTime date) => date.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);

    private static void Fill(IRenderedComponent<EditEvent> cut)
    {
        cut.Find("#event-title").Change("Brætspilsaften");
        cut.Find("#event-short-description").Change("Spil sammen");
        cut.Find("#event-long-description").Change("Medbring dit yndlingsspil");
        cut.Find("#event-location").Change("København");
        cut.Find("#event-max-participants").Change("12");
        cut.Find("#event-date-time").Change(Format(UpdatedDate));
    }

    private static void AssertEnteredValues(IRenderedComponent<EditEvent> cut)
    {
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("#event-title").GetAttribute("value"), Is.EqualTo("Brætspilsaften"));
            Assert.That(cut.Find("#event-short-description").GetAttribute("value"), Is.EqualTo("Spil sammen"));
            Assert.That(cut.FindComponent<InputTextArea>().Instance.Value, Is.EqualTo("Medbring dit yndlingsspil"));
            Assert.That(cut.Find("#event-location").GetAttribute("value"), Is.EqualTo("København"));
            Assert.That(cut.Find("#event-max-participants").GetAttribute("value"), Is.EqualTo("12"));
            Assert.That(cut.Find("#event-date-time").GetAttribute("value"), Does.StartWith(Format(UpdatedDate)));
        });
    }

    [Test]
    public void Load_PrefillsAllSixEditableFieldsAndExplainsCapacity()
    {
        var cut = Render();

        Assert.Multiple(() =>
        {
            Assert.That(events.LoadedIds, Is.EqualTo(new[] { EventId }));
            Assert.That(cut.Find("#event-title").GetAttribute("value"), Is.EqualTo(events.Details.Title));
            Assert.That(cut.Find("#event-short-description").GetAttribute("value"), Is.EqualTo(events.Details.ShortDescription));
            Assert.That(cut.FindComponent<InputTextArea>().Instance.Value, Is.EqualTo(events.Details.LongDescription));
            Assert.That(cut.Find("#event-location").GetAttribute("value"), Is.EqualTo(events.Details.Location));
            Assert.That(cut.Find("#event-max-participants").GetAttribute("value"), Is.EqualTo("10"));
            Assert.That(cut.Find("#event-date-time").GetAttribute("value"), Does.StartWith(Format(OriginalDate)));
            Assert.That(cut.Markup, Does.Contain("3").And.Contain("ventelisten"));
        });
    }

    [TestCase(false, EventStatus.Active, false)]
    [TestCase(true, EventStatus.Cancelled, false)]
    [TestCase(true, EventStatus.Unspecified, false)]
    [TestCase(true, EventStatus.Active, true)]
    public void DirectAccess_RejectsUsersOrEventsThatCannotBeEdited(bool isHost, EventStatus status, bool started)
    {
        events.Details = events.Details with
        {
            IsHost = isHost, Status = status, DateTime = started ? DateTime.Now.AddMinutes(-1) : OriginalDate
        };

        var cut = Render();

        Assert.That(cut.FindAll("form"), Is.Empty);
        Assert.That(cut.Find("[role=alert]").TextContent, Is.Not.Empty);
        Assert.That(events.Updates, Is.Empty);
    }

    [TestCase("#event-title", "")]
    [TestCase("#event-title", "   ")]
    [TestCase("#event-short-description", "")]
    [TestCase("#event-location", "")]
    [TestCase("#event-max-participants", "0")]
    [TestCase("#event-max-participants", "-1")]
    [TestCase("#event-max-participants", "2")]
    [TestCase("#event-max-participants", "1.5")]
    [TestCase("#event-max-participants", "2147483648")]
    [TestCase("#event-date-time", "2000-01-01T18:00")]
    [TestCase("#event-date-time", "")]
    [TestCase("#event-date-time", "invalid")]
    public void InvalidInput_ShowsFieldErrorAndDoesNotSubmit(string selector, string value)
    {
        var cut = Render();
        cut.Find(selector).Change(value);

        cut.Find("form").Submit();

        Assert.That(cut.Find(selector).ParentElement!.QuerySelector(".validation-message"), Is.Not.Null);
        Assert.That(events.Updates, Is.Empty);
        Assert.That(new Uri(navigation.Uri).AbsolutePath, Is.EqualTo($"/events/{EventId}/edit"));
    }

    [Test]
    public void CapacityEqualToParticipantCount_IsAllowedAndLongDescriptionIsOptional()
    {
        var cut = Render();
        cut.Find("#event-max-participants").Change("3");
        cut.Find("#event-long-description").Change("");

        cut.Find("form").Submit();

        Assert.That(events.Updates, Has.Count.EqualTo(1));
        Assert.That(events.Updates[0].Request.MaxParticipants, Is.EqualTo(3));
        Assert.That(events.Updates[0].Request.LongDescription, Is.Empty);
    }

    [Test]
    public void CorrectedCapacity_ClearsValidationAndAllowsSubmission()
    {
        var cut = Render();
        cut.Find("#event-max-participants").Change("2");
        cut.Find("form").Submit();
        Assert.That(events.Updates, Is.Empty);

        cut.Find("#event-max-participants").Change("3");
        cut.Find("form").Submit();

        Assert.That(events.Updates, Has.Count.EqualTo(1));
    }

    [Test]
    public void SuccessfulSubmission_SendsAllEditedFieldsAndNavigatesToDetails()
    {
        var cut = Render();
        Fill(cut);

        cut.Find("form").Submit();

        Assert.That(events.Updates, Has.Count.EqualTo(1));
        var (id, request) = events.Updates.Single();
        Assert.Multiple(() =>
        {
            Assert.That(id, Is.EqualTo(EventId));
            Assert.That(request.Title, Is.EqualTo("Brætspilsaften"));
            Assert.That(request.ShortDescription, Is.EqualTo("Spil sammen"));
            Assert.That(request.LongDescription, Is.EqualTo("Medbring dit yndlingsspil"));
            Assert.That(request.Location, Is.EqualTo("København"));
            Assert.That(request.MaxParticipants, Is.EqualTo(12));
            Assert.That(request.DateTime, Is.EqualTo(UpdatedDate));
            Assert.That(request.DateTime.Kind, Is.EqualTo(DateTimeKind.Unspecified));
            Assert.That(new Uri(navigation.Uri).AbsolutePath, Is.EqualTo($"/events/{EventId}"));
        });
    }

    [Test]
    public void Cancel_DiscardsEnteredChangesWithoutUpdating()
    {
        var cut = Render();
        Fill(cut);

        cut.FindAll("button[type=button]").Single(button => button.TextContent.Contains("Annuller")).Click();

        Assert.That(events.Updates, Is.Empty);
        Assert.That(new Uri(navigation.Uri).AbsolutePath, Is.EqualTo($"/events/{EventId}"));
        Assert.That(events.Details.Title, Is.EqualTo("Fællesspisning"));
    }

    [TestCase(HttpStatusCode.BadRequest, "Kontrollér")]
    [TestCase(HttpStatusCode.Forbidden, "tilladelse")]
    [TestCase(HttpStatusCode.NotFound, "findes ikke")]
    [TestCase(HttpStatusCode.Conflict, "startet")]
    [TestCase(HttpStatusCode.ServiceUnavailable, "utilgængelig")]
    [TestCase(HttpStatusCode.InternalServerError, "Prøv igen")]
    public void FailedSubmission_ShowsSafeDanishErrorRetainsAllValuesAndAllowsRetry(HttpStatusCode status, string message)
    {
        events.UpdateHandler = (_, _) => Task.FromException<EventResponse>(new ApiException("private backend details", status));
        var cut = Render();
        Fill(cut);

        cut.Find("form").Submit();

        Assert.That(cut.Find("[role=alert]").TextContent, Does.Contain(message).And.Not.Contain("private"));
        AssertEnteredValues(cut);
        Assert.That(cut.Find("button[type=submit]").HasAttribute("disabled"), Is.False);
        Assert.That(cut.Find("fieldset").HasAttribute("disabled"), Is.False);
        Assert.That(new Uri(navigation.Uri).AbsolutePath, Is.EqualTo($"/events/{EventId}/edit"));

        events.UpdateHandler = null;
        cut.Find("form").Submit();

        Assert.That(events.Updates, Has.Count.EqualTo(2));
        Assert.That(new Uri(navigation.Uri).AbsolutePath, Is.EqualTo($"/events/{EventId}"));
    }

    [TestCase("network", "forbindelse")]
    [TestCase("timeout", "i tide")]
    [TestCase("unexpected", "uventet fejl")]
    public void SubmissionFailure_RetainsValuesForNetworkTimeoutAndUnexpectedErrors(string failure, string message)
    {
        Exception exception = failure switch
        {
            "network" => new HttpRequestException("private network details"),
            "timeout" => new TaskCanceledException("private timeout details"),
            _ => new InvalidOperationException("private unexpected details")
        };
        events.UpdateHandler = (_, _) => Task.FromException<EventResponse>(exception);
        var cut = Render();
        Fill(cut);

        cut.Find("form").Submit();

        Assert.That(cut.Find("[role=alert]").TextContent, Does.Contain(message).And.Not.Contain("private"));
        AssertEnteredValues(cut);
        Assert.That(cut.Find("fieldset").HasAttribute("disabled"), Is.False);
    }

    [Test]
    public void InitiallyUnauthenticated_RedirectsToLoginWithEditReturnUrlWithoutFetching()
    {
        auth.Authenticated = false;

        var cut = Render();

        Assert.That(navigation.Uri, Does.EndWith("/login?returnUrl=%2Fevents%2F7%2Fedit"));
        Assert.That(events.LoadedIds, Is.Empty);
        Assert.That(events.Updates, Is.Empty);
        Assert.That(cut.FindAll("form"), Is.Empty);
    }

    [Test]
    public void AuthenticationLostBeforeSubmit_RedirectsWithoutUpdating()
    {
        var cut = Render();
        Fill(cut);
        auth.Authenticated = false;

        cut.Find("form").Submit();

        Assert.That(navigation.Uri, Does.EndWith("/login?returnUrl=%2Fevents%2F7%2Fedit"));
        Assert.That(events.Updates, Is.Empty);
    }

    [Test]
    public void UnauthorizedSubmission_RedirectsToLoginWithEditReturnUrl()
    {
        events.UpdateHandler = (_, _) => Task.FromException<EventResponse>(new ApiException("private details", HttpStatusCode.Unauthorized));
        var cut = Render();

        cut.Find("form").Submit();

        Assert.That(navigation.Uri, Does.EndWith("/login?returnUrl=%2Fevents%2F7%2Fedit"));
        Assert.That(events.Updates, Has.Count.EqualTo(1));
    }

    [Test]
    public void UnauthorizedLoad_RedirectsToLoginWithEditReturnUrl()
    {
        events.LoadError = new ApiException("private details", HttpStatusCode.Unauthorized);

        var cut = Render();

        Assert.That(navigation.Uri, Does.EndWith("/login?returnUrl=%2Fevents%2F7%2Fedit"));
        Assert.That(cut.FindAll("form"), Is.Empty);
    }

    [TestCase(HttpStatusCode.BadRequest, "Kontrollér")]
    [TestCase(HttpStatusCode.Forbidden, "tilladelse")]
    [TestCase(HttpStatusCode.NotFound, "findes ikke")]
    [TestCase(HttpStatusCode.Conflict, "startet")]
    [TestCase(HttpStatusCode.ServiceUnavailable, "utilgængelig")]
    [TestCase(HttpStatusCode.InternalServerError, "Prøv igen")]
    public void LoadFailure_ShowsSafeErrorWithoutAnEditableFormAndCanBeRetried(HttpStatusCode status, string message)
    {
        events.LoadError = new ApiException("private backend details", status);
        var cut = Render();

        Assert.That(cut.Find("[role=alert]").TextContent, Does.Contain(message).And.Not.Contain("private"));
        Assert.That(cut.FindAll("form"), Is.Empty);
        Assert.That(events.Updates, Is.Empty);

        events.LoadError = null;
        cut.FindAll("button").Single(button => button.TextContent.Contains("Prøv igen")).Click();

        Assert.That(cut.FindAll("form"), Has.Count.EqualTo(1));
        Assert.That(events.LoadedIds, Has.Count.EqualTo(2));
    }

    [TestCase("network", "forbindelse")]
    [TestCase("timeout", "i tide")]
    [TestCase("unexpected", "uventet fejl")]
    public void LoadFailure_HandlesNetworkTimeoutAndUnexpectedErrors(string failure, string message)
    {
        events.LoadError = failure switch
        {
            "network" => new HttpRequestException("private network details"),
            "timeout" => new TaskCanceledException("private timeout details"),
            _ => new InvalidOperationException("private unexpected details")
        };

        var cut = Render();

        Assert.That(cut.Find("[role=alert]").TextContent, Does.Contain(message).And.Not.Contain("private"));
        Assert.That(cut.FindAll("form"), Is.Empty);
        Assert.That(events.Updates, Is.Empty);
    }

    [Test]
    public async Task PendingSubmission_DisablesFormAndPreventsDuplicateCallbacks()
    {
        var pending = new TaskCompletionSource<EventResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        events.UpdateHandler = (_, _) => pending.Task;
        var cut = Render();
        Fill(cut);

        var submission = cut.Find("form").SubmitAsync();
        cut.WaitForAssertion(() =>
        {
            Assert.That(events.Updates, Has.Count.EqualTo(1));
            Assert.That(cut.Find("fieldset").HasAttribute("disabled"), Is.True);
            Assert.That(cut.Find("button[type=submit]").HasAttribute("disabled"), Is.True);
        });

        var form = cut.FindComponent<EditForm>().Instance;
        await cut.InvokeAsync(() => form.OnValidSubmit.InvokeAsync(form.EditContext));
        cut.FindAll("button[type=button]").Single(button => button.TextContent.Contains("Annuller")).Click();
        Assert.That(events.Updates, Has.Count.EqualTo(1));
        Assert.That(new Uri(navigation.Uri).AbsolutePath, Is.EqualTo($"/events/{EventId}/edit"));

        pending.SetResult(StubEventService.Updated(EventId, events.Updates.Single().Request));
        await submission;

        Assert.That(new Uri(navigation.Uri).AbsolutePath, Is.EqualTo($"/events/{EventId}"));
        Assert.That(events.Updates, Has.Count.EqualTo(1));
    }

    [Test]
    public void AuthenticationProviderFailure_ShowsRetryWithoutLoadingAnEvent()
    {
        auth.Handler = () => throw new InvalidOperationException("private authentication details");

        var cut = Render();

        Assert.That(cut.Find("[role=alert]").TextContent, Does.Contain("uventet fejl").And.Not.Contain("private"));
        Assert.That(cut.FindAll("form"), Is.Empty);
        Assert.That(events.LoadedIds, Is.Empty);
        Assert.That(events.Updates, Is.Empty);

        auth.Handler = null;
        cut.FindAll("button").Single(button => button.TextContent.Contains("Prøv igen")).Click();

        Assert.That(events.LoadedIds, Is.EqualTo(new[] { EventId }));
        Assert.That(cut.FindAll("form"), Has.Count.EqualTo(1));
    }

    [TestCase("authenticated")]
    [TestCase("anonymous")]
    [TestCase("unexpected")]
    [TestCase("unauthorized")]
    public async Task RouteChangesDuringSubmitAuthentication_StaleResultCannotAffectNewEvent(string result)
    {
        var cut = Render();
        Fill(cut);
        var pendingAuth = new TaskCompletionSource<AuthenticationState>(TaskCreationOptions.RunContinuationsAsynchronously);
        auth.Handler = () => pendingAuth.Task;
        var submission = cut.Find("form").SubmitAsync();
        cut.WaitForAssertion(() => Assert.That(cut.Find("fieldset").HasAttribute("disabled"), Is.True));

        auth.Handler = null;
        ShowSecondEvent(cut);

        switch (result)
        {
            case "unexpected":
                pendingAuth.SetException(new InvalidOperationException("private old auth details"));
                break;
            case "unauthorized":
                pendingAuth.SetException(new ApiException("private old auth details", HttpStatusCode.Unauthorized));
                break;
            default:
                pendingAuth.SetResult(StubAuthState.State(result == "authenticated"));
                break;
        }
        await submission;

        AssertSecondEventUnaffected(cut);
        Assert.That(cut.Find("fieldset").HasAttribute("disabled"), Is.False);
        Assert.That(events.Updates, Is.Empty);
    }

    [TestCase("success")]
    [TestCase("conflict")]
    [TestCase("unauthorized")]
    [TestCase("unexpected")]
    public async Task RouteChangesDuringUpdate_StaleCompletionCannotAffectNewPendingSubmission(string result)
    {
        var pendingFirst = new TaskCompletionSource<EventResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pendingSecond = new TaskCompletionSource<EventResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        events.UpdateHandler = (id, _) => id == EventId ? pendingFirst.Task : pendingSecond.Task;
        var cut = Render();
        Fill(cut);
        var firstSubmission = cut.Find("form").SubmitAsync();
        cut.WaitForAssertion(() => Assert.That(events.Updates, Has.Count.EqualTo(1)));

        ShowSecondEvent(cut);
        cut.Find("#event-title").Change("Andet event ændret");
        var secondSubmission = cut.Find("form").SubmitAsync();
        cut.WaitForAssertion(() => Assert.That(events.Updates, Has.Count.EqualTo(2)));

        switch (result)
        {
            case "conflict":
                pendingFirst.SetException(new ApiException("private first event details", HttpStatusCode.Conflict));
                break;
            case "unauthorized":
                pendingFirst.SetException(new ApiException("private first event details", HttpStatusCode.Unauthorized));
                break;
            case "unexpected":
                pendingFirst.SetException(new InvalidOperationException("private first event details"));
                break;
            default:
                pendingFirst.SetResult(StubEventService.Updated(EventId, events.Updates[0].Request));
                break;
        }
        await firstSubmission;

        Assert.That(navigation.Uri, Does.EndWith("/events/8/edit"));
        Assert.That(cut.FindAll("[role=alert]"), Is.Empty);
        Assert.That(cut.Find("#event-title").GetAttribute("value"), Is.EqualTo("Andet event ændret"));
        Assert.That(cut.Find("fieldset").HasAttribute("disabled"), Is.True);
        Assert.That(cut.Find("button[type=submit]").HasAttribute("disabled"), Is.True);
        Assert.That(events.Updates.Select(update => update.Id), Is.EqualTo(new long[] { EventId, 8 }));
        Assert.That(events.Updates[0].Request.Title, Is.EqualTo("Brætspilsaften"));
        Assert.That(events.Updates[1].Request.Title, Is.EqualTo("Andet event ændret"));

        pendingSecond.SetResult(StubEventService.Updated(8, events.Updates[1].Request));
        await secondSubmission;

        Assert.That(navigation.Uri, Does.EndWith("/events/8"));
    }

    [TestCase("success")]
    [TestCase("notfound")]
    [TestCase("unauthorized")]
    public async Task RouteChangesDuringFetch_StaleResponseCannotReplaceNewFormOrRedirect(string result)
    {
        var firstDetails = events.Details;
        var pending = new TaskCompletionSource<EventDetailsResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        events.GetHandler = id => id == EventId ? pending.Task : Task.FromResult(events.Details);
        var cut = Render();
        Assert.That(cut.FindAll("form"), Is.Empty);

        ShowSecondEvent(cut);
        var renderCount = cut.RenderCount;
        switch (result)
        {
            case "notfound":
                pending.SetException(new ApiException("private old event details", HttpStatusCode.NotFound));
                break;
            case "unauthorized":
                pending.SetException(new ApiException("private old event details", HttpStatusCode.Unauthorized));
                break;
            default:
                pending.SetResult(firstDetails);
                break;
        }

        await cut.WaitForStateAsync(() => cut.RenderCount > renderCount);

        AssertSecondEventUnaffected(cut);
        Assert.That(events.LoadedIds, Is.EqualTo(new long[] { EventId, 8 }));
        Assert.That(events.Updates, Is.Empty);
    }

    private void ShowSecondEvent(IRenderedComponent<EditEvent> cut)
    {
        events.Details = events.Details with { Id = 8, Title = "Andet event" };
        navigation.NavigateTo("/events/8/edit");
        cut.Render(parameters => parameters.Add(page => page.Id, 8));
        cut.WaitForAssertion(() =>
            Assert.That(cut.Find("#event-title").GetAttribute("value"), Is.EqualTo("Andet event")));
    }

    private void AssertSecondEventUnaffected(IRenderedComponent<EditEvent> cut)
    {
        Assert.That(navigation.Uri, Does.EndWith("/events/8/edit"));
        Assert.That(cut.Find("#event-title").GetAttribute("value"), Is.EqualTo("Andet event"));
        Assert.That(cut.FindAll("[role=alert]"), Is.Empty);
    }
}
