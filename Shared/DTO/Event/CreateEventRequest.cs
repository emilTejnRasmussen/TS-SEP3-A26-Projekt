using System.ComponentModel.DataAnnotations;

namespace DTO.Event;

// Klasse med set, så Blazor-formularer kan binde direkte til felterne.
// Felterne følger Contracts/proto/event.proto (CreateEventRequest).
public class CreateEventRequest
{
    [Required(ErrorMessage = ErrorCodes.Required)]
    public string Title { get; set; } = "";

    [Required(ErrorMessage = ErrorCodes.Required)]
    public string ShortDescription { get; set; } = "";

    // Tom streng i stedet for null: proto-strenge må ikke være null.
    public string LongDescription { get; set; } = "";

    [Required(ErrorMessage = ErrorCodes.Required)]
    public string Location { get; set; } = "";

    [Range(1, int.MaxValue, ErrorMessage = $"{ErrorCodes.MinValue}|1")]
    public int MaxParticipants { get; set; }

    // Uden tidszone (Kind = Unspecified), fordi Event Serveren læser den som Java LocalDateTime.
    public DateTime DateTime { get; set; }

    public List<long> HostIds { get; set; } = [];
}
