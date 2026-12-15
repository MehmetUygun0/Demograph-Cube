using DemographCube.Application.DTOs;
using FluentValidation;

namespace DemographCube.Application.Validators;

public sealed class PromptRequestValidator : AbstractValidator<PromptRequest>
{
    public PromptRequestValidator()
    {
        RuleFor(x => x.Prompt)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Prompt boş olamaz.")
            .Must(prompt => !string.IsNullOrWhiteSpace(prompt))
            .WithMessage("Prompt boş olamaz.")
            .Must(prompt =>
            {
                var length = prompt.Trim().Length;
                return length is >= PromptRequest.MinPromptLength and <= PromptRequest.MaxPromptLength;
            })
            .WithMessage($"Prompt {PromptRequest.MinPromptLength} ile {PromptRequest.MaxPromptLength} karakter arasında olmalıdır.")
            .Must(prompt =>
                prompt.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length >= PromptRequest.MinWordCount)
            .WithMessage($"Prompt en az {PromptRequest.MinWordCount} kelime olmalıdır.");
    }
}
