using System.Text;

namespace Matek.Core.UI;

/// <summary>
/// Efek glitch ASCII deterministik tanpa alokasi: karakter diacak memakai hash (bukan Random),
/// sehingga hasilnya stabil per seed, bisa di-test, dan aman dipanggil di Draw() setiap frame.
/// </summary>
public static class AsciiGlitch
{
    public const string NoiseGlyphs = "#%&@$*+=?/<>01";
    public const string BlockGlyphs = "░▒▓";

    /// <summary>Hash integer "lowbias32": murah dan sebarannya cukup acak untuk efek visual.</summary>
    public static uint Hash(uint value)
    {
        value ^= value >> 16;
        value *= 0x7feb352d;
        value ^= value >> 15;
        value *= 0x846ca68b;
        value ^= value >> 16;
        return value;
    }

    public static uint Hash(uint first, uint second) => Hash(first ^ Hash(second + 0x9e3779b9));

    /// <summary>Angka pseudo-acak 0..1 dari dua seed.</summary>
    public static float Hash01(uint first, uint second) => (Hash(first, second) & 0xFFFFFF) / 16777216f;

    /// <summary>
    /// Jadwal ledakan glitch: setiap periode ada jendela singkat yang memudar dari 1 ke 0.
    /// Sepertiga periode dilewati agar ritmenya tidak terasa mekanis.
    /// </summary>
    public static float BurstIntensity(float totalSeconds, float periodSeconds = 2.7f, float burstSeconds = 0.22f)
    {
        if (totalSeconds < 0f)
        {
            return 0f;
        }

        int periodIndex = (int)(totalSeconds / periodSeconds);
        float timeInPeriod = totalSeconds - (periodIndex * periodSeconds);
        if (timeInPeriod >= burstSeconds || Hash((uint)periodIndex) % 3 == 0)
        {
            return 0f;
        }

        return 1f - (timeInPeriod / burstSeconds);
    }

    /// <summary>Salin teks sambil mengganti sebagian karakter non-spasi dengan glyph noise.</summary>
    public static void AppendGlitched(StringBuilder output, string source, float amount, uint seed, string glyphs)
    {
        for (int charIndex = 0; charIndex < source.Length; charIndex++)
        {
            char sourceChar = source[charIndex];
            bool isReplaced = sourceChar != ' ' && amount > 0f && Hash01(seed, (uint)charIndex) < amount;
            output.Append(isReplaced ? PickGlyph(glyphs, seed, charIndex) : sourceChar);
        }
    }

    /// <summary>Efek "decode" terminal: karakter terbuka kiri ke kanan, sisanya masih noise.</summary>
    public static void AppendDecoding(StringBuilder output, string source, float progress, uint seed, string glyphs)
    {
        int revealedCount = (int)(Math.Clamp(progress, 0f, 1f) * source.Length);
        for (int charIndex = 0; charIndex < source.Length; charIndex++)
        {
            char sourceChar = source[charIndex];
            bool isRevealed = charIndex < revealedCount || sourceChar == ' ';
            output.Append(isRevealed ? sourceChar : PickGlyph(glyphs, seed, charIndex));
        }
    }

    /// <summary>
    /// Satu baris "hujan" karakter ASCII acak untuk latar terminal. Tiap sel berganti karakter
    /// pada fase waktunya sendiri, jadi latar terasa hidup tanpa berkedip serempak.
    /// </summary>
    public static void AppendNoiseRow(StringBuilder output, int columns, int row, float totalSeconds, float density)
    {
        const float cellPeriodSeconds = 1.6f;
        for (int column = 0; column < columns; column++)
        {
            uint cellSeed = Hash((uint)column, (uint)row);
            float cellPhase = (cellSeed & 0xFFFF) / 65536f * cellPeriodSeconds;
            uint cellBucket = (uint)((totalSeconds + cellPhase) / cellPeriodSeconds);

            bool isFilled = Hash01(cellSeed, cellBucket) < density;
            output.Append(isFilled ? PickGlyph(NoiseGlyphs, cellBucket, (int)cellSeed) : ' ');
        }
    }

    private static char PickGlyph(string glyphs, uint seed, int charIndex) =>
        glyphs[(int)(Hash((uint)charIndex + 7919, seed) % (uint)glyphs.Length)];
}
