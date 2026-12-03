using Pralaya.Core.UI;

// Semua tipe di file ini masuk ke namespace Pralaya.Core.Settings.
namespace Pralaya.Core.Settings;

// Jenis baris di halaman Settings; menentukan komponen apa yang digambar dan bagaimana input diproses.
public enum SettingsRowKind : byte
{
    // Judul kelompok (mis. "DISPLAY"); tidak bisa dipilih.
    Header = 0,
    // Saklar ON/OFF.
    Toggle = 1,
    // Pilihan berputar "< NILAI >".
    Choice = 2,
    // Penggeser angka (persen).
    Slider = 3,
    // Info tombol kontrol (hanya dibaca, belum bisa diganti).
    Binding = 4
}

// Identitas setiap pengaturan yang bisa diubah. None dipakai oleh baris Header dan Binding.
public enum SettingId : byte
{
    None = 0,
    WindowMode,
    Resolution,
    VSync,
    FrameRateLimit,
    ShowFps,
    MasterVolume,
    MusicVolume,
    EffectsVolume,
    ZoomSensitivity,
    InvertZoom,
    StickDeadzone
}

/**
 * Satu baris di halaman Settings. KeyboardKeys/GamePadKeys hanya diisi untuk baris Binding.
 * CanReset hanya untuk baris Header: kelompok itu punya tombol RESET (kembali ke nilai bawaan).
 * Disimpan sebagai data tetap (`readonly record struct`) dengan parameter opsional agar deklarasi tabel statis
 * di SettingsCatalog tetap ringkas, dan disimpan dalam array static agar tidak ada memori baru per frame.
 */
public readonly record struct SettingsRow(
    SettingsRowKind Kind,
    string Label,
    SettingId Id = SettingId.None,
    string[]? KeyboardKeys = null,
    string[]? GamePadKeys = null,
    bool CanReset = false)
{
    // Header hanya penanda kelompok, jadi dilewati saat navigasi naik/turun.
    public bool IsSelectable => Kind != SettingsRowKind.Header;
}

/**
 * Daftar isi semua tab Settings beserta aturan mengubah nilainya.
 * Kenapa dipisah: dipisah dari GameSettings (data tersimpan) dan SettingsMenuState (posisi kursor/tab aktif)
 * agar skema UI dan aturan mutasi nilai terpusat di satu tempat.
 * Konteks: dibaca oleh `SettingsMenuState` untuk navigasi baris yang valid, dan dipanggil oleh `SettingsScreen` di Engine
 * untuk menggambar baris serta meneruskan input (-1 / +1 atau posisi slider mouse).
 * Semua logika "nilai berikutnya", batas slider, dan teks pilihan ada di sini (Core) supaya bisa diuji tanpa grafis;
 * Engine cukup menggambar baris dan meneruskan arah input (-1 / +1).
 * Contoh: `Adjust(draft, SettingId.WindowMode, +1)` mengubah `Windowed` menjadi `Borderless`; `SetSliderAmount(draft, SettingId.MasterVolume, 0.73f)` membulatkan ke `75`.
 */
public static class SettingsCatalog
{
    // Batas dan langkah slider (persen). Disimpan sebagai const agar dipakai bersama oleh Normalize dan Adjust.
    public const int VolumeStep = 5;
    public const int ZoomSensitivityMin = 50;
    public const int ZoomSensitivityMax = 200;
    public const int ZoomSensitivityStep = 10;
    public const int StickDeadzoneMin = 5;
    public const int StickDeadzoneMax = 50;
    public const int StickDeadzoneStep = 5;

    // Teks pilihan, urutannya sama dengan nilai enum agar bisa diambil langsung dengan indeks (tanpa string baru).
    private static readonly string[] WindowModeLabels = ["WINDOWED", "BORDERLESS", "FULLSCREEN"];
    private static readonly string[] FrameRateLabels = ["30 FPS", "60 FPS", "120 FPS", "144 FPS", "UNLIMITED"];

