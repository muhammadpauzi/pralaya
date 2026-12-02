// File-scoped namespace: semua tipe di bawah masuk ke Matek.Core.Input.
namespace Matek.Core.Input;

/// <summary>Satu petunjuk kontrol: deretan key-cap (mis. W, S, ↑, ↓) diikuti nama aksinya.</summary>
/// <remarks>
/// <c>readonly record struct</c>: value type immutable kecil; compiler membuat constructor dan properti otomatis.
/// ControlHintBar di layer Engine menggambar setiap elemen <see cref="Keys"/> sebagai kotak tombol, lalu teks <see cref="Action"/>.
/// </remarks>
/// <param name="Keys">Label tombol yang ditampilkan berurutan.</param>
/// <param name="Action">Nama aksi, mis. "NAVIGATE" atau "SELECT".</param>
public readonly record struct ControlHint(string[] Keys, string Action);

/// <summary>
/// Petunjuk kontrol per perangkat sebagai data statis, jadi Draw() tidak mengalokasi.
/// Simbol ↑↓ dan □△○✕ tersedia di TerminalSmallFont.
/// Tambahkan hint layar lain (Pause, Inventory, dst.) di sini dengan pola switch yang sama.
/// </summary>
/// <remarks>
/// Pola "data-driven": isi petunjuk disimpan sebagai tabel, bukan if/else di kode render.
/// Semua array <c>static readonly</c> dibuat sekali saat kelas pertama dipakai; method di bawah hanya
/// mengembalikan referensi ke array yang sudah ada, jadi dipanggil setiap frame pun tetap nol alokasi.
/// Simbol Unicode harus terdaftar di CharacterRegions file .spritefont agar ikut di-bake oleh content pipeline.
/// Catatan: array yang dikembalikan bisa diubah pemanggil; perlakukan sebagai read-only.
/// </remarks>
public static class ControlHints
{
    // ===== Main Menu =====
    // Setiap baris new(...) memanggil constructor ControlHint (target-typed new, tipe disimpulkan dari array).
    // Keyboard: W/S atau panah untuk navigasi, Enter untuk memilih.
    private static readonly ControlHint[] KeyboardMainMenu =
    [
        new(["W", "S", "↑", "↓"], "NAVIGATE"),
        new(["ENTER"], "SELECT")
    ];

    // Xbox: stik kiri (LS) atau D-pad, tombol A untuk memilih.
    private static readonly ControlHint[] XboxMainMenu =
    [
        new(["LS", "↑", "↓"], "NAVIGATE"),
        new(["A"], "SELECT")
    ];

    // PlayStation: sama seperti Xbox, tetapi tombol konfirmasi adalah ✕ (posisi fisik sama dengan A).
    private static readonly ControlHint[] PlayStationMainMenu =
    [
        new(["LS", "↑", "↓"], "NAVIGATE"),
        new(["✕"], "SELECT")
    ];

    /// <summary>Petunjuk kontrol Main Menu untuk perangkat yang diberikan.</summary>
    /// <param name="deviceKind">Perangkat input terakhir yang dipakai pemain.</param>
    /// <returns>Array statis (jangan diubah).</returns>
    public static ControlHint[] MainMenu(InputDeviceKind deviceKind) => deviceKind switch
    {
        // Switch expression: memetakan nilai enum langsung ke array yang sesuai.
        InputDeviceKind.Xbox => XboxMainMenu,
        InputDeviceKind.PlayStation => PlayStationMainMenu,
        // Discard "_" = semua nilai lain (KeyboardMouse atau nilai tak dikenal) jatuh ke keyboard.
        _ => KeyboardMainMenu
    };

    // ===== Pause Menu =====
    // Sama seperti Main Menu, ditambah tombol untuk melanjutkan permainan.
    private static readonly ControlHint[] KeyboardPauseMenu =
    [
        new(["W", "S", "↑", "↓"], "NAVIGATE"),
        new(["ENTER"], "SELECT"),
        new(["ESC"], "RESUME")
    ];

    // Xbox: START menutup menu jeda (tombol yang sama dengan pembukanya).
    private static readonly ControlHint[] XboxPauseMenu =
    [
        new(["LS", "↑", "↓"], "NAVIGATE"),
        new(["A"], "SELECT"),
        new(["START"], "RESUME")
    ];

    // PlayStation: tombol OPTIONS setara dengan START di Xbox.
    private static readonly ControlHint[] PlayStationPauseMenu =
    [
        new(["LS", "↑", "↓"], "NAVIGATE"),
        new(["✕"], "SELECT"),
        new(["OPTIONS"], "RESUME")
    ];

    /// <summary>Petunjuk kontrol menu jeda untuk perangkat yang diberikan.</summary>
    /// <param name="deviceKind">Perangkat input terakhir yang dipakai pemain.</param>
    /// <returns>Array statis (jangan diubah).</returns>
    public static ControlHint[] PauseMenu(InputDeviceKind deviceKind) => deviceKind switch
    {
        InputDeviceKind.Xbox => XboxPauseMenu,
        InputDeviceKind.PlayStation => PlayStationPauseMenu,
        // Default: keyboard/mouse.
        _ => KeyboardPauseMenu
    };

    // ===== Gameplay =====
    // Keyboard: WASD untuk bergerak, Esc untuk membuka menu jeda.
    private static readonly ControlHint[] KeyboardGameplay =
    [
        new(["W", "A", "S", "D"], "MOVE"),
        new(["ESC"], "PAUSE")
    ];

    // Xbox: stik kiri untuk bergerak, START untuk jeda.
    private static readonly ControlHint[] XboxGameplay =
    [
        new(["LS"], "MOVE"),
        new(["START"], "PAUSE")
    ];

    // PlayStation: stik kiri untuk bergerak, OPTIONS untuk jeda.
    private static readonly ControlHint[] PlayStationGameplay =
    [
        new(["LS"], "MOVE"),
        new(["OPTIONS"], "PAUSE")
    ];

    /// <summary>Petunjuk kontrol saat bermain (HUD) untuk perangkat yang diberikan.</summary>
    /// <param name="deviceKind">Perangkat input terakhir yang dipakai pemain.</param>
    /// <returns>Array statis (jangan diubah).</returns>
    public static ControlHint[] Gameplay(InputDeviceKind deviceKind) => deviceKind switch
    {
        InputDeviceKind.Xbox => XboxGameplay,
        InputDeviceKind.PlayStation => PlayStationGameplay,
        // Default: keyboard/mouse.
        _ => KeyboardGameplay
    };
}
