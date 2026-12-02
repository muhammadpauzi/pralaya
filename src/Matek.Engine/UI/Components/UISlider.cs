using Matek.Engine.UI.Theme;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI.Components;

/**
 * Penggeser nilai (slider) horizontal: jalur tipis, isian putih dari kiri sampai posisi nilai, dan bulatan pegangan.
 * Semua warnanya padat (tidak transparan) agar jalur tidak tembus terlihat di balik pegangan. Fungsi static AmountAt dipakai input mouse
 * dengan rumus yang sama seperti saat menggambar, jadi posisi klik selalu cocok dengan gambarnya.
 */
public sealed class UISlider
{
    private const int TrackHeightPx = 4;
    private const int KnobSize = 14;

    private Texture2D? _knobTexture;

    /**
     * Mengubah posisi X mouse menjadi nilai 0..1 di sepanjang kotak slider.
     * Pegangan berada di tengah ujung kiri/kanan jalur, jadi setengah ukuran pegangan dikurangi dari kedua sisi.
     */
    public static float AmountAt(Rectangle bounds, int pointerX)
    {
        var left = bounds.X + ( KnobSize / 2 );
        var usableWidth = Math.Max(1, bounds.Width - KnobSize);
        return Math.Clamp(( pointerX - left ) / ( float )usableWidth, 0f, 1f);
    }

    // Menggambar slider di dalam bounds dengan posisi nilai amount (0..1). Harus di antara spriteBatch.Begin dan End.
    public void Draw(SpriteBatch spriteBatch, Texture2D pixelTexture, Rectangle bounds, float amount, float emphasis)
    {
        EnsureTextures(spriteBatch.GraphicsDevice);

        var left = bounds.X + ( KnobSize / 2 );
        var usableWidth = bounds.Width - KnobSize;
        var trackY = bounds.Center.Y - ( TrackHeightPx / 2 );
        var knobCenterX = left + ( int )MathF.Round(usableWidth * amount);

        // Jalur penuh abu-abu gelap, lalu isian dari kiri sampai pegangan (abu-abu -> putih saat disorot). Semua padat.
        var activeColor = Color.Lerp(UITheme.SolidMuted, UITheme.TextActive, emphasis);
        spriteBatch.Draw(pixelTexture, new Rectangle(left, trackY, usableWidth, TrackHeightPx), UITheme.SolidTrack);
        spriteBatch.Draw(pixelTexture, new Rectangle(left, trackY, knobCenterX - left, TrackHeightPx), activeColor);

        // Pegangan padat menutup jalur di belakangnya.
        spriteBatch.Draw(
            _knobTexture,
            new Rectangle(knobCenterX - ( KnobSize / 2 ), bounds.Center.Y - ( KnobSize / 2 ), KnobSize, KnobSize),
            activeColor
        );
    }

    private void EnsureTextures(GraphicsDevice graphicsDevice)
    {
        // Bulatan putih yang diwarnai lewat parameter warna SpriteBatch.Draw.
        _knobTexture ??= UITextures.CreateRoundedGradient(graphicsDevice, KnobSize, KnobSize, KnobSize * 0.5f, Color.White, Color.White);
    }
}
