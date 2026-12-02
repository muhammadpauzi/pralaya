// Semua tipe di file ini masuk ke namespace Matek.Core.Input.
namespace Matek.Core.Input;

/**
 * Satu pasang petunjuk kontrol: deretan label tombol (misalnya W, S, UP, DOWN) diikuti nama aksinya
 * (misalnya "NAVIGATE" atau "SELECT"). Disimpan sebagai tipe data ringan yang isinya tidak bisa
 * diubah lagi setelah dibuat, lalu digambar oleh ControlHintBar di bagian Engine.
 */
public readonly record struct ControlHint(string[] Keys, string Action);

/**
 * Daftar petunjuk kontrol untuk setiap jenis perangkat (keyboard, Xbox, PlayStation).
 * Semua daftar dibuat sekali saja saat game mulai agar saat layar digambar berulang kali tiap frame,
 * game tidak perlu memesan memori baru (sehingga tidak patah-patah).
 * Font Sofia Sans Condensed tidak punya simbol panah (↑↓) dan simbol PlayStation (✕), jadi tombolnya ditulis sebagai kata (UP, DOWN, CROSS).
 * Catatan: array yang dikembalikan hanya untuk dibaca dan jangan diubah isinya.
 */
public static class ControlHints
{
    /**
     * ===== Main Menu =====
     * Keyboard: gunakan W/S atau tombol panah untuk pindah pilihan, lalu Enter untuk memilih.
     */
    private static readonly ControlHint[] KeyboardMainMenu =
    [
        new(["W", "S", "UP", "DOWN"], "NAVIGATE"),
        new(["ENTER"], "SELECT")
    ];

    // Xbox: stik kiri (LS) atau D-pad untuk navigasi, tombol A untuk memilih.
    private static readonly ControlHint[] XboxMainMenu =
    [
        new(["LS", "D-PAD"], "NAVIGATE"),
        new(["A"], "SELECT")
    ];

    // PlayStation: sama seperti Xbox, tetapi tombol pilihnya adalah CROSS (tombol silang).
    private static readonly ControlHint[] PlayStationMainMenu =
    [
        new(["LS", "D-PAD"], "NAVIGATE"),
        new(["CROSS"], "SELECT")
    ];

    // Mengambil daftar petunjuk tombol Main Menu sesuai perangkat yang terakhir dipakai pemain.
    public static ControlHint[] MainMenu(InputDeviceKind deviceKind) => deviceKind switch
    {
        // Cocokkan jenis perangkat ke daftar petunjuk yang sesuai.
        InputDeviceKind.Xbox => XboxMainMenu,
        InputDeviceKind.PlayStation => PlayStationMainMenu,
        // Tanda "_" artinya semua perangkat lain (seperti keyboard/mouse) memakai petunjuk keyboard.
        _ => KeyboardMainMenu
    };

    /**
     * ===== Pause Menu =====
     * Sama seperti Main Menu, ditambah tombol untuk melanjutkan permainan.
     */
    private static readonly ControlHint[] KeyboardPauseMenu =
    [
        new(["W", "S", "UP", "DOWN"], "NAVIGATE"),
        new(["ENTER"], "SELECT"),
        new(["ESC"], "RESUME")
    ];

    // Xbox: tombol START menutup menu jeda (tombol yang sama untuk membukanya).
    private static readonly ControlHint[] XboxPauseMenu =
    [
        new(["LS", "D-PAD"], "NAVIGATE"),
        new(["A"], "SELECT"),
        new(["START"], "RESUME")
    ];

    // PlayStation: tombol OPTIONS fungsinya sama dengan START di Xbox.
    private static readonly ControlHint[] PlayStationPauseMenu =
    [
        new(["LS", "D-PAD"], "NAVIGATE"),
        new(["CROSS"], "SELECT"),
        new(["OPTIONS"], "RESUME")
    ];

    // Mengambil daftar petunjuk tombol menu jeda sesuai perangkat yang terakhir dipakai pemain.
    public static ControlHint[] PauseMenu(InputDeviceKind deviceKind) => deviceKind switch
    {
        InputDeviceKind.Xbox => XboxPauseMenu,
        InputDeviceKind.PlayStation => PlayStationPauseMenu,
        // Bawaan: keyboard/mouse.
        _ => KeyboardPauseMenu
    };

    /**
     * ===== Gameplay =====
     * Keyboard: WASD untuk bergerak, Esc untuk membuka menu jeda.
     */
    private static readonly ControlHint[] KeyboardGameplay =
    [
        new(["W", "A", "S", "D"], "MOVE"),
        new(["SCROLL"], "ZOOM"),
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

    // Mengambil daftar petunjuk tombol saat bermain (HUD) sesuai perangkat yang terakhir dipakai pemain.
    public static ControlHint[] Gameplay(InputDeviceKind deviceKind) => deviceKind switch
    {
        InputDeviceKind.Xbox => XboxGameplay,
        InputDeviceKind.PlayStation => PlayStationGameplay,
        // Bawaan: keyboard/mouse.
        _ => KeyboardGameplay
    };

    /**
     * ===== Settings =====
     * Q/E (bahu gamepad) pindah tab, atas/bawah pilih baris, kiri/kanan ubah nilai, F/Y apply, Esc/B kembali.
     */
    private static readonly ControlHint[] KeyboardSettings =
    [
        new(["Q", "E"], "TAB"),
        new(["W", "S"], "NAVIGATE"),
        new(["A", "D"], "ADJUST"),
        new(["F"], "APPLY"),
        new(["ESC"], "BACK")
    ];

    private static readonly ControlHint[] XboxSettings =
    [
        new(["LB", "RB"], "TAB"),
        new(["D-PAD"], "NAVIGATE / ADJUST"),
        new(["Y"], "APPLY"),
        new(["B"], "BACK")
    ];

    private static readonly ControlHint[] PlayStationSettings =
    [
        new(["L1", "R1"], "TAB"),
        new(["D-PAD"], "NAVIGATE / ADJUST"),
        new(["TRIANGLE"], "APPLY"),
        new(["CIRCLE"], "BACK")
    ];

    // Mengambil daftar petunjuk tombol layar Settings sesuai perangkat yang terakhir dipakai pemain.
    public static ControlHint[] Settings(InputDeviceKind deviceKind) => deviceKind switch
    {
        InputDeviceKind.Xbox => XboxSettings,
        InputDeviceKind.PlayStation => PlayStationSettings,
        // Bawaan: keyboard/mouse.
        _ => KeyboardSettings
    };
}
