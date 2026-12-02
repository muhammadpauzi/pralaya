namespace Matek.Core.Input;

/// <summary>Satu petunjuk kontrol: deretan key-cap (mis. W, S, ↑, ↓) diikuti nama aksinya.</summary>
public readonly record struct ControlHint(string[] Keys, string Action);

/// <summary>
/// Petunjuk kontrol per perangkat sebagai data statis, jadi Draw() tidak mengalokasi.
/// Simbol ↑↓ dan □△○✕ tersedia di TerminalSmallFont.
/// Tambahkan hint layar lain (Pause, Inventory, dst.) di sini dengan pola switch yang sama.
/// </summary>
public static class ControlHints
{
    private static readonly ControlHint[] KeyboardMainMenu =
    [
        new(["W", "S", "↑", "↓"], "NAVIGATE"),
        new(["ENTER"], "SELECT")
    ];

    private static readonly ControlHint[] XboxMainMenu =
    [
        new(["LS", "↑", "↓"], "NAVIGATE"),
        new(["A"], "SELECT")
    ];

    private static readonly ControlHint[] PlayStationMainMenu =
    [
        new(["LS", "↑", "↓"], "NAVIGATE"),
        new(["✕"], "SELECT")
    ];

    public static ControlHint[] MainMenu(InputDeviceKind deviceKind) => deviceKind switch
    {
        InputDeviceKind.Xbox => XboxMainMenu,
        InputDeviceKind.PlayStation => PlayStationMainMenu,
        _ => KeyboardMainMenu
    };

    private static readonly ControlHint[] KeyboardPauseMenu =
    [
        new(["W", "S", "↑", "↓"], "NAVIGATE"),
        new(["ENTER"], "SELECT"),
        new(["ESC"], "RESUME")
    ];

    private static readonly ControlHint[] XboxPauseMenu =
    [
        new(["LS", "↑", "↓"], "NAVIGATE"),
        new(["A"], "SELECT"),
        new(["START"], "RESUME")
    ];

    private static readonly ControlHint[] PlayStationPauseMenu =
    [
        new(["LS", "↑", "↓"], "NAVIGATE"),
        new(["✕"], "SELECT"),
        new(["OPTIONS"], "RESUME")
    ];

    public static ControlHint[] PauseMenu(InputDeviceKind deviceKind) => deviceKind switch
    {
        InputDeviceKind.Xbox => XboxPauseMenu,
        InputDeviceKind.PlayStation => PlayStationPauseMenu,
        _ => KeyboardPauseMenu
    };

    private static readonly ControlHint[] KeyboardGameplay =
    [
        new(["W", "A", "S", "D"], "MOVE"),
        new(["ESC"], "PAUSE")
    ];

    private static readonly ControlHint[] XboxGameplay =
    [
        new(["LS"], "MOVE"),
        new(["START"], "PAUSE")
    ];

    private static readonly ControlHint[] PlayStationGameplay =
    [
        new(["LS"], "MOVE"),
        new(["OPTIONS"], "PAUSE")
    ];

    public static ControlHint[] Gameplay(InputDeviceKind deviceKind) => deviceKind switch
    {
        InputDeviceKind.Xbox => XboxGameplay,
        InputDeviceKind.PlayStation => PlayStationGameplay,
        _ => KeyboardGameplay
    };
}
