using System.Text;
using Matek.Core.UI;
using Matek.Engine.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/// <summary>
/// Komponen daftar tombol terminal rata tengah yang dipakai Main Menu & Pause Menu:
/// item aktif inverse-video (blok amber seukuran teks + padding) dengan efek "decode" dan kursor
/// berkedip, item lain amber redup yang ikut ter-glitch. Menyimpan area klik untuk hit-test mouse.
/// </summary>
public sealed class TerminalMenuList
{
    private const int ItemPaddingX = 14;
    private const int ItemPaddingY = 8;
    private const int ItemGapPx = 6;
    private const int ItemHitWidthPx = 320;
    private const float DecodeDurationSeconds = 0.25f;

    private readonly StringBuilder _lineBuffer = new(64);
    private readonly RectI[] _hitRects;
    private float _centerX;
    private float _top;
    private float _cellHeight = 17f;

    private int _lastSelectedIndex = -1;
    private float _selectionChangedAtSeconds;

    public TerminalMenuList(int itemCount)
    {
        _hitRects = new RectI[itemCount];
    }

    private float ItemHeight => _cellHeight + (ItemPaddingY * 2);

    /// <summary>Tinggi total daftar (px) untuk memusatkan blok layar secara vertikal.</summary>
    public float Height(SpriteFont? font)
    {
        float cellHeight = font?.LineSpacing ?? _cellHeight;
        return (_hitRects.Length * (cellHeight + (ItemPaddingY * 2))) + ((_hitRects.Length - 1) * ItemGapPx);
    }

    public void Layout(float centerX, float top, SpriteFont? font)
    {
        _centerX = centerX;
        _top = MathF.Round(top);
        if (font is not null)
        {
            _cellHeight = font.LineSpacing;
        }

        // Area klik selebar tetap & berpusat, jadi mouse tidak harus tepat di atas teks
        for (int itemIndex = 0; itemIndex < _hitRects.Length; itemIndex++)
        {
            _hitRects[itemIndex] = new RectI(
                (int)(_centerX - (ItemHitWidthPx * 0.5f)),
                (int)ItemTop(itemIndex),
                ItemHitWidthPx,
                (int)ItemHeight
            );
        }
    }

    /// <summary>
    /// Index item di bawah kursor yang boleh merebut pilihan, atau -1. Hover hanya dihitung saat mouse
    /// bergerak/klik, jadi kursor yang diam tidak membatalkan navigasi keyboard/GamePad.
    /// </summary>
    public int FindPointerSelection(InputRouter inputRouter)
    {
        if (!inputRouter.HasMouseMoved && !inputRouter.IsLeftClickJustPressed)
        {
            return -1;
        }

        Point mousePoint = inputRouter.MousePosition;
        for (int itemIndex = 0; itemIndex < _hitRects.Length; itemIndex++)
        {
            if (_hitRects[itemIndex].Contains(mousePoint.X, mousePoint.Y))
            {
                return itemIndex;
            }
        }

        return -1;
    }

    public void Draw(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont font,
        string[] labels,
        int selectedIndex,
        float totalSeconds,
        float glitchIntensity,
        uint glitchSeed)
    {
        if (selectedIndex != _lastSelectedIndex)
        {
            _lastSelectedIndex = selectedIndex;
            _selectionChangedAtSeconds = totalSeconds;
        }

        bool isCursorVisible = ((int)(totalSeconds * 2f) & 1) == 0;
        float decodeProgress = (totalSeconds - _selectionChangedAtSeconds) / DecodeDurationSeconds;

        for (int itemIndex = 0; itemIndex < labels.Length; itemIndex++)
        {
            bool isSelected = itemIndex == selectedIndex;
            float itemTop = ItemTop(itemIndex);

            // Prefix & suffix sama panjang (2 karakter) agar teks tetap simetris di tengah
            _lineBuffer.Clear();
            if (isSelected)
            {
                _lineBuffer.Append("> ");
                AsciiGlitch.AppendDecoding(_lineBuffer, labels[itemIndex], decodeProgress, glitchSeed, AsciiGlitch.NoiseGlyphs);
                _lineBuffer.Append(isCursorVisible ? " _" : "  ");

                // Inverse video: blok amber seukuran teks + padding, bukan selebar layar
                float highlightWidth = TerminalTheme.MeasureTracked(font, _lineBuffer) + (ItemPaddingX * 2);
                spriteBatch.Draw(
                    pixelTexture,
                    new Rectangle(
                        (int)MathF.Round(_centerX - (highlightWidth * 0.5f)),
                        (int)itemTop,
                        (int)highlightWidth,
                        (int)ItemHeight
                    ),
                    TerminalTheme.Amber
                );
            }
            else
            {
                _lineBuffer.Append("  ");
                AsciiGlitch.AppendGlitched(
                    _lineBuffer,
                    labels[itemIndex],
                    0.15f * glitchIntensity,
                    glitchSeed + 61 + (uint)itemIndex,
                    AsciiGlitch.NoiseGlyphs
                );
                _lineBuffer.Append("  ");
            }

            TerminalTheme.DrawCenteredTrackedText(
                spriteBatch,
                font,
                _lineBuffer,
                _centerX,
                itemTop + ItemPaddingY,
                isSelected ? TerminalTheme.InverseText : TerminalTheme.AmberMuted
            );
        }
    }

    private float ItemTop(int itemIndex) => _top + (itemIndex * (ItemHeight + ItemGapPx));
}
