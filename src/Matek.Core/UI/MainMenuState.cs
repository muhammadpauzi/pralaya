namespace Matek.Core.UI;

public enum MainMenuOption : byte
{
    StartNewGame = 0,
    Settings = 1,
    Quit = 2
}

/// <summary>
/// State murni Main Menu (tanpa ketergantungan GPU) dengan 3 pilihan utama:
/// START NEW GAME, SETTINGS, dan QUIT.
/// </summary>
public sealed class MainMenuState
{
    public static readonly string[] Labels =
    [
        "START NEW GAME",
        "SETTINGS",
        "QUIT"
    ];

    public int SelectedIndex { get; private set; }
    public int ItemCount => Labels.Length;

    public MainMenuOption CurrentOption => (MainMenuOption)SelectedIndex;

    public void MoveSelection(int delta)
    {
        if (ItemCount <= 0)
        {
            return;
        }

        // Wrap-around: jika lewat bawah kembali ke atas, jika lewat atas ke bawah
        SelectedIndex = (SelectedIndex + delta) % ItemCount;
        if (SelectedIndex < 0)
        {
            SelectedIndex += ItemCount;
        }
    }

    public void SetSelection(int itemIndex)
    {
        if ((uint)itemIndex < (uint)ItemCount)
        {
            SelectedIndex = itemIndex;
        }
    }

    public void Reset() => SelectedIndex = 0;
}
