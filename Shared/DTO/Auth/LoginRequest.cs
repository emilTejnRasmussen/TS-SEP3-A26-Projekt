using System.ComponentModel.DataAnnotations;

namespace DTO.Auth;

// Klasse med set, så Blazor-formularer kan binde direkte til felterne.
public class LoginRequest
{
    [Required(ErrorMessage = ErrorCodes.Required)]
    [EmailAddress(ErrorMessage = ErrorCodes.InvalidEmail)]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = ErrorCodes.Required)]
    public string Password { get; set; } = "";
}