    public static readonly SettingsRow[] GraphicsRows =
    [
        new(SettingsRowKind.Header, "DISPLAY"),
        new(SettingsRowKind.Choice, "WINDOW MODE", SettingId.WindowMode),
        // Resolusi gambar dunia 3D; di layar penuh diskalakan ke ukuran desktop, UI tetap tajam di ukuran asli layar.
        new(SettingsRowKind.Choice, "RESOLUTION", SettingId.Resolution),
        new(SettingsRowKind.Header, "PERFORMANCE"),
        new(SettingsRowKind.Toggle, "VSYNC", SettingId.VSync),
        new(SettingsRowKind.Choice, "FRAME RATE LIMIT", SettingId.FrameRateLimit),
        new(SettingsRowKind.Toggle, "SHOW FPS", SettingId.ShowFps)
    ];

    public static readonly SettingsRow[] AudioRows =
    [
        new(SettingsRowKind.Header, "VOLUME", CanReset: true),
        new(SettingsRowKind.Slider, "MASTER", SettingId.MasterVolume),
        new(SettingsRowKind.Slider, "MUSIC", SettingId.MusicVolume),
        new(SettingsRowKind.Slider, "EFFECTS", SettingId.EffectsVolume)
    ];

    public static readonly SettingsRow[] ControlsRows =
    [
        new(SettingsRowKind.Header, "CAMERA", CanReset: true),
        new(SettingsRowKind.Slider, "ZOOM SENSITIVITY", SettingId.ZoomSensitivity),
        new(SettingsRowKind.Toggle, "INVERT ZOOM", SettingId.InvertZoom),
        new(SettingsRowKind.Header, "GAMEPAD", CanReset: true),
        new(SettingsRowKind.Slider, "STICK DEADZONE", SettingId.StickDeadzone),
        new(SettingsRowKind.Header, "KEY BINDINGS"),
        new(SettingsRowKind.Binding, "MOVE", KeyboardKeys: ["W", "A", "S", "D"], GamePadKeys: ["LS"]),
        new(SettingsRowKind.Binding, "ZOOM", KeyboardKeys: ["SCROLL"], GamePadKeys: ["-"]),
        new(SettingsRowKind.Binding, "PAUSE", KeyboardKeys: ["ESC"], GamePadKeys: ["START"]),
        new(SettingsRowKind.Binding, "MENU NAVIGATE", KeyboardKeys: ["W", "S", "UP", "DOWN"], GamePadKeys: ["D-PAD"]),
        new(SettingsRowKind.Binding, "MENU SELECT", KeyboardKeys: ["ENTER", "SPACE"], GamePadKeys: ["A"]),
        new(SettingsRowKind.Binding, "MENU BACK", KeyboardKeys: ["ESC"], GamePadKeys: ["B"]),
        new(SettingsRowKind.Binding, "SWITCH TAB", KeyboardKeys: ["Q", "E"], GamePadKeys: ["LB", "RB"]),
        new(SettingsRowKind.Binding, "APPLY SETTINGS", KeyboardKeys: ["F"], GamePadKeys: ["Y"]),
        new(SettingsRowKind.Binding, "RESET GROUP", KeyboardKeys: ["R"], GamePadKeys: ["X"])
    ];

    // Nilai bawaan sebagai pembanding RESET; dibuat sekali dan hanya dibaca.
    private static readonly GameSettings Defaults = new();

    // Mengambil daftar baris untuk tab tertentu.
    public static SettingsRow[] RowsFor(SettingsTab tab) => tab switch
    {
        SettingsTab.Audio => AudioRows,
        SettingsTab.Controls => ControlsRows,
        _ => GraphicsRows
    };

    // Nilai saklar ON/OFF untuk baris Toggle.
    public static bool GetToggle(GameSettings settings, SettingId id) => id switch
    {
        SettingId.VSync => settings.VSync,
        SettingId.ShowFps => settings.ShowFps,
        SettingId.InvertZoom => settings.InvertZoom,
        _ => false
    };

