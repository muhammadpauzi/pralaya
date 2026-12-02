using System.Text;
using Matek.Core.UI;

namespace Matek.Core.Tests;

public sealed class AsciiGlitchTests
{
    private const string Source = "START NEW GAME";

    [Fact]
    public void AppendGlitched_ZeroAmountKeepsTextAndFullAmountReplacesOnlyNonSpaces()
    {
        // Arrange
        var untouched = new StringBuilder();
        var scrambled = new StringBuilder();

        // Act
        AsciiGlitch.AppendGlitched(untouched, Source, 0f, 42, AsciiGlitch.NoiseGlyphs);
        AsciiGlitch.AppendGlitched(scrambled, Source, 1f, 42, AsciiGlitch.NoiseGlyphs);

        // Assert
        Assert.Equal(Source, untouched.ToString());
        Assert.Equal(Source.Length, scrambled.Length);
        for (int charIndex = 0; charIndex < Source.Length; charIndex++)
        {
            if (Source[charIndex] == ' ')
            {
                Assert.Equal(' ', scrambled[charIndex]);
            }
            else
            {
                Assert.Contains(scrambled[charIndex], AsciiGlitch.NoiseGlyphs);
            }
        }
    }

    [Fact]
    public void AppendDecoding_RevealsLeftToRightAndCompletesAtFullProgress()
    {
        // Arrange
        var halfway = new StringBuilder();
        var complete = new StringBuilder();

        // Act
        AsciiGlitch.AppendDecoding(halfway, Source, 0.5f, 7, AsciiGlitch.NoiseGlyphs);
        AsciiGlitch.AppendDecoding(complete, Source, 1f, 7, AsciiGlitch.NoiseGlyphs);

        // Assert
        Assert.Equal(Source[..7], halfway.ToString()[..7]);
        Assert.Equal(Source, complete.ToString());
    }

    [Fact]
    public void AppendNoiseRow_HasRequestedWidthAndRespectsDensityBounds()
    {
        // Arrange
        var emptyRow = new StringBuilder();
        var fullRow = new StringBuilder();

        // Act
        AsciiGlitch.AppendNoiseRow(emptyRow, 80, 3, 12.5f, 0f);
        AsciiGlitch.AppendNoiseRow(fullRow, 80, 3, 12.5f, 1f);

        // Assert
        Assert.Equal(new string(' ', 80), emptyRow.ToString());
        Assert.Equal(80, fullRow.Length);
        Assert.All(fullRow.ToString(), glyph => Assert.Contains(glyph, AsciiGlitch.NoiseGlyphs));
    }

    [Fact]
    public void BurstIntensity_IsZeroOutsideBurstWindowAndBoundedInside()
    {
        for (float seconds = 0f; seconds < 60f; seconds += 0.01f)
        {
            float intensity = AsciiGlitch.BurstIntensity(seconds);
            float timeInPeriod = seconds % 2.7f;

            Assert.InRange(intensity, 0f, 1f);
            // Batas periode diberi toleransi karena pembulatan float pada operator % vs pembagian
            if (timeInPeriod > 0.23f && timeInPeriod < 2.65f)
            {
                Assert.Equal(0f, intensity);
            }
        }
    }
}
