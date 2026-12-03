// Semua tipe di file ini masuk ke namespace Pralaya.Core.Settings.
namespace Pralaya.Core.Settings;

/**
 * Pengaman crash grafis berbasis "file penanda" (marker). Dibuat `static class` karena tidak menyimpan state di memori.
 * Kenapa dipisah: dipisah dari GameSettingsStore karena siklus hidup file penanda (arm/disarm) mengikuti stabilitas grafis, bukan penyimpanan JSON.
 * Konteks: dipanggil `SurvivalGame` saat startup (cek `WasLastAttemptUnstable` -> `ResetGraphics()` jika crash) serta sebelum/sesudah apply grafis.
 * Crash di driver/Vulkan adalah crash native (segfault) yang tidak bisa ditangkap try/catch, jadi caranya:
 * 1. Sebelum menerapkan pengaturan grafis (saat game dibuka atau saat APPLY), buat file penanda (`Arm`).
 * 2. Setelah game berjalan stabil beberapa detik, hapus file penanda (`Disarm`).
 * 3. Saat game dibuka, jika file penanda MASIH ada, berarti percobaan terakhir crash sebelum stabil:
 *    pengaturan grafis dikembalikan ke bawaan yang aman sehingga game pasti bisa dibuka lagi.
 * Contoh: `MarkerPathFor("~/.config/Pralaya/settings.json")` menghasilkan `"~/.config/Pralaya/settings.json.launching"`.
 */
public static class LaunchGuard
{
    // Path file penanda, diletakkan di sebelah settings.json. Menerima `settingsPath` dari luar agar mudah dites dengan path sementara.
    public static string MarkerPathFor(string settingsPath) => settingsPath + ".launching";

    // True jika percobaan grafis terakhir tidak sempat dinyatakan stabil (kemungkinan besar crash).
    public static bool WasLastAttemptUnstable(string markerPath) => File.Exists(markerPath);

    // Membuat file penanda. Gagal menulis (folder read-only) diabaikan: pengaman ini hanya tambahan, bukan syarat jalan.
    public static void Arm(string markerPath)
    {
        try
        {
            var directory = Path.GetDirectoryName(markerPath);
            if ( !string.IsNullOrEmpty(directory) )
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(markerPath, DateTime.UtcNow.ToString("O"));
        }
        catch ( Exception exception ) when ( exception is IOException or UnauthorizedAccessException )
        {
        }
    }

    // Menghapus file penanda setelah game terbukti stabil.
    public static void Disarm(string markerPath)
    {
        try
        {
            File.Delete(markerPath);
        }
        catch ( Exception exception ) when ( exception is IOException or UnauthorizedAccessException )
        {
        }
    }
}
