using System.Globalization;
using System.Net;
using System.Security.Claims;
using DTO.Event;
using DTO.Notification;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using WebApp.Components.Components;
using WebApp.Components.Pages;
using WebApp.Services;

namespace Tests_WebApp.Notifications;

public class NotificationsTests
{
    private BunitContext ctx = null!;
    private StubNotificationService service = null!;
    private StubAuthState auth = null!;
    private NotificationState state = null!;

    private sealed class StubAuthState : AuthenticationStateProvider
    {
        public bool Authenticated { get; set; } = true;

        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(
            new AuthenticationState(new ClaimsPrincipal(Authenticated
                ? new ClaimsIdentity([new Claim("sub", "1")], "test")
                : new ClaimsIdentity())));
    }

    private sealed class StubNotificationService : INotificationService
    {
        public NotificationListResponse Response { get; set; } = new([], 0);
        public int UnreadCount { get; set; }
        public Exception? Error { get; set; }
        public Exception? MarkError { get; set; }
        public List<long> MarkedIds { get; } = [];
        public int ListCalls { get; private set; }
        public int CountCalls { get; private set; }

        public Task<NotificationListResponse> GetMyNotificationsAsync()
        {
            ListCalls++;
            return Error is null ? Task.FromResult(Response) : Task.FromException<NotificationListResponse>(Error);
        }

        public Queue<TaskCompletionSource<UnreadCountResponse>>? PendingCounts { get; set; }

        public Task<UnreadCountResponse> GetUnreadCountAsync()
        {
            CountCalls++;
            if (PendingCounts is not null)
            {
                var pending = new TaskCompletionSource<UnreadCountResponse>();
                PendingCounts.Enqueue(pending);
                return pending.Task;
            }

            return Error is null
                ? Task.FromResult(new UnreadCountResponse(UnreadCount))
                : Task.FromException<UnreadCountResponse>(Error);
        }

        public Task<NotificationResponse> MarkAsReadAsync(long notificationId)
        {
            MarkedIds.Add(notificationId);
            if (MarkError is not null) return Task.FromException<NotificationResponse>(MarkError);

            var item = Response.Notifications.Single(n => n.Id == notificationId);
            return Task.FromResult(item with { IsRead = true });
        }
    }

    [SetUp]
    public void SetUp()
    {
        ctx = new BunitContext();
        service = new StubNotificationService();
        auth = new StubAuthState();
        state = new NotificationState(service, auth);
        ctx.Services.AddSingleton<INotificationService>(service);
        ctx.Services.AddSingleton<AuthenticationStateProvider>(auth);
        ctx.Services.AddSingleton(state);
    }

    [TearDown]
    public void TearDown()
    {
        state.Dispose();
        ctx.Dispose();
    }

    private static NotificationResponse Notification(
        long id,
        DateTime createdAt,
        bool isRead = false,
        NotificationType type = NotificationType.EventCancelled,
        EventStatus status = EventStatus.Cancelled) =>
        new(id, 100 + id, $"Event {id}", status, type, createdAt, isRead);

    [Test]
    public void EmptyList_ShowsEmptyMessage()
    {
        var page = ctx.Render<WebApp.Components.Pages.Notifications>();

        page.WaitForAssertion(() =>
            Assert.That(page.Markup, Does.Contain("Du har ingen opdateringer endnu.")));
    }

    [Test]
    public void List_ShowsNewestFirstWithTitleTextAndStatus()
    {
        var now = DateTime.Now;
        service.Response = new NotificationListResponse(
        [
            Notification(1, now.AddDays(-2), isRead: true,
                type: NotificationType.PromotedFromWaitingList, status: EventStatus.Active),
            Notification(2, now.AddHours(-1))
        ], 1);

        var page = ctx.Render<WebApp.Components.Pages.Notifications>();

        page.WaitForAssertion(() =>
        {
            var items = page.FindAll(".notification-item");
            Assert.That(items, Has.Count.EqualTo(2));
            Assert.That(items[0].TextContent, Does.Contain("Event 2"));
            Assert.That(items[0].TextContent, Does.Contain("Eventet er blevet aflyst."));
            Assert.That(items[0].TextContent, Does.Contain("Aflyst"));
            Assert.That(items[0].ClassList, Does.Contain("is-unread"));
            Assert.That(items[1].TextContent, Does.Contain("rykket fra ventelisten"));
            Assert.That(items[1].ClassList, Does.Contain("is-read"));
            Assert.That(items[1].TextContent, Does.Not.Contain("Aflyst"));
        });
        Assert.That(state.UnreadCount, Is.EqualTo(1));
    }

