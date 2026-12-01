# Logging Guidelines

## Purpose

Logging provides insight into application behaviour, supports troubleshooting and helps identify operational and security-related issues.

These guidelines apply to all services in the system.

## Log Levels

Log levels should be determined by the significance of an occurrence, whether it is expected and its impact on the system.

| Level | Description | Examples |
|---|---|---|
| TRACE | Highly detailed internal execution information. | Method execution, detailed processing steps. |
| DEBUG | Information primarily useful during development and troubleshooting. | Validation failures, invalid input, the reason a request was rejected (4xx), failed login, internal state. |
| INFO | Meaningful application events and normal operational behaviour. | Event created, user registered, user logged in, service started, request summaries. |
| WARN | Unexpected or potentially problematic situations from which the system can recover. | Retrying a failed connection, unexpected application state. |
| ERROR | An operation failed due to an unexpected system or infrastructure error. | Database failure, unhandled exception, unavailable dependency. |
| CRITICAL | A severe failure that prevents the service from functioning. | Unrecoverable startup failure, missing essential configuration. |


## Choosing a Log Level

When determining the appropriate log level, consider:

1. Is the information only relevant during development? Use DEBUG.
2. Is it a meaningful business or operational event? Use INFO.
3. Is something unexpected happening, but the system can recover? Use WARN.
4. Has an operation failed due to a system error? Use ERROR.
5. Is the service unable to function? Use CRITICAL.

Expected user errors should generally not be logged as warnings or errors.

## Status Codes and Log Levels

The status a request ends with gives the default level. The request summary and the reason for the outcome are logged at different levels:

| Outcome | Request summary | Reason | Stack trace |
|---|---|---|---|
| Success (HTTP 2xx, gRPC `OK`) | INFO | - | No |
| Rejected by the client's input or state (HTTP 4xx, gRPC `INVALID_ARGUMENT`, `NOT_FOUND`, `ALREADY_EXISTS`, `FAILED_PRECONDITION`, `PERMISSION_DENIED`) | INFO | DEBUG | No |
| Failed due to the system (HTTP 5xx, gRPC `INTERNAL`, `UNAVAILABLE`, `DEADLINE_EXCEEDED`, `UNKNOWN`) | ERROR | ERROR | Yes |

Exceptions to the default:

- A rejection that should not be possible when the system works correctly is logged as WARN, for example an authenticated request whose token has no valid user ID.
- Diagnostic endpoints such as OpenAPI or Swagger are logged at DEBUG.

The reason for a rejection is logged once, where it is handled (for example a global exception handler or a gRPC error handler). Exception messages are not logged for rejected requests if they may contain personal information, such as an email address.

## Request Logging

Each incoming request should produce a single request summary containing relevant information, such as:

- Request method or operation.
- Response status.
- Execution duration.
- Correlation or trace ID.

Request logging should be distinguished from business event logging.

HTTP and gRPC status codes can provide an indication of the appropriate log level, but the underlying cause and operational impact should determine the final level.

## Business Events

A business event is a successful action that changes the state of the system and is meaningful to the domain. Business events are logged at INFO.

| Service | Event | Message |
|---|---|---|
| UserServer | User registered | `User {UserId} registered` |
| UserServer | User logged in | `User {UserId} logged in` |
| EventServer | Event created | `Event created successfully. Event ID: {}` |

Guidelines:

- Log the event in the service layer, after the action has succeeded.
- Log the event in the service that owns the data. A service that only forwards the request (for example UserServer forwarding event creation to EventServer) does not log it again.
- Identify entities by ID. Do not include names, emails or other personal information.
- Read operations (get, list, search) are not business events. They are covered by the request summary.

## Logging Practices

### Message Templates

Use parameterized message templates instead of string interpolation or concatenation.

Use meaningful parameter names where supported by the logging framework.

### Avoid Duplicate Logging

Log an occurrence where the most relevant context is available.

Avoid logging and rethrowing the same exception if it will be logged again by an exception handler.

Request summaries and business events may both be logged when they provide distinct information.

### Exception Logging

Include exception objects and stack traces primarily for ERROR and CRITICAL messages.

Expected business and validation exceptions generally do not require stack traces.

