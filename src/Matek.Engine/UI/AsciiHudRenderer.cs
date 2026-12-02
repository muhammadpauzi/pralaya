using System.Text;
using Matek.Core.Input;
using Matek.Core.Simulation;
using Matek.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/// <summary>
/// HUD gameplay bergaya terminal amber (konsisten dengan Main Menu & Pause): panel VITALS di kiri atas
/// berisi bar HP ASCII, dan bar key-cap kontrol di dasar layar. Tanpa alokasi GC per-frame.
/// </summary>
public sealed class AsciiHudRenderer
{
    private const int MarginPx = 18;
    private const int PanelPaddingPx = 10;
    private const int HintBottomMarginPx = 18;
    private const int HealthBarCells = 16;
    private const string HeaderText = "VITALS";

    private readonly StringBuilder _hudBuffer = new(64);

    public void Draw(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont? terminalFont,
        SpriteFont? smallFont,
        SimulationWorld simulationWorld,
        Viewport viewport,
        InputDeviceKind activeDevice,
        float totalSeconds)
    {
        if ( terminalFont is null )
        {
            return;
        }

        // Glitch HUD dibuat lebih halus dari menu agar tidak mengganggu saat bermain
        float glitchIntensity = AsciiGlitch.BurstIntensity(totalSeconds) * 0.5f;
        uint glitchSeed = ( uint )( totalSeconds * 24f );
        float lineHeight = terminalFont.LineSpacing;

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null);

        // Baris HP: "HP  [████████░░░░░░░░] 100" — angka di-append langsung (StringBuilder.Append(int) bebas alokasi)
        float healthRatio = simulationWorld.Player.HealthRatio;
        _hudBuffer.Clear();
        _hudBuffer.Append("HP  ");
        TerminalLayout.AppendProgressBar(_hudBuffer, healthRatio, HealthBarCells);
        _hudBuffer.Append(' ');
        _hudBuffer.Append(( int )MathF.Round(healthRatio * 100f));

        // Panel gelap transparan di belakang teks agar terbaca di atas terrain apa pun
        float panelWidth = TerminalTheme.MeasureTracked(terminalFont, _hudBuffer) + ( PanelPaddingPx * 2 );
        var panelRectangle = new Rectangle(
            MarginPx,
            MarginPx,
            ( int )panelWidth,
            ( int )( ( lineHeight * 2.5f ) + ( PanelPaddingPx * 2 ) )
        );
        spriteBatch.Draw(pixelTexture, panelRectangle, Color.Black * 0.6f);
        spriteBatch.Draw(pixelTexture, new Rectangle(panelRectangle.X, panelRectangle.Y, 2, panelRectangle.Height), TerminalTheme.Amber);

        var textOrigin = new Vector2(MarginPx + PanelPaddingPx, MarginPx + PanelPaddingPx);
        TerminalTheme.DrawTrackedText(
            spriteBatch,
            terminalFont,
            _hudBuffer,
            textOrigin + new Vector2(0f, lineHeight * 1.5f),
            TerminalTheme.Amber
        );

        _hudBuffer.Clear();
        AsciiGlitch.AppendGlitched(_hudBuffer, HeaderText, 0.3f * glitchIntensity, glitchSeed, AsciiGlitch.NoiseGlyphs);
        TerminalTheme.DrawTrackedText(spriteBatch, terminalFont, _hudBuffer, textOrigin, TerminalTheme.AmberDim);

        SpriteFont? hintFont = smallFont ?? terminalFont;
        ControlHintBar.DrawCenteredAtBottom(
            spriteBatch,
            pixelTexture,
            hintFont,
            ControlHints.Gameplay(activeDevice),
            viewport,
            HintBottomMarginPx
        );

        spriteBatch.End();
    }
}
