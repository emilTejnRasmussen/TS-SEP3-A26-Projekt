using System.ComponentModel.DataAnnotations;

namespace DTO.Event;

public class UpdateEventRequest
{
    [Required(ErrorMessage = "Titel er påkrævet")]
    public string Title { get; set; } = "";

    [Required(ErrorMessage = "Kort beskrivelse er påkrævet")]
    public string ShortDescription { get; set; } = "";

    public string LongDescription { get; set; } = "";

    [Required(ErrorMessage = "Placering er påkrævet")]
    public string Location { get; set; } = "";

    [Range(1, int.MaxValue, ErrorMessage = "Max deltagere skal være mindst 1")]
    public int MaxParticipants { get; set; }

    public DateTime DateTime { get; set; }
}