    [TestCase("2026-12-16T09:43:00", "16. december 2026 kl. 10.43", TestName = "CreatedAt_WinterTime_IsUtcPlusOne")]
    [TestCase("2026-07-16T08:43:00", "16. juli 2026 kl. 10.43", TestName = "CreatedAt_SummerTime_IsUtcPlusTwo")]
    [TestCase("2026-12-31T23:30:00", "1. januar 2027 kl. 00.30", TestName = "CreatedAt_LateEvening_IsShownOnNextDanishDate")]
    [TestCase("2026-03-29T00:59:00", "29. marts 2026 kl. 01.59", TestName = "CreatedAt_JustBeforeSummerTimeStarts")]
    [TestCase("2026-03-29T01:00:00", "29. marts 2026 kl. 03.00", TestName = "CreatedAt_WhenSummerTimeStarts")]
    [TestCase("2026-10-25T00:59:00", "25. oktober 2026 kl. 02.59", TestName = "CreatedAt_JustBeforeSummerTimeEnds")]
    [TestCase("2026-10-25T01:00:00", "25. oktober 2026 kl. 02.00", TestName = "CreatedAt_WhenSummerTimeEnds")]
    public void CreatedAt_IsConvertedFromUtcToDanishTime(string utc, string expected)
    {
        var createdAt = DateTime.Parse(utc, CultureInfo.InvariantCulture);
        service.Response = new NotificationListResponse([Notification(1, createdAt)], 1);

        var page = ctx.Render<WebApp.Components.Pages.Notifications>();

        page.WaitForAssertion(() =>
        {
            Assert.That(page.Find(".notification-time").TextContent.Trim(), Is.EqualTo(expected));
            Assert.That(page.Find(".notification-item").GetAttribute("aria-label"), Does.EndWith(expected));
        });
    }

    [Test]
    public void ClickingUnreadNotification_MarksAsReadAndNavigatesToEvent()
    {
        service.Response = new NotificationListResponse([Notification(5, DateTime.Now)], 1);
        var page = ctx.Render<WebApp.Components.Pages.Notifications>();
        page.WaitForAssertion(() => Assert.That(state.UnreadCount, Is.EqualTo(1)));

        page.Find(".notification-item").Click();

        var navigation = ctx.Services.GetRequiredService<NavigationManager>();
        page.WaitForAssertion(() =>
        {
            Assert.That(service.MarkedIds, Is.EqualTo(new[] { 5L }));
            Assert.That(state.UnreadCount, Is.Zero);
            Assert.That(navigation.Uri, Does.EndWith("/events/105"));
        });
    }

    [Test]
    public void ClickingReadNotification_NavigatesWithoutMarking()
    {
        service.Response = new NotificationListResponse([Notification(5, DateTime.Now, isRead: true)], 0);
        var page = ctx.Render<WebApp.Components.Pages.Notifications>();

        page.WaitForElement(".notification-item").Click();

        var navigation = ctx.Services.GetRequiredService<NavigationManager>();
        Assert.Multiple(() =>
        {
            Assert.That(service.MarkedIds, Is.Empty);
            Assert.That(navigation.Uri, Does.EndWith("/events/105"));
        });
    }

    [Test]
    public void MarkAsReadFailure_StillNavigatesToEvent()
    {
        service.Response = new NotificationListResponse([Notification(5, DateTime.Now)], 1);
        service.MarkError = new HttpRequestException("down");
        var page = ctx.Render<WebApp.Components.Pages.Notifications>();

        page.WaitForElement(".notification-item").Click();

        var navigation = ctx.Services.GetRequiredService<NavigationManager>();
        page.WaitForAssertion(() => Assert.That(navigation.Uri, Does.EndWith("/events/105")));
        Assert.That(state.UnreadCount, Is.EqualTo(1));
    }

    [TestCase(HttpStatusCode.ServiceUnavailable, "Opdateringer er ikke tilgængelige lige nu.")]
    [TestCase(HttpStatusCode.InternalServerError, "Dine opdateringer kunne ikke hentes.")]
    public void ApiError_ShowsMessageAndRetryLoadsAgain(HttpStatusCode status, string expected)
    {
        service.Error = new ApiException("fejl", status);
        var page = ctx.Render<WebApp.Components.Pages.Notifications>();

        page.WaitForAssertion(() => Assert.That(page.Find("[role=alert]").TextContent, Does.Contain(expected)));

        service.Error = null;
        page.Find("button.btn-secondary").Click();

        page.WaitForAssertion(() =>
        {
            Assert.That(service.ListCalls, Is.EqualTo(2));
            Assert.That(page.Markup, Does.Contain("Du har ingen opdateringer endnu."));
        });
    }

    [Test]
    public void ConnectionError_ShowsConnectionMessage()
    {
        service.Error = new HttpRequestException("down");
        var page = ctx.Render<WebApp.Components.Pages.Notifications>();

        page.WaitForAssertion(() =>
            Assert.That(page.Find("[role=alert]").TextContent,
                Does.Contain("Der kunne ikke oprettes forbindelse til serveren.")));
    }

