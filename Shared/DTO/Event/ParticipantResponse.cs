namespace DTO.Event;

public record ParticipantResponse(
    long UserId,
    string Name,
    DateTime SignupTime,
    int? PlaceOnWaitingList
);