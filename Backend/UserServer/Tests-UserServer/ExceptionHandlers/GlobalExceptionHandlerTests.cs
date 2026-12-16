using System.Text.Json;
using DTO;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Services.Exceptions;
using UserAPI.ExceptionHandlers;
using Grpc.Core;

namespace Tests_UserServer.ExceptionHandlers;

public class GlobalExceptionHandlerTests
{
    public abstract class TestContext
    {
        protected GlobalExceptionHandler handler = null!;
        protected DefaultHttpContext context = null!;

        [SetUp]
        public void SetUp()
        {
            handler = new GlobalExceptionHandler(
                NullLogger<GlobalExceptionHandler>.Instance);

            context = new DefaultHttpContext();
            context.Request.Method = HttpMethods.Post;
            context.Request.Path = "/api/v1/auth/login";
            context.Response.Body = new MemoryStream();
        }

        [TearDown]
        public void TearDown()
        {
            context.Response.Body.Dispose();
        }

        protected async Task<bool> HandleAsync(Exception exception)
        {
            return await handler.TryHandleAsync(
                context,
                exception,
                CancellationToken.None);
        }

        protected async Task<string> ReadResponseBodyAsync()
        {
            context.Response.Body.Position = 0;

            using var reader = new StreamReader(
                context.Response.Body,
                leaveOpen: true);

            return await reader.ReadToEndAsync();
        }
    }

    [TestFixture]
    public class GivenInvalidCredentials : TestContext
    {
        [Test]
        public async Task HandlesException()
        {
            var result = await HandleAsync(
                new InvalidCredentialsException());

            Assert.That(result, Is.True);
        }

        [Test]
        public async Task ReturnsUnauthorized()
        {
            await HandleAsync(new InvalidCredentialsException());

            Assert.That(
                context.Response.StatusCode,
                Is.EqualTo(StatusCodes.Status401Unauthorized));
        }

        [Test]
        public async Task ReturnsGenericErrorMessage()
        {
            await HandleAsync(new InvalidCredentialsException());

            using var json = JsonDocument.Parse(await ReadResponseBodyAsync());

            Assert.That(
                json.RootElement.GetProperty("message").GetString(),
                Is.EqualTo("Invalid username or password"));
        }

        [Test]
        public async Task ReturnsErrorCode()
        {
            await HandleAsync(new InvalidCredentialsException());

            using var json = JsonDocument.Parse(await ReadResponseBodyAsync());

            Assert.That(
                json.RootElement.GetProperty("code").GetString(),
                Is.EqualTo(ErrorCodes.InvalidCredentials));
        }

        [Test]
        public async Task ReturnsJsonResponse()
        {
            await HandleAsync(new InvalidCredentialsException());

            Assert.That(
                context.Response.ContentType,
                Does.StartWith("application/json"));
        }

        [Test]
        public async Task DoesNotReturnToken()
        {
            await HandleAsync(new InvalidCredentialsException());

            var body = await ReadResponseBodyAsync();

            using var json = JsonDocument.Parse(body);

            Assert.That(
                json.RootElement.TryGetProperty("token", out _),
                Is.False);
        }
    }

    [TestFixture]
    public class GivenUnexpectedException : TestContext
    {
        [Test]
        public async Task ReturnsInternalServerError()
        {
            await HandleAsync(
                new InvalidOperationException("Internal failure"));

            Assert.That(
                context.Response.StatusCode,
                Is.EqualTo(
                    StatusCodes.Status500InternalServerError));
        }

        [Test]
        public async Task DoesNotExposeInternalExceptionMessage()
        {
            const string internalMessage =
                "Sensitive internal implementation details";

            await HandleAsync(
                new InvalidOperationException(internalMessage));

            var body = await ReadResponseBodyAsync();

            using var json = JsonDocument.Parse(body);

            Assert.Multiple(() =>
            {
                Assert.That(
                    body,
                    Does.Not.Contain(internalMessage));

                Assert.That(
                    json.RootElement.GetProperty("message").GetString(),
                    Is.EqualTo("An unexpected error occurred"));

                Assert.That(
                    json.RootElement.GetProperty("code").GetString(),
                    Is.EqualTo(ErrorCodes.UnexpectedError));
            });
        }
    }

    [TestFixture]
    public class GivenEventServerFailure : TestContext
    {
        [TestCase(StatusCode.Unavailable, ErrorCodes.ServerUnavailable)]
        [TestCase(StatusCode.DeadlineExceeded, ErrorCodes.ServerTimeout)]
        [TestCase(StatusCode.NotFound, ErrorCodes.EventNotFound)]
        [TestCase(StatusCode.InvalidArgument, ErrorCodes.EventInvalid)]
        [TestCase(StatusCode.FailedPrecondition, ErrorCodes.EventConflict)]
        [TestCase(StatusCode.PermissionDenied, ErrorCodes.Forbidden)]
        [TestCase(StatusCode.Internal, ErrorCodes.ServerError)]
        public async Task ReturnsCodeFromGrpcStatus(StatusCode grpcStatus, string expectedCode)
        {
            await HandleAsync(new RpcException(new Status(grpcStatus, "EventServer failure")));

            using var json = JsonDocument.Parse(await ReadResponseBodyAsync());

            Assert.That(json.RootElement.GetProperty("code").GetString(), Is.EqualTo(expectedCode));
        }

        [Test]
        public async Task PrefersCodeFromEventServerTrailer()
        {
            var trailers = new Metadata { { "error-code", ErrorCodes.EventNotFound } };

            await HandleAsync(new RpcException(new Status(StatusCode.FailedPrecondition, "Event is full"), trailers));

            using var json = JsonDocument.Parse(await ReadResponseBodyAsync());

            Assert.That(json.RootElement.GetProperty("code").GetString(), Is.EqualTo(ErrorCodes.EventNotFound));
        }

        [TestCase(
            StatusCode.Unavailable,
            StatusCodes.Status503ServiceUnavailable)]
        [TestCase(
            StatusCode.InvalidArgument,
            StatusCodes.Status400BadRequest)]
        [TestCase(
            StatusCode.Internal,
            StatusCodes.Status500InternalServerError)]
        public async Task ReturnsExpectedHttpStatus(
            StatusCode grpcStatus,
            int expectedHttpStatus)
        {
            context.Request.Method = HttpMethods.Get;
            context.Request.Path = "/api/v1/events/browse";

            var handled = await HandleAsync(
                new RpcException(
                    new Status(grpcStatus, "EventServer failure")));

            Assert.Multiple(() =>
            {
                Assert.That(handled, Is.True);

                Assert.That(
                    context.Response.StatusCode,
                    Is.EqualTo(expectedHttpStatus));
            });
        }
        
        [Test]
        public async Task DoesNotExposeInternalServerDetails()
        {
            const string internalMessage =
                "Sensitive database failure details";

            await HandleAsync(new RpcException(
                new Status(
                    StatusCode.Internal,
                    internalMessage)));

            var body = await ReadResponseBodyAsync();

            Assert.That(body,
                Does.Not.Contain(internalMessage));
        }
    }
}