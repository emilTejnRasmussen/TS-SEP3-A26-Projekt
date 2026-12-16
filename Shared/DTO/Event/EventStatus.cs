using System.Text.Json.Serialization;

namespace DTO.Event;

[JsonConverter(typeof(JsonStringEnumConverter<EventStatus>))]
public enum EventStatus
{
    Unspecified = 0,
    Active = 1,
    Cancelled = 2
}