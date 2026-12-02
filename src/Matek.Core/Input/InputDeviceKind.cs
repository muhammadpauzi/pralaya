// File-scoped namespace: semua tipe di bawah masuk ke Matek.Core.Input.
namespace Matek.Core.Input;

/// <summary>Jenis perangkat input terakhir yang dipakai pemain, menentukan label petunjuk kontrol.</summary>
/// <remarks>
/// Layer Engine (InputRouter) mendeteksi perangkat mana yang terakhir menekan tombol, lalu UI
/// menampilkan label yang sesuai (ENTER vs A vs ✕). Enum ini ada di Core agar logika pemilihan
/// label bisa di-test tanpa MonoGame.
/// </remarks>
public enum InputDeviceKind : byte
{
    // Keyboard + mouse (nilai 0 = default saat game baru dibuka).
    KeyboardMouse = 0,
    // GamePad layout Xbox/XInput (A, B, X, Y, START).
    Xbox = 1,
    // GamePad PlayStation (✕, ○, □, △, OPTIONS).
    PlayStation = 2
}

/// <summary>
/// Menentukan <see cref="InputDeviceKind"/> dari informasi perangkat. Kelas static tanpa state.
/// </summary>
public static class InputDeviceClassifier
{
    /// <summary>
    /// Potongan kata yang menandakan controller PlayStation di nama perangkat SDL
    /// (mis. "PS4 Controller", "Sony Interactive Entertainment Wireless Controller", "DualSense Wireless Controller").
    /// </summary>
    /// <remarks><c>static readonly</c>: array dibuat sekali, jadi pengecekan tidak mengalokasi.</remarks>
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

    /// <summary>
    /// Tebak merek GamePad dari nama perangkat SDL. Controller generik dianggap Xbox
    /// karena layout XInput adalah standar default MonoGame.
    /// </summary>
    /// <param name="displayName">Nama perangkat (mis. dari <c>GamePad.GetCapabilities(...).DisplayName</c>); boleh null.</param>
    /// <returns><see cref="InputDeviceKind.PlayStation"/> bila nama cocok, selain itu <see cref="InputDeviceKind.Xbox"/>.</returns>
    public static InputDeviceKind FromGamePadName(string? displayName)
    {
        // string? = nullable reference type: compiler mengingatkan kita untuk menangani null.
        // Nama kosong/tidak diketahui: pakai Xbox sebagai default paling aman.
        if (string.IsNullOrEmpty(displayName))
        {
            return InputDeviceKind.Xbox;
        }

        // Cek setiap marker. foreach pada array tidak mengalokasi enumerator (compiler mengubahnya jadi loop for).
        foreach (string marker in PlayStationNameMarkers)
        {
            // OrdinalIgnoreCase: bandingkan per karakter tanpa aturan bahasa/budaya dan tanpa membedakan huruf besar/kecil.
            // Lebih cepat dan konsisten daripada perbandingan berbasis culture untuk teks teknis seperti nama perangkat.
            if (displayName.Contains(marker, StringComparison.OrdinalIgnoreCase))
            {
                return InputDeviceKind.PlayStation;
            }
        }

        // Tidak ada marker yang cocok: anggap controller berlayout Xbox.
        return InputDeviceKind.Xbox;
    }
}
