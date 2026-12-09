namespace DTO.Event;

public record EventBrowseResponse(
    List<EventBrowseItem> Events,
    int Page,
    int Size,
    long TotalElements,
    int TotalPages
)
{
    public bool HasNext => Page + 1 < TotalPages;
}