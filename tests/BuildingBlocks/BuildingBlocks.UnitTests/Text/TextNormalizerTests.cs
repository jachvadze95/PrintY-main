using BuildingBlocks.Domain.Text;

namespace BuildingBlocks.UnitTests.Text;

public sealed class TextNormalizerTests
{
    [Fact]
    public void Text_is_trimmed()
    {
        Assert.Equal("Prusa", TextNormalizer.Normalize("  Prusa \t", 10));
    }

    [Fact]
    public void Text_typed_with_a_combining_accent_becomes_its_precomposed_form()
    {
        Assert.Equal("Caf\u00e9", TextNormalizer.Normalize("Cafe\u0301", 10));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Missing_or_blank_text_is_invalid(string? text)
    {
        Assert.Null(TextNormalizer.Normalize(text, 10));
    }

    [Fact]
    public void Text_that_is_not_valid_Unicode_is_invalid()
    {
        Assert.Null(TextNormalizer.Normalize("Hall \uD800", 10));
    }

    [Fact]
    public void Text_at_its_maximum_length_after_trimming_is_valid()
    {
        Assert.Equal("abcde", TextNormalizer.Normalize(" abcde ", 5));
    }

    [Fact]
    public void Text_over_its_maximum_length_is_invalid()
    {
        Assert.Null(TextNormalizer.Normalize("abcdef", 5));
    }

    [Fact]
    public void The_maximum_length_counts_the_composed_form()
    {
        Assert.Equal("Caf\u00e9", TextNormalizer.Normalize("Cafe\u0301", 4));
    }
}
