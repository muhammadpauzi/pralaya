// Semua tipe di file ini masuk ke namespace Pralaya.Core.Input.
namespace Pralaya.Core.Input;

/**
 * Satu pasang petunjuk kontrol: deretan label tombol (misalnya W, S, UP, DOWN) diikuti nama aksinya
 * (misalnya "NAVIGATE" atau "SELECT"). Disimpan sebagai `readonly record struct` (value type yang immutable)
 * agar tidak bisa diubah lagi setelah dibuat dan hemat memori saat disimpan di array, lalu digambar oleh ControlHintBar di Engine.
 */
public readonly record struct ControlHint(string[] Keys, string Action);

/**
 * Daftar petunjuk kontrol untuk setiap jenis perangkat (keyboard, Xbox, PlayStation).
 * Kenapa dipisah: dibuat `static class` tersendiri di Core agar seluruh teks/tombol bantuan UI terpusat dan bebas alokasi per frame,
 * terpisah dari logika deteksi perangkat (`InputRouter`) maupun penggambaran (`ControlHintBar`).
 * Konteks: dipanggil oleh `ControlHintBar` di setiap layar Engine (MainMenu, PauseMenu, Inventory, Settings, Radial, HUD)
 * dengan meneruskan `InputDeviceKind` terakhir yang terdeteksi oleh `InputRouter`.
 * Semua daftar dibuat sekali saja saat game mulai agar saat layar digambar berulang kali tiap frame,
 * game tidak perlu memesan memori baru (sehingga tidak patah-patah).
 * Font Sofia Sans Condensed tidak punya simbol panah (↑↓) dan simbol PlayStation (✕), jadi tombolnya ditulis sebagai kata (UP, DOWN, CROSS).
 * Catatan: array yang dikembalikan hanya untuk dibaca dan jangan diubah isinya.
 * Contoh: `ControlHints.MainMenu(InputDeviceKind.PlayStation)` mengembalikan `[LS, D-PAD] NAVIGATE` dan `[CROSS] SELECT`.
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
     * ===== Inventory =====
     * Inventory tidak menghentikan gerak: stik kiri / WASD tetap berjalan, jadi navigasi slot memakai D-pad / tombol panah.
     * Aksi cepat satu tombol (pindah, pakai), aksi lain lewat menu radial (tahan LB / Q).
     */
    private static readonly ControlHint[] KeyboardInventory =
    [
        new(["ARROWS"], "NAVIGATE"),
        new(["ENTER"], "MOVE"),
        new(["F"], "USE"),
        new(["R"], "MOVE ALL"),
        new(["1-0"], "PIN"),
        new(["Q"], "HOLD ACTIONS"),
        new(["E"], "CRAFTING"),
        new(["TAB"], "CLOSE")
    ];

    private static readonly ControlHint[] XboxInventory =
    [
        new(["D-PAD"], "NAVIGATE"),
        new(["A"], "MOVE"),
        new(["X"], "USE"),
        new(["LB"], "HOLD ACTIONS"),
        new(["RB"], "CRAFTING"),
        new(["B"], "CLOSE")
    ];

    private static readonly ControlHint[] PlayStationInventory =
    [
        new(["D-PAD"], "NAVIGATE"),
        new(["CROSS"], "MOVE"),
        new(["SQUARE"], "USE"),
        new(["L1"], "HOLD ACTIONS"),
        new(["R1"], "CRAFTING"),
        new(["CIRCLE"], "CLOSE")
    ];

    public static ControlHint[] Inventory(InputDeviceKind deviceKind) => deviceKind switch
    {
        InputDeviceKind.Xbox => XboxInventory,
        InputDeviceKind.PlayStation => PlayStationInventory,
        _ => KeyboardInventory
    };

    // ===== Crafting (tab kedua layar inventory) =====
    private static readonly ControlHint[] KeyboardCrafting =
    [
        new(["UP", "DOWN"], "SELECT"),
        new(["ENTER"], "CRAFT"),
        new(["E"], "INVENTORY"),
        new(["TAB"], "CLOSE")
    ];

    private static readonly ControlHint[] XboxCrafting =
    [
        new(["D-PAD"], "SELECT"),
        new(["A"], "CRAFT"),
        new(["RB"], "INVENTORY"),
        new(["B"], "CLOSE")
    ];

    private static readonly ControlHint[] PlayStationCrafting =
    [
        new(["D-PAD"], "SELECT"),
        new(["CROSS"], "CRAFT"),
        new(["R1"], "INVENTORY"),
        new(["CIRCLE"], "CLOSE")
    ];

    public static ControlHint[] Crafting(InputDeviceKind deviceKind) => deviceKind switch
    {
        InputDeviceKind.Xbox => XboxCrafting,
        InputDeviceKind.PlayStation => PlayStationCrafting,
        _ => KeyboardCrafting
    };

    /**
     * ===== Menu radial =====
     * Arahkan (stik kanan / mouse / panah), lepas tombol tahan untuk memilih; tombol konfirmasi memilih atau membuka sub-menu.
     */
    private static readonly ControlHint[] KeyboardRadial =
    [
        new(["MOUSE", "LEFT", "RIGHT"], "AIM"),
        new(["ENTER"], "SELECT"),
        new(["RELEASE"], "CHOOSE"),
        new(["ESC"], "BACK")
    ];

    private static readonly ControlHint[] XboxRadial =
    [
        new(["RS"], "AIM"),
        new(["A"], "SELECT"),
        new(["RELEASE LB"], "CHOOSE"),
        new(["B"], "BACK")
    ];

    private static readonly ControlHint[] PlayStationRadial =
    [
        new(["RS"], "AIM"),
        new(["CROSS"], "SELECT"),
        new(["RELEASE L1"], "CHOOSE"),
        new(["CIRCLE"], "BACK")
    ];

    public static ControlHint[] Radial(InputDeviceKind deviceKind) => deviceKind switch
    {
        InputDeviceKind.Xbox => XboxRadial,
        InputDeviceKind.PlayStation => PlayStationRadial,
        _ => KeyboardRadial
    };

    // ===== DevTools (panel developer) ===== Tombol tutup tidak ditulis di sini karena sudah tampil di judul panel.
    private static readonly ControlHint[] KeyboardDevTools =
    [
        new(["UP", "DOWN"], "SELECT"),
        new(["LEFT", "RIGHT"], "ADJUST"),
        new(["ENTER"], "TOGGLE")
    ];

    private static readonly ControlHint[] XboxDevTools =
    [
        new(["D-PAD"], "SELECT / ADJUST"),
        new(["A"], "TOGGLE")
    ];

    private static readonly ControlHint[] PlayStationDevTools =
    [
        new(["D-PAD"], "SELECT / ADJUST"),
        new(["CROSS"], "TOGGLE")
    ];

    public static ControlHint[] DevTools(InputDeviceKind deviceKind) => deviceKind switch
    {
        InputDeviceKind.Xbox => XboxDevTools,
        InputDeviceKind.PlayStation => PlayStationDevTools,
        _ => KeyboardDevTools
    };

    // Petunjuk di atas bar tombol saat ada peti/barang lantai dalam jangkauan.
    private static readonly ControlHint[] KeyboardNearby = [new(["TAB"], "OPEN NEARBY"), new(["E"], "ACTIONS")];
    private static readonly ControlHint[] XboxNearby = [new(["Y"], "OPEN NEARBY"), new(["A"], "ACTIONS")];
    private static readonly ControlHint[] PlayStationNearby = [new(["TRIANGLE"], "OPEN NEARBY"), new(["CROSS"], "ACTIONS")];

    public static ControlHint[] Nearby(InputDeviceKind deviceKind) => deviceKind switch
    {
        InputDeviceKind.Xbox => XboxNearby,
        InputDeviceKind.PlayStation => PlayStationNearby,
        _ => KeyboardNearby
    };

    // Saat pemain mati: satu tombol untuk mulai ulang.
    private static readonly ControlHint[] KeyboardDead = [new(["ENTER"], "RESTART")];
    private static readonly ControlHint[] XboxDead = [new(["A"], "RESTART")];
    private static readonly ControlHint[] PlayStationDead = [new(["CROSS"], "RESTART")];

    public static ControlHint[] Dead(InputDeviceKind deviceKind) => deviceKind switch
    {
        InputDeviceKind.Xbox => XboxDead,
        InputDeviceKind.PlayStation => PlayStationDead,
        _ => KeyboardDead
    };

    /**
     * ===== Settings =====
     * Q/E (bahu gamepad) pindah tab, atas/bawah pilih baris, kiri/kanan ubah nilai, R/X reset kelompok, F/Y apply, Esc/B kembali.
     */
    private static readonly ControlHint[] KeyboardSettings =
    [
        new(["Q", "E"], "TAB"),
        new(["W", "S"], "NAVIGATE"),
        new(["A", "D"], "ADJUST"),
        new(["R"], "RESET"),
        new(["F"], "APPLY"),
        new(["ESC"], "BACK")
    ];

    private static readonly ControlHint[] XboxSettings =
    [
        new(["LB", "RB"], "TAB"),
        new(["D-PAD"], "NAVIGATE / ADJUST"),
        new(["X"], "RESET"),
        new(["Y"], "APPLY"),
        new(["B"], "BACK")
    ];

    private static readonly ControlHint[] PlayStationSettings =
    [
        new(["L1", "R1"], "TAB"),
        new(["D-PAD"], "NAVIGATE / ADJUST"),
        new(["SQUARE"], "RESET"),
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
