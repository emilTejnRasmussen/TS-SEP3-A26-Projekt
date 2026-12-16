using System.ComponentModel.DataAnnotations;

namespace DTO.Auth;

// Klasse med set, så Blazor-formularer kan binde direkte til felterne.
public class RegisterRequest
{
    [Required(ErrorMessage = ErrorCodes.Required)]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = ErrorCodes.Required)]
    [EmailAddress(ErrorMessage = ErrorCodes.InvalidEmail)]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = ErrorCodes.Required)]
    [MinLength(8, ErrorMessage = $"{ErrorCodes.MinLength}|8")]
    public string Password { get; set; } = "";

    public string? Location { get; set; }
}
