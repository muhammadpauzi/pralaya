using System.Text.Json;
using System.Text.Json.Serialization;

// Semua tipe di file ini masuk ke namespace Pralaya.Core.Settings.
namespace Pralaya.Core.Settings;

/**
 * Menyimpan dan memuat GameSettings ke/dari file JSON.
 * Kenapa dipisah: dipisah sebagai `static class` dari GameSettings agar model data pengaturan tetap murni (Single Responsibility)
 * dan tidak terikat dengan operasi disk/System.IO.
 * Konteks: dipanggil `SurvivalGame` saat game dibuka (`Load(DefaultPath)`) dan saat pemain menekan APPLY di Settings (`Save(DefaultPath, settings)`).
 * Lokasi bawaan: folder data aplikasi milik pengguna (Linux: ~/.config/Pralaya, Windows: %APPDATA%\Pralaya).
 * Contoh: saat pertama kali game dijalankan dan file belum ada, `Load(DefaultPath)` mengembalikan `new GameSettings()` (1280 x 720, Windowed, 60 FPS).
 */
public static class GameSettingsStore
{
    /**
     * Opsi JSON dibuat sekali: enum ditulis sebagai teks ("Fullscreen") bukan angka agar file mudah dibaca,
     * dan WriteIndented membuat file rapi per baris.
     */
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    // Path bawaan file pengaturan.
    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Pralaya", "settings.json");

    /**
     * Memuat pengaturan dari file. Parameter `path` dikirim dari luar (bukan selalu memakai DefaultPath)
     * agar unit test bisa menguji baca/tulis memakai file sementara tanpa menyentuh konfigurasi asli pemain.
     * Jika file belum ada, rusak, atau tidak bisa dibaca, kembalikan pengaturan bawaan
     * supaya game tetap bisa dibuka. Hasilnya selalu dirapikan dengan Normalize (isi file = input luar).
     */
    public static GameSettings Load(string path)
    {
        if ( !File.Exists(path) )
        {
            return new GameSettings();
        }

        try
        {
            var settings = JsonSerializer.Deserialize<GameSettings>(File.ReadAllText(path), JsonOptions) ?? new GameSettings();
            settings.Normalize();
            return settings;
        }
        // Hanya error yang memang mungkin terjadi saat membaca file JSON; error lain tetap muncul agar bug terlihat.
        catch ( Exception exception ) when ( exception is JsonException or IOException or UnauthorizedAccessException or NotSupportedException )
        {
            return new GameSettings();
        }
    }

    /**
     * Menyimpan pengaturan ke file. Ditulis ke file sementara dulu lalu dipindah menimpa file lama:
     * jika game mati di tengah penulisan, file lama tidak ikut rusak setengah jadi.
     * Mengembalikan false jika gagal (misalnya folder tidak boleh ditulis).
     */
    public static bool Save(string path, GameSettings settings)
    {
        try
        {
            var directory = Path.GetDirectoryName(path);
            if ( !string.IsNullOrEmpty(directory) )
            {
                Directory.CreateDirectory(directory);
            }

            var temporaryPath = path + ".tmp";
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings, JsonOptions));
            File.Move(temporaryPath, path, overwrite: true);
            return true;
        }
        catch ( Exception exception ) when ( exception is IOException or UnauthorizedAccessException )
        {
            return false;
        }
    }
}
