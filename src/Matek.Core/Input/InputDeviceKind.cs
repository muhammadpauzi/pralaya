// Semua tipe di file ini masuk ke namespace Matek.Core.Input.
namespace Matek.Core.Input;

/**
 * Jenis perangkat input terakhir yang dipakai pemain, untuk menentukan label tombol yang tampil.
 * Bagian Engine mendeteksi perangkat mana yang terakhir ditekan, lalu layar menampilkan label
 * yang sesuai (misalnya ENTER, A, atau ✕). Diletakkan di Core agar bisa diuji tanpa MonoGame.
 */
public enum InputDeviceKind : byte
{
    // Keyboard dan mouse (nilai 0 menjadi bawaan saat game baru dibuka).
    KeyboardMouse = 0,
    // Controller dengan tata letak tombol Xbox (A, B, X, Y, START).
    Xbox = 1,
    // Controller PlayStation (✕, ○, □, △, OPTIONS).
    PlayStation = 2
}

// Alat bantu untuk menebak jenis perangkat dari nama controller-nya.
public static class InputDeviceClassifier
{
    /**
     * Potongan kata yang menandakan controller PlayStation pada nama perangkat dari sistem
     * (misalnya "PS4 Controller" atau "DualSense Wireless Controller").
     * Dibuat sekali saja agar pengecekan tidak memesan memori baru terus-menerus.
     */
    private static readonly string[] PlayStationNameMarkers =
    [
        // Nama merek umum.
        "PlayStation",
        "Sony",
        // Nama model controller.
        "DualShock",
        "DualSense",
        // Nama generasi konsol.
        "PS3",
        "PS4",
        "PS5"
    ];

    /**
     * Menebak merek controller dari nama perangkatnya. Jika tidak dikenali, dianggap sebagai Xbox
     * karena tata letak tombol Xbox adalah standar bawaan di MonoGame.
     */
    public static InputDeviceKind FromGamePadName(string? displayName)
    {
        /**
         * Tanda tanya pada "string?" artinya nilainya boleh kosong (null).
         * Jika nama perangkat kosong atau tidak diketahui, pakai Xbox sebagai pilihan paling aman.
         */
        if ( string.IsNullOrEmpty(displayName) )
        {
            return InputDeviceKind.Xbox;
        }

        // Periksa setiap kata kunci PlayStation di atas satu per satu.
        foreach ( var marker in PlayStationNameMarkers )
        {
            /**
             * Cocokkan teks tanpa membedakan huruf besar/kecil dan tanpa aturan bahasa tertentu,
             * sehingga lebih cepat dan konsisten untuk nama perangkat teknis.
             */
            if ( displayName.Contains(marker, StringComparison.OrdinalIgnoreCase) )
            {
                return InputDeviceKind.PlayStation;
            }
        }

        // Tidak ada kata kunci yang cocok: anggap controller memakai tata letak Xbox.
        return InputDeviceKind.Xbox;
    }
}
