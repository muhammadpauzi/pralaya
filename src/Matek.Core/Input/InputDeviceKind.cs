namespace Matek.Core.Input;

/// <summary>Jenis perangkat input terakhir yang dipakai pemain, menentukan label petunjuk kontrol.</summary>
public enum InputDeviceKind : byte
{
    KeyboardMouse = 0,
    Xbox = 1,
    PlayStation = 2
}

public static class InputDeviceClassifier
{
    private static readonly string[] PlayStationNameMarkers =
    [
        "PlayStation",
        "Sony",
        "DualShock",
        "DualSense",
        "PS3",
        "PS4",
        "PS5"
    ];

    /// <summary>
    /// Tebak merek GamePad dari nama perangkat SDL. Controller generik dianggap Xbox
    /// karena layout XInput adalah standar default MonoGame.
    /// </summary>
    public static InputDeviceKind FromGamePadName(string? displayName)
    {
        if (string.IsNullOrEmpty(displayName))
        {
            return InputDeviceKind.Xbox;
        }

        foreach (string marker in PlayStationNameMarkers)
        {
            if (displayName.Contains(marker, StringComparison.OrdinalIgnoreCase))
            {
                return InputDeviceKind.PlayStation;
            }
        }

        return InputDeviceKind.Xbox;
    }
}
