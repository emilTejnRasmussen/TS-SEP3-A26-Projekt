using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Exceptions;
using Grpc.Core;
using Microsoft.AspNetCore.Diagnostics;
using Repository.Exceptions;
using Services.Exceptions;

namespace UserAPI.ExceptionHandlers;

public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var statusCode = exception switch
        {
            UserNotFoundException => StatusCodes.Status404NotFound,
            EmailAlreadyExistsException => StatusCodes.Status409Conflict,
            InvalidCredentialsException => StatusCodes.Status401Unauthorized,
            UnauthorizedAccessException => StatusCodes.Status401Unauthorized,
            InvalidCurrentPasswordException => StatusCodes.Status400BadRequest,
            ForbiddenOperationException => StatusCodes.Status403Forbidden,
            
            RpcException rpc => rpc.StatusCode switch
            {
                StatusCode.InvalidArgument => StatusCodes.Status400BadRequest,
                StatusCode.NotFound => StatusCodes.Status404NotFound,
                StatusCode.AlreadyExists => StatusCodes.Status409Conflict,
                StatusCode.FailedPrecondition => StatusCodes.Status409Conflict,
                StatusCode.PermissionDenied => StatusCodes.Status403Forbidden,
                StatusCode.Unauthenticated => StatusCodes.Status502BadGateway,
                StatusCode.Internal => StatusCodes.Status500InternalServerError,
                StatusCode.Unavailable => StatusCodes.Status503ServiceUnavailable,
                StatusCode.DeadlineExceeded => StatusCodes.Status504GatewayTimeout,
                _ => StatusCodes.Status502BadGateway
            },

            _ => StatusCodes.Status500InternalServerError
        };
        LogException(httpContext, exception, statusCode);

        httpContext.Response.StatusCode = statusCode;

        var errorMessage = exception switch
        {
            RpcException rpc when rpc.StatusCode is
                    StatusCode.InvalidArgument or
                    StatusCode.NotFound or
                    StatusCode.AlreadyExists or
                    StatusCode.FailedPrecondition
                => string.IsNullOrWhiteSpace(rpc.Status.Detail)
                    ? "The event request could not be processed."
                    : rpc.Status.Detail,

            RpcException rpc when rpc.StatusCode == StatusCode.Internal
                => "An unexpected error occurred on the event server",
            RpcException => "An error occurred while communicating with the event server",

            UnauthorizedAccessException => "Invalid user identity. Please log in again.",
            UserNotFoundException or
                EmailAlreadyExistsException or
                InvalidCredentialsException or
                InvalidCurrentPasswordException or
                ForbiddenOperationException => exception.Message,

            _ => "An unexpected error occurred"
        };

        await httpContext.Response.WriteAsJsonAsync(
            new
            {
                error = errorMessage
            },
            cancellationToken
        );

        return true;
    }

    // 4xx are expected client errors -> Debug (the request log line already shows the status at Information).
    // 5xx are server failures -> Error with the exception.
    // Never log exception.Message for 4xx: some messages contain the user's email.
    private void LogException(HttpContext httpContext, Exception exception, int statusCode)
    {
        var method = httpContext.Request.Method;
        var path = httpContext.Request.Path;
        var callerId = httpContext.User.FindFirstValue(JwtRegisteredClaimNames.Sub);

        switch (exception)
        {
            case InvalidCredentialsException:
                logger.LogDebug("Login rejected: invalid credentials");
                break;

            case EmailAlreadyExistsException:
                logger.LogDebug("Registration rejected: email already in use");
                break;

            case UserNotFoundException:
                logger.LogDebug("{Method} {Path} returned 404: user not found", method, path);
                break;

            case UnauthorizedAccessException:
                logger.LogWarning("Authenticated request {Method} {Path} had no valid sub claim", method, path);
                break;

            case InvalidCurrentPasswordException:
                logger.LogDebug("Password change rejected for user {UserId}: current password incorrect",
                    callerId);
                break;

            case ForbiddenOperationException:
                logger.LogDebug("User {UserId} forbidden from {Method} {Path}", callerId, method, path);
                break;

            case RpcException rpc when statusCode < StatusCodes.Status500InternalServerError:
                logger.LogDebug("EventServer rejected {Method} {Path} for user {UserId}: {GrpcStatus} - {Detail}",
                    method, path, callerId, rpc.StatusCode, rpc.Status.Detail);
                break;

            default:
                logger.LogError(exception, "Request {Method} {Path} failed with HTTP {StatusCode}",
                    method, path, statusCode);
                break;
        }
    }
}
