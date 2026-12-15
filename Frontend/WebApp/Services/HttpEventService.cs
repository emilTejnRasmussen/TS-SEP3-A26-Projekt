using System.Globalization;
using System.Net.Http.Json;
using DTO.Event;

namespace WebApp.Services;

public class HttpEventService(HttpClient client) : IEventService
{
    public async Task<EventResponse> CreateAsync(CreateEventRequest request)
    {
        var response = await client.PostAsJsonAsync(ApiEndpoints.Events, request);
        await ApiException.ThrowIfFailedAsync(response);
        return (await response.Content.ReadFromJsonAsync<EventResponse>())!;
    }

    public async Task<EventResponse> UpdateAsync(long eventId, UpdateEventRequest request)
    {
        using var response = await client.PutAsJsonAsync(ApiEndpoints.EventById(eventId), request);
        await ApiException.ThrowIfFailedAsync(response);
        return await response.Content.ReadFromJsonAsync<EventResponse>()
               ?? throw new ApiException("Serveren returnerede ikke det opdaterede event.");
    }

    public async Task<EventResponse> CancelAsync(long eventId)
    {
        using var response = await client.PostAsync(ApiEndpoints.CancelEvent(eventId), content: null);
        await ApiException.ThrowIfFailedAsync(response);
        return await response.Content.ReadFromJsonAsync<EventResponse>()
               ?? throw new ApiException("Serveren returnerede ikke det opdaterede event.");
    }

    public async Task<MyEventsResponse> GetMyEventsAsync()
    {
        using var response = await client.GetAsync(ApiEndpoints.MyEvents);
        await ApiException.ThrowIfFailedAsync(response);
        return await response.Content.ReadFromJsonAsync<MyEventsResponse>()
               ?? throw new ApiException("Serveren returnerede ikke en eventoversigt.");
    }

    public async Task<MyEventsResponse> GetJoinedEventsAsync()
    {
        using var response = await client.GetAsync(ApiEndpoints.JoinedEvents);
        await ApiException.ThrowIfFailedAsync(response);
        return await response.Content.ReadFromJsonAsync<MyEventsResponse>()
               ?? throw new ApiException("Serveren returnerede ikke en eventoversigt.");
    }

    public async Task<List<EventOverviewResponse>> GetWaitingListEventsAsync()
    {
        using var response = await client.GetAsync(ApiEndpoints.WaitingListEvents);
        await ApiException.ThrowIfFailedAsync(response);
        return await response.Content.ReadFromJsonAsync<List<EventOverviewResponse>>()
               ?? throw new ApiException("Serveren returnerede ikke en venteliste.");
    }

    public async Task<EventBrowseResponse> BrowseAsync(EventBrowseRequest request)
    {
        using var response = await client.GetAsync(BuildBrowseUrl(request));
        await ApiException.ThrowIfFailedAsync(response);
        return await response.Content.ReadFromJsonAsync<EventBrowseResponse>()
            ?? throw new ApiException("Serveren returnerede ikke en eventoversigt.");
    }

private static string BuildBrowseUrl(EventBrowseRequest request)
{
    var query = new List<string>
    {
        $"page={request.Page}",
        $"size={request.Size}"
    };

    if(request.MaxParticipants is { } max)
    query.Add ($"maxParticipants={max}");

    if(request.StartsAfter is { } after)
    {query.Add($"startsAfter={FormatDate(after)}");
    }

    if(request.StartsBefore is { } before)
    {query.Add($"startsBefore={FormatDate(before)}");
    }

    return $"{ApiEndpoints.BrowseEvents}?{string.Join("&", query)}";
}

private static string FormatDate(DateTime date) =>
    Uri.EscapeDataString(date.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture));

    public async Task<EventDetailsResponse> GetByIdAsync(long id)
    {
        var response = await client.GetAsync(ApiEndpoints.EventById(id));
        await ApiException.ThrowIfFailedAsync(response);

        return await response.Content.ReadFromJsonAsync<EventDetailsResponse>()
            ?? throw new ApiException("Serveren returnerede ikke eventdetaljer.");
    }
}
