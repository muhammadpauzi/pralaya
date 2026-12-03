// Semua tipe di file ini masuk ke namespace Pralaya.Core.Settings.
namespace Pralaya.Core.Settings;

// Satu pilihan resolusi (lebar x tinggi dalam pixel) beserta teks yang ditampilkan di menu.
// `readonly record struct` memastikan data kecil ini immutable dan bebas alokasi heap saat disalin.
public readonly record struct ResolutionOption(int Width, int Height, string Label);

/**
 * Daftar RESOLUTION yang bisa dipilih di Settings, disesuaikan dengan monitor pemain: semua mode monitor sampai
 * seukuran desktop (monitor FHD = sampai 1920 x 1080, tanpa 2K/4K).
 * Kenapa dipisah: dipisah sebagai `static class` dari GameSettings karena daftar mode monitor adalah fakta perangkat keras global,
 * bukan preferensi pemain yang disimpan ke JSON.
 * Konteks: saat game dibuka (`SurvivalGame.Initialize`), Engine membaca mode monitor lalu memanggil `SetAvailable`;
 * `SettingsCatalog` memakainya untuk pilihan RESOLUTION, dan `GameSettingsApplier` memanggil `FitWindow` saat menerapkan mode Windowed.
 * Resolusi ini adalah ukuran gambar dunia 3D; kanvas layar (back buffer) diatur terpisah agar aman dari crash MonoGame DesktopVK (Linux):
 * - layar penuh selalu seukuran desktop, dunia diskalakan ke sana;
 * - jendela yang tidak muat di layar (beserta bingkai dan taskbar) diperkecil lewat FitWindow.
 * Teks "1920 x 1080" dibuat sekali di SetAvailable, jadi menu tidak membuat string baru tiap frame.
 * Contoh: pada desktop 1920 x 1080, `FitWindow(1920, 1080)` memperkecil ukuran jendela menjadi `1742 x 980` agar tidak terpotong taskbar.
 */
public static class DisplayResolutions
{
    // Batas terkecil yang masuk akal untuk game ini; mode lama seperti 640x480 tidak ditampilkan.
    public const int MinimumWidth = 1024;
    public const int MinimumHeight = 576;
    /**
     * Ruang yang disisakan dari ukuran desktop untuk bingkai jendela, title bar, dan taskbar (pixel).
     * Contoh monitor 1920 x 1080: jendela maksimal 1840 x 980, jadi RESOLUTION 1920 x 1080 di mode WINDOWED
     * memakai jendela 1742 x 980 (rasio sama) dan gambar dunianya diperkecil ke sana.
     */
    public const int WindowMarginX = 80;
    public const int WindowMarginY = 100;

    // Daftar umum yang dipakai jika monitor tidak melaporkan mode apa pun.
    private static readonly (int Width, int Height)[] CommonSizes =
    [
        (1280, 720), (1366, 768), (1600, 900), (1920, 1080), (2560, 1440), (3840, 2160)
    ];

    // Ukuran desktop terakhir yang diketahui (bawaan FHD sebelum Engine mengisi), dipakai FitWindow.
    public static int DesktopWidth { get; private set; } = 1920;
    public static int DesktopHeight { get; private set; } = 1080;

    // Daftar aktif, urut dari kecil ke besar. Bawaan: ukuran umum sampai 1920 x 1080.
    public static ResolutionOption[] Available { get; private set; } = Build(CommonSizes, 1920, 1080);

    /**
     * Mengisi daftar dari mode yang didukung monitor: tidak terlalu kecil dan tidak lebih besar dari desktop.
     * Resolusi desktop sendiri selalu ikut (monitor FHD pasti punya 1920 x 1080). Jika monitor tidak melaporkan apa pun,
     * daftar umum dipakai dengan batas yang sama. Dipanggil sekali saat game dibuka, bukan tiap frame.
     */
    public static void SetAvailable(IEnumerable<(int Width, int Height)> supportedSizes, int desktopWidth, int desktopHeight)
    {
        var sizes = supportedSizes.ToList();
        if ( sizes.Count == 0 )
        {
            sizes.AddRange(CommonSizes);
        }

        DesktopWidth = desktopWidth;
        DesktopHeight = desktopHeight;
        Available = Build(sizes, desktopWidth, desktopHeight);
    }

    /**
     * Ukuran jendela untuk resolusi width x height: sama persis jika muat di desktop dikurangi margin, jika tidak
     * diperkecil dengan rasio yang sama sampai muat (jendela lebih besar dari layar membuat DesktopVK crash).
     */
    public static (int Width, int Height) FitWindow(int width, int height)
    {
        var maximumWidth = Math.Max(1, DesktopWidth - WindowMarginX);
        var maximumHeight = Math.Max(1, DesktopHeight - WindowMarginY);
        if ( width <= maximumWidth && height <= maximumHeight )
        {
            return (width, height);
        }

        var scale = Math.Min(maximumWidth / ( float )width, maximumHeight / ( float )height);
        return (Math.Max(1, ( int )( width * scale )), Math.Max(1, ( int )( height * scale )));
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

    // Menyaring (minimal MinimumWidth x MinimumHeight, maksimal desktop), menambah resolusi desktop, membuang duplikat, mengurutkan, dan membuat label.
    private static ResolutionOption[] Build(IEnumerable<(int Width, int Height)> sizes, int desktopWidth, int desktopHeight)
    {
        var fitting = sizes
            .Where(size => size.Width >= MinimumWidth && size.Height >= MinimumHeight)
            .Where(size => size.Width <= desktopWidth && size.Height <= desktopHeight)
            .Append((Width: Math.Max(1, desktopWidth), Height: Math.Max(1, desktopHeight)));

        var options = fitting
            .Distinct()
            .OrderBy(size => size.Width)
            .ThenBy(size => size.Height)
            .Select(size => new ResolutionOption(size.Width, size.Height, $"{size.Width} x {size.Height}"))
            .ToArray();
        return options;
    }
}
