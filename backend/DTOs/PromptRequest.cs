using System.ComponentModel.DataAnnotations;

namespace DemographCube.Api.DTOs;

public sealed record PromptRequest
{
    public const int MinPromptLength = 2;
    public const int MaxPromptLength = 1000;

    [Required(ErrorMessage = "Prompt boş olamaz.")]
    [StringLength(
        MaxPromptLength,
        MinimumLength = MinPromptLength,
        ErrorMessage = "Prompt 2 ile 1000 karakter arasında olmalıdır.")]
    public string Prompt { get; init; } = string.Empty;
}