    // Teks nilai untuk baris Choice; diambil dari array tetap sehingga tidak membuat string baru tiap frame.
    public static string GetChoiceText(GameSettings settings, SettingId id) => id switch
    {
        SettingId.WindowMode => WindowModeLabels[( int )settings.WindowMode],
        SettingId.Resolution => settings.Resolution.Label,
        SettingId.FrameRateLimit => FrameRateLabels[( int )settings.FrameRateLimit],
        _ => string.Empty
    };

    // Nilai slider dalam persen (angka yang ditampilkan).
    public static int GetSliderValue(GameSettings settings, SettingId id) => id switch
    {
        SettingId.MasterVolume => settings.MasterVolume,
        SettingId.MusicVolume => settings.MusicVolume,
        SettingId.EffectsVolume => settings.EffectsVolume,
        SettingId.ZoomSensitivity => settings.ZoomSensitivity,
        SettingId.StickDeadzone => settings.StickDeadzone,
        _ => 0
    };

    // Posisi slider 0..1 (kiri..kanan) untuk menggambar isian dan tombol geser.
    public static float GetSliderAmount(GameSettings settings, SettingId id)
    {
        var (minimum, maximum, _) = SliderRange(id);
        return ( GetSliderValue(settings, id) - minimum ) / ( float )( maximum - minimum );
    }

    /**
     * Mengatur slider dari posisi 0..1 (misalnya posisi mouse saat menggeser).
     * Hasil dibulatkan ke kelipatan langkah terdekat agar nilainya rapi (mis. 75, bukan 73).
     * Mengembalikan true jika nilainya benar-benar berubah.
     */
    public static bool SetSliderAmount(GameSettings settings, SettingId id, float amount)
    {
        var (minimum, maximum, step) = SliderRange(id);
        var rawValue = minimum + ( Math.Clamp(amount, 0f, 1f) * ( maximum - minimum ) );
        var snappedValue = minimum + ( ( int )MathF.Round(( rawValue - minimum ) / step) * step );
        return SetSliderValue(settings, id, snappedValue);
    }

    /**
     * Mengubah nilai pengaturan satu langkah ke arah direction (-1 = kiri/kurang, +1 = kanan/tambah).
     * Toggle dibalik (arah tidak penting), Choice berputar dari ujung ke ujung, Slider bertambah/berkurang
     * satu langkah dan dikunci di batasnya. Mengembalikan true jika ada nilai yang berubah.
     */
    public static bool Adjust(GameSettings settings, SettingId id, int direction)
    {
        switch ( id )
        {
            case SettingId.VSync:
                settings.VSync = !settings.VSync;
                return true;
            case SettingId.ShowFps:
                settings.ShowFps = !settings.ShowFps;
                return true;
            case SettingId.InvertZoom:
                settings.InvertZoom = !settings.InvertZoom;
                return true;
            case SettingId.WindowMode:
                settings.WindowMode = ( WindowMode )Wrap(( int )settings.WindowMode + direction, WindowModeLabels.Length);
                return true;
            case SettingId.Resolution:
                var next = DisplayResolutions.Available[Wrap(DisplayResolutions.IndexOf(settings.ResolutionWidth, settings.ResolutionHeight) + direction, DisplayResolutions.Available.Length)];
                settings.ResolutionWidth = next.Width;
                settings.ResolutionHeight = next.Height;
                return true;
            case SettingId.FrameRateLimit:
                settings.FrameRateLimit = ( FrameRateLimit )Wrap(( int )settings.FrameRateLimit + direction, FrameRateLabels.Length);
                return true;
            case SettingId.None:
                return false;
            default:
                var (_, _, step) = SliderRange(id);
                return SetSliderValue(settings, id, GetSliderValue(settings, id) + ( direction * step ));
        }
    }

    /**
     * Nomor baris Header pemilik baris rowIndex (berjalan mundur sampai ketemu Header), atau -1 jika tidak ada.
     * Dipakai tombol R/X: reset berlaku untuk kelompok baris yang sedang disorot.
     */
    public static int GroupHeaderOf(SettingsRow[] rows, int rowIndex)
    {
        for ( var index = Math.Min(rowIndex, rows.Length - 1); index >= 0; index-- )
        {
            if ( rows[index].Kind == SettingsRowKind.Header )
            {
                return index;
            }
        }

        return -1;
    }

