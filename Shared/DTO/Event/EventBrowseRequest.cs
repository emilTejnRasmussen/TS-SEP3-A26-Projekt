using System.ComponentModel.DataAnnotations;

namespace DTO.Event;

public record EventBrowseRequest
{
    [Range(0, int.MaxValue)]
    public int Page { get; init; } = 0;

    [Range(1, 100)]
    public int Size { get; init; } = 20;

    [Range(1, int.MaxValue)]
    public int? MaxParticipants { get; init; }

    public DateTime? StartsAfter { get; init; }

    public DateTime? StartsBefore { get; init; }
}