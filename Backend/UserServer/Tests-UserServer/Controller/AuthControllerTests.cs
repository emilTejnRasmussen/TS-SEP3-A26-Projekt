using DTO.Auth;
using Microsoft.AspNetCore.Mvc;
using Services.Exceptions;
using Tests_UserServer.Fakes;
using UserAPI.Controller;

namespace Tests_UserServer.Controller;

public class AuthControllerTests
{
    public class LoginUser
    {
        public abstract class TestContext
        {
            protected FakeAuthService authService = null!;
            protected AuthController controller = null!;
            protected LoginRequest request = null!;

            [SetUp]
            public void SetUp()
            {
                authService = new FakeAuthService();
                controller = new AuthController(authService);

                request = new LoginRequest
                {
                    Email = "anna@example.com",
                    Password = "test-password"
                };
            }
        }

        [TestFixture]
        public class GivenValidCredentials : TestContext
        {
            [Test]
            public async Task ReturnsOk()
            {
                var result = await controller.LoginUser(request);

                Assert.That(result, Is.TypeOf<OkObjectResult>());
            }

            [Test]
            public async Task ReturnsStatusCode200()
            {
                var result =
                    (OkObjectResult)await controller.LoginUser(request);

                Assert.That(result.StatusCode, Is.EqualTo(200));
            }

            [Test]
            public async Task ReturnsAuthResponse()
            {
                var result =
                    (OkObjectResult)await controller.LoginUser(request);

                Assert.That(
                    result.Value,
                    Is.EqualTo(authService.Response));
            }

            [Test]
            public async Task ReturnsToken()
            {
                var result =
                    (OkObjectResult)await controller.LoginUser(request);

                Assert.That(result.Value, Is.TypeOf<AuthResponse>());

                var response = (AuthResponse)result.Value!;

                Assert.That(
                    response.Token,
                    Is.EqualTo(authService.Response.Token));
            }

            [Test]
            public async Task ForwardsRequestToAuthService()
            {
                await controller.LoginUser(request);

                Assert.Multiple(() =>
                {
                    Assert.That(
                        authService.LastLoginRequest,
                        Is.SameAs(request));

                    Assert.That(
                        authService.LoginCalls,
                        Is.EqualTo(1));
                });
            }
        }

        [TestFixture]
        public class GivenInvalidCredentials : TestContext
        {
            [Test]
            public void PropagatesInvalidCredentialsException()
            {
                var failure = new InvalidCredentialsException();

                authService.Failure = failure;

                var exception =
                    Assert.ThrowsAsync<InvalidCredentialsException>(
                        async () => await controller.LoginUser(request));

                Assert.That(exception, Is.SameAs(failure));
            }
        }

        [TestFixture]
        public class GivenUnexpectedServiceFailure : TestContext
        {
            [Test]
            public void PropagatesException()
            {
                var failure =
                    new InvalidOperationException("Unexpected failure");

                authService.Failure = failure;

                var exception =
                    Assert.ThrowsAsync<InvalidOperationException>(
                        async () => await controller.LoginUser(request));

                Assert.That(exception, Is.SameAs(failure));
            }
        }
    }
}