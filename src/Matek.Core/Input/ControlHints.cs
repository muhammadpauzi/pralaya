namespace Matek.Core.Input;

/// <summary>
/// Teks petunjuk kontrol per perangkat. String konstan agar Draw() tidak mengalokasi.
/// TerminalFont belum punya glyph panah/simbol PS (✕ ○), jadi dipakai nama tombol.
/// Tambahkan hint layar lain (Pause, Inventory, dst.) di sini dengan pola switch yang sama.
/// </summary>
public static class ControlHints
{
    public static string MainMenu(InputDeviceKind deviceKind) => deviceKind switch
    {
        InputDeviceKind.Xbox => "[D-PAD / L-STICK] NAVIGATE     [A] SELECT",
        InputDeviceKind.PlayStation => "[D-PAD / L-STICK] NAVIGATE     [CROSS] SELECT",
        _ => "[W/S / ARROW UP/DOWN] NAVIGATE     [ENTER] SELECT"
    };
}