    [Test]
    public void UnauthenticatedUser_IsRedirectedToLogin()
    {
        auth.Authenticated = false;

        ctx.Render<WebApp.Components.Pages.Notifications>();

        var navigation = ctx.Services.GetRequiredService<NavigationManager>();
        Assert.Multiple(() =>
        {
            Assert.That(navigation.Uri, Does.EndWith("/login"));
            Assert.That(service.ListCalls, Is.Zero);
        });
    }

    [Test]
    public void Unauthorized_IsRedirectedToLogin()
    {
        service.Error = new ApiException("expired", HttpStatusCode.Unauthorized);

        ctx.Render<WebApp.Components.Pages.Notifications>();

        var navigation = ctx.Services.GetRequiredService<NavigationManager>();
        Assert.That(navigation.Uri, Does.EndWith("/login"));
    }

    [TestCase(0, null, "Opdateringer, ingen ulæste")]
    [TestCase(1, "1", "Opdateringer, 1 ulæst")]
    [TestCase(4, "4", "Opdateringer, 4 ulæste")]
    [TestCase(12, "9+", "Opdateringer, 12 ulæste")]
    public void Bell_ShowsBadgeOnlyWhenThereAreUnreadNotifications(int count, string? badge, string label)
    {
        state.SetUnreadCount(count);

        var bell = ctx.Render<NotificationBell>();

        var link = bell.Find("a.notification-bell");
        Assert.Multiple(() =>
        {
            Assert.That(link.GetAttribute("href"), Is.EqualTo("/notifications"));
            Assert.That(link.GetAttribute("aria-label"), Is.EqualTo(label));
            var badges = bell.FindAll(".notification-badge");
            if (badge is null)
                Assert.That(badges, Is.Empty);
            else
                Assert.That(badges.Single().TextContent, Is.EqualTo(badge));
        });
    }

    [Test]
    public void Bell_UpdatesWhenStateChanges()
    {
        var bell = ctx.Render<NotificationBell>();
        Assert.That(bell.FindAll(".notification-badge"), Is.Empty);

        state.SetUnreadCount(2);

        bell.WaitForAssertion(() => Assert.That(bell.Find(".notification-badge").TextContent, Is.EqualTo("2")));
    }

    [Test]
    public async Task State_RefreshLoadsCountForAuthenticatedUser()
    {
        service.UnreadCount = 3;

        await state.RefreshAsync();

        Assert.That(state.UnreadCount, Is.EqualTo(3));
    }

    [Test]
    public async Task State_RefreshResetsCountForAnonymousUserWithoutCallingApi()
    {
        state.SetUnreadCount(5);
        auth.Authenticated = false;

        await state.RefreshAsync();

        Assert.Multiple(() =>
        {
            Assert.That(state.UnreadCount, Is.Zero);
            Assert.That(service.CountCalls, Is.Zero);
        });
    }

    [Test]
    public async Task State_RefreshKeepsCountWhenServerFails()
    {
        state.SetUnreadCount(2);
        service.Error = new HttpRequestException("down");

        await state.RefreshAsync();

        Assert.That(state.UnreadCount, Is.EqualTo(2));
    }

    [Test]
    public void State_MarkOneAsReadNeverGoesBelowZero()
    {
        state.MarkOneAsRead();

        Assert.That(state.UnreadCount, Is.Zero);
    }

    [Test]
    public async Task State_OlderRefreshResponseDoesNotOverwriteNewerOne()
    {
        service.PendingCounts = new Queue<TaskCompletionSource<UnreadCountResponse>>();

        var first = state.RefreshAsync();
        var second = state.RefreshAsync();
        var firstResponse = service.PendingCounts.Dequeue();
        var secondResponse = service.PendingCounts.Dequeue();

        secondResponse.SetResult(new UnreadCountResponse(1));
        await second;
        firstResponse.SetResult(new UnreadCountResponse(4));
        await first;

        Assert.That(state.UnreadCount, Is.EqualTo(1));
    }

    [Test]
    public async Task State_ResponseArrivingAfterLogoutResetIsIgnored()
    {
        service.PendingCounts = new Queue<TaskCompletionSource<UnreadCountResponse>>();

        var refresh = state.RefreshAsync();
        state.SetUnreadCount(0);
        service.PendingCounts.Dequeue().SetResult(new UnreadCountResponse(7));
        await refresh;

        Assert.That(state.UnreadCount, Is.Zero);
    }

    [Test]
    public async Task State_ResponseStartedBeforeMarkAsReadDoesNotRestoreOldCount()
    {
        state.SetUnreadCount(3);
        service.PendingCounts = new Queue<TaskCompletionSource<UnreadCountResponse>>();

        var refresh = state.RefreshAsync();
        state.MarkOneAsRead();
        service.PendingCounts.Dequeue().SetResult(new UnreadCountResponse(3));
        await refresh;

        Assert.That(state.UnreadCount, Is.EqualTo(2));
    }
}
