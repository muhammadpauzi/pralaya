using System.Text;
using Matek.Core.Input;
using Matek.Core.Simulation;
using Matek.Engine.UI.Components;
using Matek.Engine.UI.Theme;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI.Hud;

/**
 * Tampilan info pemain (HUD) saat bermain dengan gaya "simple" yang sama dengan Main Menu dan Pause:
 * panel gelap di pojok kiri atas berisi bar nyawa (HP), serta bar petunjuk tombol di bawah layar.
 * Dirancang agar tidak memesan memori baru tiap frame sehingga game tetap mulus.
 * HUD digambar setelah dunia 3D selesai dirender agar selalu muncul di lapisan paling depan.
 */
public sealed class HudRenderer
{
    // Jarak panel dari tepi kiri dan atas layar (pixel).
    private const int MarginPx = 18;
    // Ruang kosong di dalam panel antara tepi kotak dan isi (pixel) untuk semua sisi.
    private const int PanelPaddingPx = 10;
    // Jarak bar petunjuk tombol dari tepi bawah layar (pixel), disamakan dengan menu agar posisinya seragam.
    private const int HintBottomMarginPx = 18;
    // Ukuran bar nyawa (pixel).
    private const int HealthBarWidthPx = 160;
    private const int HealthBarHeightPx = 10;
    // Jarak antar elemen dalam satu baris: label "HP" -> bar -> angka (pixel).
    private const int RowGapPx = 8;
    private const string HealthLabel = "HP";

    /**
     * Penampung teks angka nyawa yang dibuat sekali lalu dikosongkan ulang (Clear) tiap dipakai.
     * Menyambung teks dengan "+" atau ToString() di dalam Draw() akan membuat objek baru 60 kali per detik
     * dan membuat game patah-patah saat pembersihan memori otomatis.
     */
    private readonly StringBuilder _hudBuffer = new(8);

    /**
     * Menggambar panel nyawa dan bar petunjuk tombol untuk satu frame.
     * Nilai font yang null berarti font gagal dimuat, jadi HUD dilewati saja agar tidak crash.
     */
    public void Draw(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont? uiFont,
        SpriteFont? smallFont,
        SimulationWorld simulationWorld,
        Viewport viewport,
        InputDeviceKind activeDevice)
    {
        // Pakai font kecil jika ada; jika tidak, font UI biasa. Tanpa font sama sekali, HUD tidak digambar.
        var hudFont = smallFont ?? uiFont;
        if ( hudFont is null )
        {
            return;
        }

        // LinearClamp menghaluskan tepi huruf Sofia Sans Condensed.
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, null);

        // Angka nyawa 0..100: rasio 0..1 dikali 100 lalu dibulatkan; Append(int) tidak membuat string baru.
        var healthRatio = simulationWorld.Player.HealthRatio;
        _hudBuffer.Clear();
        _hudBuffer.Append(( int )MathF.Round(healthRatio * 100f));

        /**
         * Ukuran panel = label + bar + angka (lebar angka "100" sebagai patokan agar panel tidak melebar-menyempit)
         * + jarak antar elemen + ruang tepi. Tingginya satu baris font + ruang tepi atas dan bawah.
         */
        var labelWidth = hudFont.MeasureString(HealthLabel).X;
        var valueWidth = hudFont.MeasureString("100").X;
        var lineHeight = hudFont.LineSpacing;
        var panelRectangle = new Rectangle(
            MarginPx,
            MarginPx,
            ( int )MathF.Ceiling(labelWidth + RowGapPx + HealthBarWidthPx + RowGapPx + valueWidth) + ( PanelPaddingPx * 2 ),
            lineHeight + ( PanelPaddingPx * 2 )
        );
        // Isi panel hitam transparan 60% agar latar dunia masih samar terlihat, dan garis putih redup 2 pixel di sisi kiri.
        spriteBatch.Draw(pixelTexture, panelRectangle, Color.Black * 0.6f);
        spriteBatch.Draw(pixelTexture, new Rectangle(panelRectangle.X, panelRectangle.Y, 2, panelRectangle.Height), UITheme.TextMuted);

        // Kursor X bergeser dari kiri ke kanan: label -> bar -> angka.
        float cursorX = panelRectangle.X + PanelPaddingPx;
        float textTop = panelRectangle.Y + PanelPaddingPx;
        spriteBatch.DrawString(hudFont, HealthLabel, new Vector2(cursorX, textTop), UITheme.TextMuted);
        cursorX += labelWidth + RowGapPx;

        // Bar nyawa: lintasan putih tipis penuh, lalu isian putih selebar rasio nyawa. Dipusatkan vertikal terhadap baris teks.
        var barX = ( int )MathF.Round(cursorX);
        var barY = ( int )MathF.Round(textTop + ( ( lineHeight - HealthBarHeightPx ) * 0.5f ));
        spriteBatch.Draw(pixelTexture, new Rectangle(barX, barY, HealthBarWidthPx, HealthBarHeightPx), UITheme.LineSubtle);
        spriteBatch.Draw(
            pixelTexture,
            new Rectangle(barX, barY, ( int )MathF.Round(HealthBarWidthPx * healthRatio), HealthBarHeightPx),
            UITheme.TextActive
        );
        cursorX += HealthBarWidthPx + RowGapPx;

        spriteBatch.DrawString(hudFont, _hudBuffer, new Vector2(cursorX, textTop), UITheme.TextActive);

        /**
         * Pita gelap transparan selebar layar di belakang bar petunjuk tombol: tanpa ini, teks abu-abu
         * akan tenggelam di atas warna tanah yang terang. Tingginya = tinggi tombol + jarak bawah di kedua sisi.
         */
        var hintStripHeight = ControlHintBar.Height(hudFont) + ( HintBottomMarginPx * 2 );
        spriteBatch.Draw(
            pixelTexture,
            new Rectangle(0, viewport.Height - hintStripHeight, viewport.Width, hintStripHeight),
            Color.Black * 0.6f
        );

        // Menggambar bar petunjuk tombol tepat di tengah bawah layar sesuai perangkat input yang aktif dipakai.
        ControlHintBar.DrawCenteredAtBottom(
            spriteBatch,
            pixelTexture,
            hudFont,
            ControlHints.Gameplay(activeDevice),
            viewport,
            HintBottomMarginPx
        );

        // Mengakhiri batch dan mengirim semua gambar HUD sekaligus ke kartu grafis.
        spriteBatch.End();
    }
}