### Message Formatting

Log messages should be concise, descriptive and consistent.

Describe what happened using past tense.

Examples:

- Event created successfully.
- User registration rejected.
- Database connection failed.
- Event creation failed due to an unexpected error.

### Sensitive Information

Never log:

- Passwords or credentials.
- Authentication tokens.
- API keys.
- Complete connection strings.
- Complete request or response bodies by default.
- Unnecessary personal information.

Use entity identifiers when necessary and appropriate.

### Correlation and Distributed Tracing

Requests spanning multiple services should share a correlation or trace ID.

The identifier should be propagated across service boundaries, including HTTP and gRPC communication, to enable tracing of distributed operations.

## Configuration

- INFO should be the default logging level.
- DEBUG and TRACE should be enabled when additional diagnostic information is required.
- Logging levels should be configurable without modifying application code.
- Persistent log files should have rotation and retention policies.

## Framework Equivalence

| Java (SLF4J) | .NET (ILogger) |
|---|---|
| TRACE | Trace |
| DEBUG | Debug |
| INFO | Information |
| WARN | Warning |
| ERROR | Error |
| No dedicated level | Critical |

The same logging principles apply regardless of the framework used.

## UserServer: Exceptions

All exceptions in UserServer are handled in `UserAPI/ExceptionHandlers/GlobalExceptionHandler.cs`. It maps each exception to an HTTP status, logs one line in `LogException` and returns `{ "error": "..." }` to the client.

| Exception | Thrown in | HTTP | Level | Log message |
|---|---|---|---|---|
| `InvalidCredentialsException` | `AuthService.LoginAsync` (unknown email or wrong password) | 401 | DEBUG | `Login rejected: invalid credentials` |
| `EmailAlreadyExistsException` | `AuthService.RegisterAsync` | 409 | DEBUG | `Registration rejected: email already in use` |
| `UserNotFoundException` | `UserRepository` (by ID) | 404 | DEBUG | `{Method} {Path} returned 404: user not found` |
| `UnauthorizedAccessException` | `ClaimsPrincipalExtensions.GetUserId()` (missing or invalid `sub` claim) | 401 | WARN | `Authenticated request {Method} {Path} had no valid sub claim` |
| `InvalidCurrentPasswordException` | Not thrown yet | 400 | DEBUG | `Password change rejected for user {UserId}: current password incorrect` |
| `ForbiddenOperationException` | Not thrown yet | 403 | DEBUG | `User {UserId} forbidden from {Method} {Path}` |
| `RpcException`: `INVALID_ARGUMENT` / `NOT_FOUND` / `ALREADY_EXISTS` / `FAILED_PRECONDITION` / `PERMISSION_DENIED` | `EventGrpcClient` (EventServer rejected the call) | 400 / 404 / 409 / 409 / 403 | DEBUG | `EventServer rejected {Method} {Path} for user {UserId}: {GrpcStatus} - {Detail}` |
| `RpcException`: `INTERNAL` / `UNAVAILABLE` / `DEADLINE_EXCEEDED` / `UNAUTHENTICATED` / other | `EventGrpcClient` | 500 / 503 / 504 / 502 / 502 | ERROR | `Request {Method} {Path} failed with HTTP {StatusCode}` + exception |
| Any other exception | - | 500 | ERROR | `Request {Method} {Path} failed with HTTP {StatusCode}` + exception |

`{UserId}` is the caller's ID from the JWT `sub` claim, or empty if the request had no token.

The gRPC status EventServer returns decides the HTTP status and log level in UserServer. The `description` EventServer sets on a 4xx status is shown to the user, so it must be readable and must not contain internal details.

### Adding a new exception

1. Create the exception in `Service/Exceptions` (or `Repository/Exceptions` for data access). The message may be shown to the client, but it is not logged for 4xx, so it may contain the user's own input (for example the email in `EmailAlreadyExistsException`).
2. Map it to an HTTP status in the status switch in `GlobalExceptionHandler`.
3. Add a `case` in `LogException` with its own message: DEBUG for 4xx, ERROR for 5xx.
4. If the exception message should be shown to the client, add it to the `errorMessage` switch.

