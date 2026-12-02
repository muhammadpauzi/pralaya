namespace Matek.Core.UI;

public enum PauseMenuOption : byte
{
    Resume = 0,
    Options = 1,
    QuitToDesktop = 2
}

/// <summary>
/// State menu jeda tanpa ketergantungan platform. Simulasi berhenti bersih saat IsVisible bernilai true.
/// </summary>
public sealed class PauseMenuState
{
    public static readonly string[] Labels =
    [
        "RESUME",
        "OPTIONS",
        "QUIT TO DESKTOP"
    ];

    public bool IsVisible { get; set; }
    public int SelectedIndex { get; private set; }
    public int ItemCount => Labels.Length;

    public void Toggle()
    {
        IsVisible = !IsVisible;
        if ( IsVisible )
        {
            SelectedIndex = 0;
        }
    }

    public void MoveSelection(int delta)
    {
        if ( ItemCount <= 0 )
        {
            return;
        }

        SelectedIndex = ( SelectedIndex + delta ) % ItemCount;
        if ( SelectedIndex < 0 )
        {
            SelectedIndex += ItemCount;
        }
    }

    public void SetSelection(int itemIndex)
    {
        if ( ( uint )itemIndex < ( uint )ItemCount )
        {
            SelectedIndex = itemIndex;
        }
    }

    public PauseMenuOption CurrentOption => ( PauseMenuOption )SelectedIndex;
}
