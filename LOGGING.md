# Logging Guidelines

## Purpose

Logging provides insight into application behaviour, supports troubleshooting and helps identify operational and security-related issues.

These guidelines apply to all services in the system.

## Log Levels

Log levels should be determined by the significance of an occurrence, whether it is expected and its impact on the system.

| Level | Description | Examples |
|---|---|---|
| TRACE | Highly detailed internal execution information. | Method execution, detailed processing steps. |
| DEBUG | Information primarily useful during development and troubleshooting. | Validation failures, invalid input, internal state. |
| INFO | Meaningful application events and normal operational behaviour. | Event created, user registered, service started. |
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

## Request Logging

Each incoming request should produce a single request summary containing relevant information, such as:

- Request method or operation.
- Response status.
- Execution duration.
- Correlation or trace ID.

Request logging should be distinguished from business event logging.

HTTP and gRPC status codes can provide an indication of the appropriate log level, but the underlying cause and operational impact should determine the final level.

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

