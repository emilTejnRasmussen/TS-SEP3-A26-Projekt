using System.Net;
using System.Text.Json;
using DTO;

namespace WebApp.Services;

public class ApiException(
    string message,
    HttpStatusCode? statusCode = null,
    string? code = null,
    IReadOnlyDictionary<string, string[]>? errors = null) : Exception(message)
{
    public HttpStatusCode? StatusCode { get; } = statusCode;
    public string? Code { get; } = code;
    public IReadOnlyDictionary<string, string[]>? Errors { get; } = errors;

    public static async Task ThrowIfFailedAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode) return;

        var body = await response.Content.ReadAsStringAsync();
        var error = TryParse(body);

        throw new ApiException(
            error?.Message ??
            $"Backend svarede {(int)response.StatusCode} {response.ReasonPhrase}" +
            (string.IsNullOrWhiteSpace(body) ? "" : $": {body}"),
            response.StatusCode,
            error?.Code,
            error?.Errors);
    }

    private static ApiError? TryParse(string body)
    {
        try
        {
            var error = JsonSerializer.Deserialize<ApiError>(body, JsonSerializerOptions.Web);
            return string.IsNullOrWhiteSpace(error?.Code) ? null : error;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
