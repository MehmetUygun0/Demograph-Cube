using DemographCube.Application.DTOs;
using DemographCube.Application.Validators;

namespace DemographCube.Api.Tests.Validators;

public class PromptRequestValidatorTests
{
    private readonly PromptRequestValidator _sut = new();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_FailsWithEmptyMessage_WhenPromptIsBlank(string? prompt)
    {
        var result = _sut.Validate(new PromptRequest { Prompt = prompt! });

        Assert.False(result.IsValid);
        Assert.Equal("Prompt boş olamaz.", result.Errors.First().ErrorMessage);
    }

    [Theory]
    [InlineData("a")]
    [InlineData("abcd")]
    [InlineData("  a b  ")]
    public void Validate_FailsWithLengthMessage_WhenPromptIsTooShort(string prompt)
    {
        var result = _sut.Validate(new PromptRequest { Prompt = prompt });

        Assert.False(result.IsValid);
        Assert.Equal(
            $"Prompt {PromptRequest.MinPromptLength} ile {PromptRequest.MaxPromptLength} karakter arasında olmalıdır.",
            result.Errors.First().ErrorMessage);
    }

    [Fact]
    public void Validate_FailsWithLengthMessage_WhenPromptExceedsMaxLength()
    {
        var prompt = $"bir iki {new string('x', PromptRequest.MaxPromptLength)}";
        var result = _sut.Validate(new PromptRequest { Prompt = prompt });

        Assert.False(result.IsValid);
        Assert.Equal(
            $"Prompt {PromptRequest.MinPromptLength} ile {PromptRequest.MaxPromptLength} karakter arasında olmalıdır.",
            result.Errors.First().ErrorMessage);
    }

    [Theory]
    [InlineData("merhaba")]
    [InlineData("nüfus dağılımı")]
    [InlineData("  ankara   nüfusu  ")]
    public void Validate_FailsWithWordCountMessage_WhenPromptHasFewerThanThreeWords(string prompt)
    {
        var result = _sut.Validate(new PromptRequest { Prompt = prompt });

        Assert.False(result.IsValid);
        Assert.Equal(
            $"Prompt en az {PromptRequest.MinWordCount} kelime olmalıdır.",
            result.Errors.First().ErrorMessage);
    }

    [Theory]
    [InlineData("a b c")]
    [InlineData("Ankara'daki nüfus dağılımı nedir?")]
    public void Validate_Succeeds_WhenPromptHasAtLeastFiveCharsAndThreeWords(string prompt)
    {
        var result = _sut.Validate(new PromptRequest { Prompt = prompt });

        Assert.True(result.IsValid);
    }
}
