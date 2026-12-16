using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Tests_UserServer.Fakes;
using UserAPI.Controller;

namespace Tests_UserServer.Controller;

public class ParticipationControllerTests
{
    public abstract class TestContext
    {
        protected FakeParticipationService participationService = null!;
        protected ParticipationController controller = null!;

        [SetUp]
        public void SetUp()
        {
            participationService = new FakeParticipationService();
            controller = new ParticipationController(participationService);
        }

        protected void AuthenticateUser(long userId)
        {
            var claims = new[]
            {
                new Claim(
                    JwtRegisteredClaimNames.Sub,
                    userId.ToString(CultureInfo.InvariantCulture))
            };

            var identity = new ClaimsIdentity(claims, "Test");

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(identity)
                }
            };
        }
    }

    public class Join
    {
        public abstract class JoinTestContext : TestContext
        {
        }

        [TestFixture]
        public class GivenAuthenticatedUser : JoinTestContext
        {
            [TestCase(1L, 42L)]
            [TestCase(42L, 1L)]
            [TestCase(long.MaxValue, long.MaxValue)]
            public async Task PassesEventIdAndUserIdToService(
                long eventId,
                long userId)
            {
                AuthenticateUser(userId);

                await controller.Join(eventId);

                Assert.Multiple(() =>
                {
                    Assert.That(
                        participationService.LastRequestedEventId,
                        Is.EqualTo(eventId));

                    Assert.That(
                        participationService.LastRequestedUserId,
                        Is.EqualTo(userId));

                    Assert.That(
                        participationService.JoinCalls,
                        Is.EqualTo(1));

                    Assert.That(
                        participationService.CancelCalls,
                        Is.Zero);
                });
            }

            [Test]
            public async Task ReturnsOkWithParticipationResponse()
            {
                AuthenticateUser(42L);

                participationService.Response =
                    new DTO.Participation.ParticipationResponse(
                        1,
                        "WAITING_LIST",
                        3);

                var result = await controller.Join(1L);

                Assert.That(result, Is.TypeOf<OkObjectResult>());

                var response = (OkObjectResult)result;

                Assert.Multiple(() =>
                {
                    Assert.That(
                        response.StatusCode,
                        Is.EqualTo(StatusCodes.Status200OK));

                    Assert.That(
                        response.Value,
                        Is.EqualTo(participationService.Response));
                });
            }
        }

        [TestFixture]
        public class GivenInvalidUserIdentity : JoinTestContext
        {
            [TestCase(0L)]
            [TestCase(-1L)]
            public void RejectsInvalidUserId(long userId)
            {
                AuthenticateUser(userId);

                Assert.ThrowsAsync<UnauthorizedAccessException>(
                    async () => await controller.Join(1L));

                Assert.Multiple(() =>
                {
                    Assert.That(
                        participationService.JoinCalls,
                        Is.Zero);

                    Assert.That(
                        participationService.CancelCalls,
                        Is.Zero);
                });
            }
        }

        [TestFixture]
        public class GivenServiceFailure : JoinTestContext
        {
            [Test]
            public void PropagatesException()
            {
                AuthenticateUser(42L);

                var failure = new InvalidOperationException(
                    "Participation service failure");

                participationService.Failure = failure;

                var exception =
                    Assert.ThrowsAsync<InvalidOperationException>(
                        async () => await controller.Join(1L));

                Assert.That(exception, Is.SameAs(failure));
            }
        }
    }

    public class Cancel
    {
        public abstract class CancelTestContext : TestContext
        {
        }

        [TestFixture]
        public class GivenAuthenticatedUser : CancelTestContext
        {
            [TestCase(1L, 42L)]
            [TestCase(42L, 1L)]
            [TestCase(long.MaxValue, long.MaxValue)]
            public async Task PassesEventIdAndUserIdToService(
                long eventId,
                long userId)
            {
                AuthenticateUser(userId);

                await controller.Cancel(eventId);

                Assert.Multiple(() =>
                {
                    Assert.That(
                        participationService.LastRequestedEventId,
                        Is.EqualTo(eventId));

                    Assert.That(
                        participationService.LastRequestedUserId,
                        Is.EqualTo(userId));

                    Assert.That(
                        participationService.CancelCalls,
                        Is.EqualTo(1));

                    Assert.That(
                        participationService.JoinCalls,
                        Is.Zero);
                });
            }

            [Test]
            public async Task ReturnsOkWithParticipationResponse()
            {
                AuthenticateUser(42L);

                participationService.Response =
                    new DTO.Participation.ParticipationResponse(
                        1,
                        "SIGNED_UP",
                        0);

                var result = await controller.Cancel(1L);

                Assert.That(result, Is.TypeOf<OkObjectResult>());

                var response = (OkObjectResult)result;

                Assert.Multiple(() =>
                {
                    Assert.That(
                        response.StatusCode,
                        Is.EqualTo(StatusCodes.Status200OK));

                    Assert.That(
                        response.Value,
                        Is.EqualTo(participationService.Response));
                });
            }
        }

        [TestFixture]
        public class GivenInvalidUserIdentity : CancelTestContext
        {
            [TestCase(0L)]
            [TestCase(-1L)]
            public void RejectsInvalidUserId(long userId)
            {
                AuthenticateUser(userId);

                Assert.ThrowsAsync<UnauthorizedAccessException>(
                    async () => await controller.Cancel(1L));

                Assert.Multiple(() =>
                {
                    Assert.That(
                        participationService.CancelCalls,
                        Is.Zero);

                    Assert.That(
                        participationService.JoinCalls,
                        Is.Zero);
                });
            }
        }

        [TestFixture]
        public class GivenServiceFailure : CancelTestContext
        {
            [Test]
            public void PropagatesException()
            {
                AuthenticateUser(42L);

                var failure = new InvalidOperationException(
                    "Participation service failure");

                participationService.Failure = failure;

                var exception =
                    Assert.ThrowsAsync<InvalidOperationException>(
                        async () => await controller.Cancel(1L));

                Assert.That(exception, Is.SameAs(failure));
            }
        }
    }
}