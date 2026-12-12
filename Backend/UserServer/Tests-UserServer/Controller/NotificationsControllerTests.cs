using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using DTO.Event;
using DTO.Notification;
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Tests_UserServer.Fakes;
using UserAPI.Controller;

namespace Tests_UserServer.Controller;

[TestFixture]
public class NotificationsControllerTests
{
    private const long UserId = 42;

    private FakeNotificationService service = null!;
    private NotificationsController controller = null!;

    [SetUp]
    public void SetUp()
    {
        service = new FakeNotificationService();
        controller = new NotificationsController(service);
        Authenticate(UserId);
    }

    [Test]
    public void Controller_RequiresAuthentication()
    {
        var attribute = typeof(NotificationsController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true);

        Assert.That(attribute, Is.Not.Empty);
    }

    [Test]
    public async Task GetMine_UsesAuthenticatedUserAndReturnsList()
    {
        var notification = new NotificationResponse(
            1, 7, "Brætspilsaften", EventStatus.Cancelled,
            NotificationType.EventCancelled, new DateTime(2026, 12, 12), false);
        service.ListResponse = new NotificationListResponse([notification], 1);

        var result = await controller.GetMine();

        var ok = result as OkObjectResult;
        Assert.Multiple(() =>
        {
            Assert.That(service.LastUserId, Is.EqualTo(UserId));
            Assert.That(ok, Is.Not.Null);
            Assert.That(ok!.Value, Is.SameAs(service.ListResponse));
        });
    }

    [Test]
    public async Task GetMine_ReturnsEmptyListWhenUserHasNoNotifications()
    {
        var result = await controller.GetMine();

        var value = (result as OkObjectResult)?.Value as NotificationListResponse;
        Assert.That(value?.Notifications, Is.Empty);
    }

    [Test]
    public async Task GetUnreadCount_ReturnsCountForAuthenticatedUser()
    {
        service.CountResponse = new UnreadCountResponse(3);

        var result = await controller.GetUnreadCount();

        var value = (result as OkObjectResult)?.Value as UnreadCountResponse;
        Assert.Multiple(() =>
        {
            Assert.That(service.LastUserId, Is.EqualTo(UserId));
            Assert.That(value?.UnreadCount, Is.EqualTo(3));
        });
    }

    [Test]
    public async Task MarkAsRead_PassesNotificationIdAndUserId()
    {
        var result = await controller.MarkAsRead(5);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.InstanceOf<OkObjectResult>());
            Assert.That(service.LastNotificationId, Is.EqualTo(5));
            Assert.That(service.LastUserId, Is.EqualTo(UserId));
        });
    }

    [TestCase(0L)]
    [TestCase(-1L)]
    public async Task MarkAsRead_RejectsNonPositiveId(long notificationId)
    {
        var result = await controller.MarkAsRead(notificationId);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.InstanceOf<BadRequestObjectResult>());
            Assert.That(service.LastNotificationId, Is.Null);
        });
    }

    [Test]
    public void MarkAsRead_PropagatesNotFoundFromEventServer()
    {
        service.Failure = new RpcException(new Status(StatusCode.NotFound, "Notification not found"));

        var exception = Assert.ThrowsAsync<RpcException>(() => controller.MarkAsRead(5));

        Assert.That(exception!.StatusCode, Is.EqualTo(StatusCode.NotFound));
    }

    [Test]
    public void GetMine_RejectsMissingUserIdentity()
    {
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity()) }
        };

        Assert.ThrowsAsync<UnauthorizedAccessException>(() => controller.GetMine());
    }

    private void Authenticate(long userId)
    {
        var identity = new ClaimsIdentity(
            [new Claim(JwtRegisteredClaimNames.Sub, userId.ToString(CultureInfo.InvariantCulture))],
            "Test");

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };
    }
}
