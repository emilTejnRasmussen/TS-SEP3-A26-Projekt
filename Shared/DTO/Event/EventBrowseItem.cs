namespace DTO.Event;

public record EventBrowseItem(
    long Id,
    string Title,
    string ShortDescription,
    DateTime DateTime,
    string Location,
    List<HostResponse> Hosts,
    int AvailableSpots,
    EventStatus Status,
    long? PrimaryHostId
)
{
    public bool IsFullyBooked => AvailableSpots <= 0;
}