    /**
     * True jika semua baris di kelompok headerIndex sudah bernilai bawaan (atau kelompok itu tidak bisa di-reset),
     * sehingga tombol RESET-nya disembunyikan. Kelompok = baris setelah Header sampai Header berikutnya.
     */
    public static bool IsGroupDefault(GameSettings settings, SettingsRow[] rows, int headerIndex)
    {
        if ( ( uint )headerIndex >= ( uint )rows.Length || !rows[headerIndex].CanReset )
        {
            return true;
        }

        for ( var index = headerIndex + 1; index < rows.Length && rows[index].Kind != SettingsRowKind.Header; index++ )
        {
            if ( !IsDefault(settings, rows[index].Id) )
            {
                return false;
            }
        }

        return true;
    }

    // Mengembalikan semua baris di kelompok headerIndex ke nilai bawaan; true jika ada nilai yang berubah.
    public static bool ResetGroup(GameSettings settings, SettingsRow[] rows, int headerIndex)
    {
        if ( ( uint )headerIndex >= ( uint )rows.Length || !rows[headerIndex].CanReset )
        {
            return false;
        }

        var hasChanged = false;
        for ( var index = headerIndex + 1; index < rows.Length && rows[index].Kind != SettingsRowKind.Header; index++ )
        {
            hasChanged |= ResetToDefault(settings, rows[index].Id);
        }

        return hasChanged;
    }

    /**
     * True jika saklar dan slider id sama dengan nilai bawaan. Untuk id lain kedua getter mengembalikan nilai kosong
     * yang sama, jadi dianggap bawaan. Pilihan grafis (Choice) sengaja tidak ikut: grafis tidak punya RESET di sini.
     */
    private static bool IsDefault(GameSettings settings, SettingId id) =>
        GetToggle(settings, id) == GetToggle(Defaults, id) &&
        GetSliderValue(settings, id) == GetSliderValue(Defaults, id);

    // Saklar yang berbeda dibalik; slider ditulis ulang ke nilai bawaan. True jika nilainya berubah.
    private static bool ResetToDefault(GameSettings settings, SettingId id)
    {
        if ( GetToggle(settings, id) != GetToggle(Defaults, id) )
        {
            return Adjust(settings, id, 1);
        }

        return SetSliderValue(settings, id, GetSliderValue(Defaults, id));
    }

    // Batas bawah, batas atas, dan langkah tiap slider.
    private static (int Minimum, int Maximum, int Step) SliderRange(SettingId id) => id switch
    {
        SettingId.ZoomSensitivity => (ZoomSensitivityMin, ZoomSensitivityMax, ZoomSensitivityStep),
        SettingId.StickDeadzone => (StickDeadzoneMin, StickDeadzoneMax, StickDeadzoneStep),
        _ => (0, 100, VolumeStep)
    };

    // Menulis nilai slider yang sudah dikunci ke batasnya; mengembalikan true jika nilainya berubah.
    private static bool SetSliderValue(GameSettings settings, SettingId id, int value)
    {
        var (minimum, maximum, _) = SliderRange(id);
        value = Math.Clamp(value, minimum, maximum);
        if ( value == GetSliderValue(settings, id) )
        {
            return false;
        }

        switch ( id )
        {
            case SettingId.MasterVolume:
                settings.MasterVolume = value;
                break;
            case SettingId.MusicVolume:
                settings.MusicVolume = value;
                break;
            case SettingId.EffectsVolume:
                settings.EffectsVolume = value;
                break;
            case SettingId.ZoomSensitivity:
                settings.ZoomSensitivity = value;
                break;
            case SettingId.StickDeadzone:
                settings.StickDeadzone = value;
                break;
            default:
                return false;
        }

        return true;
    }

    // Sisa bagi yang selalu positif: Wrap(-1, 3) = 2, sehingga pilihan berputar ke ujung lain.
    private static int Wrap(int value, int count) => ( ( value % count ) + count ) % count;
}
