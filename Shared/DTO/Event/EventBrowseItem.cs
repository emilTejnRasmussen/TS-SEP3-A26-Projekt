namespace DTO.Event;

public record EventBrowseItem(
    long Id,
    string Title,
    string ShortDescription,
    DateTime DateTime,
    string Location,
    string HostName,
    int AvailableSpots
)
{
    public bool IsFullyBooked => AvailableSpots <= 0;
}