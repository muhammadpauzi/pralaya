// Semua tipe di file ini masuk ke namespace Matek.Core.Settings.
namespace Matek.Core.Settings;

// Satu pilihan resolusi (lebar x tinggi dalam pixel) beserta teks yang ditampilkan di menu.
public readonly record struct ResolutionOption(int Width, int Height, string Label);

/**
 * Daftar resolusi yang bisa dipilih di Settings, disesuaikan dengan monitor pemain.
 * Core tidak boleh memakai MonoGame, jadi Engine yang membaca mode layar monitor lalu mengirimkannya lewat SetAvailable
 * saat game dibuka. Sebelum itu (dan di unit test) dipakai daftar umum bawaan.
 * Teks "1920 x 1080" dibuat sekali di SetAvailable, jadi menu tidak membuat string baru tiap frame.
 */
public static class DisplayResolutions
{
    // Batas terkecil yang masuk akal untuk game ini; mode lama seperti 640x480 tidak ditampilkan.
    public const int MinimumWidth = 1024;
    public const int MinimumHeight = 576;

    // Daftar umum yang dipakai jika monitor tidak melaporkan mode apa pun.
    private static readonly (int Width, int Height)[] CommonSizes =
    [
        (1280, 720), (1366, 768), (1600, 900), (1920, 1080), (2560, 1440), (3840, 2160)
    ];

    // Daftar aktif, urut dari kecil ke besar. Bawaan: ukuran umum sampai 1920 x 1080.
    public static ResolutionOption[] Available { get; private set; } = Build(CommonSizes, 1920, 1080);

    /**
     * Mengisi daftar dari mode yang didukung monitor. Hanya ukuran yang muat di layar desktop (<= desktopWidth x desktopHeight)
     * dan tidak terlalu kecil yang dipakai; ukuran desktop selalu ikut. Jika monitor tidak melaporkan apa pun,
     * daftar umum dipakai (tetap dibatasi ukuran desktop). Dipanggil sekali saat game dibuka, bukan tiap frame.
     */
    public static void SetAvailable(IEnumerable<(int Width, int Height)> supportedSizes, int desktopWidth, int desktopHeight)
    {
        var sizes = supportedSizes.ToList();
        if ( sizes.Count == 0 )
        {
            sizes.AddRange(CommonSizes);
        }

        Available = Build(sizes, desktopWidth, desktopHeight);
    }

    /**
     * Nomor urut resolusi yang sama persis dengan width x height, atau yang paling dekat jika tidak ada
     * (misalnya pengaturan lama dari monitor lain). Jarak diukur dari selisih lebar + selisih tinggi.
     */
    public static int IndexOf(int width, int height)
    {
        var bestIndex = 0;
        var bestDistance = int.MaxValue;
        for ( var optionIndex = 0; optionIndex < Available.Length; optionIndex++ )
        {
            var option = Available[optionIndex];
            var distance = Math.Abs(option.Width - width) + Math.Abs(option.Height - height);
            if ( distance < bestDistance )
            {
                bestDistance = distance;
                bestIndex = optionIndex;
            }
        }

        return bestIndex;
    }

    // Menyaring, membuang duplikat, mengurutkan, dan membuat teks label untuk tiap ukuran.
    private static ResolutionOption[] Build(IEnumerable<(int Width, int Height)> sizes, int desktopWidth, int desktopHeight)
    {
        var options = sizes
            .Where(size => size.Width >= MinimumWidth && size.Height >= MinimumHeight)
            .Where(size => size.Width <= desktopWidth && size.Height <= desktopHeight)
            .Append((Width: desktopWidth, Height: desktopHeight))
            .Distinct()
            .OrderBy(size => size.Width)
            .ThenBy(size => size.Height)
            .Select(size => new ResolutionOption(size.Width, size.Height, $"{size.Width} x {size.Height}"))
            .ToArray();
        return options;
    }
}
