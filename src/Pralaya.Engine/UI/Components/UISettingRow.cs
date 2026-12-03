using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Core.Settings;
using Pralaya.Engine.UI.Theme;

namespace Pralaya.Engine.UI.Components;

/**
 * Satu baris halaman Settings: label di kiri, kontrol di kanan (UIToggle, UIOptionSelector, UISlider,
 * atau deretan UIKeyCap untuk KEY BINDINGS). Baris Header digambar sebagai judul kelompok kecil.
 * Gaya "simple": baris yang disorot berteks putih dengan latar putih sangat tipis, baris lain putih redup.
 * Header kelompok yang bisa di-reset menampilkan teks RESET kecil di kanan (hanya jika ada nilai yang bukan bawaan).
 * Fungsi static ControlRect/SliderRect/ResetRect dipakai juga oleh input mouse, jadi area klik selalu cocok dengan gambar.
 *
 * Alasan pemisahan & `sealed class`: memisahkan tugas menggambar 5 jenis baris (`SettingsRowKind`) dari logika
 * navigasi/input di `SettingsScreen`. Dibuat non-static agar bisa memegang instance `_toggle`, `_slider`, dan
 * `_valueBuffer` (`StringBuilder`) yang dipakai ulang tiap frame tanpa alokasi memori baru.
 *
 * Konteks: dipegang oleh `SettingsScreen`. Di fase `Update()`, `SettingsScreen` memanggil `ControlRect`/`SliderRect`/
 * `ResetRect` dan `HeightOf` untuk menyusun posisi baris serta memproses klik/seret mouse; di fase `Draw()`,
 * `SettingsScreen` memanggil `Draw()` di dalam area klip `UIScrollView`.
 *
 * Contoh: pada baris selebar 700 px (`X = 290..990`), `ControlRect` berada di kanan (`X = 706..966`, lebar 260 px).
 * Untuk baris Slider, `SliderRect` mengambil lebar 208 px di kiri untuk jalur slider dan 52 px di kanan untuk teks `"75%"`.
 */
public sealed class UISettingRow
{
    // Tinggi baris biasa (UISize.Medium + 8 px agar lebih lega) dan baris judul kelompok (pixel).
    public static readonly int RowHeight = UISizes.Height(UISize.Medium) + 8;
    public const int HeaderHeight = 48;
    // Ruang kiri-kanan di dalam baris, lebar area kontrol di kanan, dan lebar teks angka slider (pixel).
    private const int PaddingX = 24;
    private const int ControlWidth = 260;
    private const int SliderValueWidth = 52;
    // Lebar area klik RESET di kanan Header (pixel); lebih lebar dari teksnya agar mudah diklik.
    private const int ResetHitWidth = 96;
    private const string ResetText = "RESET";
    private const string OnText = "ON";
    private const string OffText = "OFF";
    private const string BindingSeparator = "/";

    private readonly UIToggle _toggle = new();
    private readonly UISlider _slider = new();
    // Penampung teks angka slider ("75%") yang dipakai ulang agar tidak membuat string baru tiap frame.
    private readonly StringBuilder _valueBuffer = new(8);

    // Tinggi baris sesuai jenisnya.
    public static int HeightOf(SettingsRow row) => row.Kind == SettingsRowKind.Header ? HeaderHeight : RowHeight;

    // Kotak area kontrol di sisi kanan baris.
    public static Rectangle ControlRect(Rectangle rowBounds) =>
        new(rowBounds.Right - PaddingX - ControlWidth, rowBounds.Y, ControlWidth, rowBounds.Height);

    // Kotak jalur slider di dalam area kontrol (sisa kanan dipakai teks angka).
    public static Rectangle SliderRect(Rectangle rowBounds)
    {
        var control = ControlRect(rowBounds);
        return new Rectangle(control.X, control.Y, control.Width - SliderValueWidth, control.Height);
    }

    // Area klik teks RESET: sisi kanan baris Header, setinggi baris.
    public static Rectangle ResetRect(Rectangle rowBounds) =>
        new(rowBounds.Right - PaddingX - ResetHitWidth, rowBounds.Y, ResetHitWidth + PaddingX, rowBounds.Height);

    /**
     * Menggambar baris. Parameter `row` (metadata dari Core) dan `settings` (nilai aktif/draft) dikirim dari luar
     * agar komponen ini murni renderer tanpa memiliki data pengaturan sendiri.
     * highlight 0..1 = seberapa disorot (animasi), toggleAmount 0..1 = posisi saklar (animasi),
     * hoveredSide = panah pemilih yang ditunjuk mouse (-1/+1, atau 0), resetOpacity 0..1 = kepekatan teks RESET
     * di Header (0 = tersembunyi). Harus di antara spriteBatch.Begin dan End.
     */
    public void Draw(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont font,
        SpriteFont smallFont,
        SettingsRow row,
        GameSettings settings,
        Rectangle bounds,
        float highlight,
        float toggleAmount,
        int hoveredSide,
        float resetOpacity)
    {
        if ( row.Kind == SettingsRowKind.Header )
        {
            DrawHeader(spriteBatch, smallFont, row.Label, bounds, resetOpacity);
            return;
        }

        // Latar sorotan putih sangat tipis (maks 4%), kepekatannya mengikuti highlight.
        if ( highlight > 0.01f )
        {
            spriteBatch.Draw(pixelTexture, bounds, Color.White * ( 0.04f * highlight ));
        }

        // Label: putih redup -> putih penuh mengikuti sorotan.
        var textTop = MathF.Round(bounds.Y + ( ( bounds.Height - font.LineSpacing ) * 0.5f ));
        spriteBatch.DrawString(font, row.Label, new Vector2(bounds.X + PaddingX, textTop), Color.Lerp(UITheme.TextMuted, UITheme.TextActive, highlight));

        var control = ControlRect(bounds);
        switch ( row.Kind )
        {
            case SettingsRowKind.Toggle:
                DrawToggle(spriteBatch, smallFont, control, toggleAmount, highlight);
                break;
            case SettingsRowKind.Choice:
                UIOptionSelector.Draw(spriteBatch, font, control, SettingsCatalog.GetChoiceText(settings, row.Id), highlight, hoveredSide);
                break;
            case SettingsRowKind.Slider:
                DrawSlider(spriteBatch, pixelTexture, smallFont, row.Id, settings, bounds, highlight);
                break;
            case SettingsRowKind.Binding:
                DrawBinding(spriteBatch, pixelTexture, smallFont, row, control, highlight);
                break;
        }
    }

    /**
     * Judul kelompok: teks kecil putih redup di bagian bawah baris, tanpa garis (gaya "simple").
     * RESET rata kanan sejajar judul; warnanya putih penuh dikali resetOpacity (redup biasa, terang saat di-hover).
     */
    private static void DrawHeader(SpriteBatch spriteBatch, SpriteFont smallFont, string label, Rectangle bounds, float resetOpacity)
    {
        var textTop = bounds.Bottom - smallFont.LineSpacing - 8;
        spriteBatch.DrawString(smallFont, label, new Vector2(bounds.X + PaddingX, textTop), UITheme.TextMuted);
        if ( resetOpacity > 0.01f )
        {
            var resetWidth = smallFont.MeasureString(ResetText).X;
            spriteBatch.DrawString(smallFont, ResetText, new Vector2(MathF.Round(bounds.Right - PaddingX - resetWidth), textTop), UITheme.TextActive * resetOpacity);
        }
    }

    // Saklar rata kanan dengan teks ON/OFF di kirinya.
    private void DrawToggle(SpriteBatch spriteBatch, SpriteFont smallFont, Rectangle control, float toggleAmount, float highlight)
    {
        var toggleX = control.Right - UIToggle.Width;
        var toggleY = control.Center.Y - ( UIToggle.Height / 2 );
        _toggle.Draw(spriteBatch, new Point(toggleX, toggleY), toggleAmount);

        var stateText = toggleAmount >= 0.5f ? OnText : OffText;
        var stateWidth = smallFont.MeasureString(stateText).X;
        var stateTop = MathF.Round(control.Center.Y - ( smallFont.LineSpacing * 0.5f ));
        spriteBatch.DrawString(
            smallFont,
            stateText,
            new Vector2(MathF.Round(toggleX - 10 - stateWidth), stateTop),
            Color.Lerp(UITheme.TextMuted, UITheme.TextActive, highlight)
        );
    }

    // Slider di kiri area kontrol, angka persen rata kanan.
    private void DrawSlider(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont smallFont, SettingId id, GameSettings settings, Rectangle rowBounds, float highlight)
    {
        _slider.Draw(spriteBatch, pixelTexture, SliderRect(rowBounds), SettingsCatalog.GetSliderAmount(settings, id), highlight);

        _valueBuffer.Clear();
        _valueBuffer.Append(SettingsCatalog.GetSliderValue(settings, id)).Append('%');
        var control = ControlRect(rowBounds);
        var valueWidth = smallFont.MeasureString(_valueBuffer).X;
        spriteBatch.DrawString(
            smallFont,
            _valueBuffer,
            new Vector2(MathF.Round(control.Right - valueWidth), MathF.Round(control.Center.Y - ( smallFont.LineSpacing * 0.5f ))),
            Color.Lerp(UITheme.TextMuted, UITheme.TextActive, highlight)
        );
    }

    /**
     * Deretan key-cap rata kanan: tombol keyboard, garis miring, lalu tombol gamepad.
     * Lebar total dihitung dulu agar deretan bisa diletakkan rata kanan tanpa membuat array baru.
     */
    private static void DrawBinding(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont smallFont, SettingsRow row, Rectangle control, float highlight)
    {
        const int keyGap = 4;
        const int groupGap = 10;
        var keyboardKeys = row.KeyboardKeys ?? [];
        var gamePadKeys = row.GamePadKeys ?? [];
        var separatorWidth = smallFont.MeasureString(BindingSeparator).X;

        var totalWidth = MeasureKeys(smallFont, keyboardKeys, keyGap) + groupGap + separatorWidth + groupGap + MeasureKeys(smallFont, gamePadKeys, keyGap);
        var cursorX = control.Right - totalWidth;
        var keyTop = control.Center.Y - ( UIKeyCap.Height(smallFont) / 2 );
        // Key-cap sedikit redup saat baris tidak disorot agar daftar panjang tidak terlalu ramai.
        var opacity = 0.7f + ( 0.3f * highlight );

        cursorX = DrawKeys(spriteBatch, pixelTexture, smallFont, keyboardKeys, cursorX, keyTop, keyGap, opacity);
        cursorX += groupGap;
        spriteBatch.DrawString(smallFont, BindingSeparator, new Vector2(MathF.Round(cursorX), keyTop + UIKeyCap.PaddingY), UITheme.TextMuted * opacity);
        cursorX += separatorWidth + groupGap;
        DrawKeys(spriteBatch, pixelTexture, smallFont, gamePadKeys, cursorX, keyTop, keyGap, opacity);
    }

    // Lebar deretan key-cap (pixel) termasuk jarak di antaranya.
    private static float MeasureKeys(SpriteFont font, string[] keys, int keyGap)
    {
        var width = 0f;
        for ( var keyIndex = 0; keyIndex < keys.Length; keyIndex++ )
        {
            width += UIKeyCap.Width(font, keys[keyIndex]) + ( keyIndex > 0 ? keyGap : 0 );
        }

        return width;
    }

    // Menggambar deretan key-cap mulai dari cursorX; mengembalikan posisi X setelah key-cap terakhir.
    private static float DrawKeys(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont font, string[] keys, float cursorX, int top, int keyGap, float opacity)
    {
        for ( var keyIndex = 0; keyIndex < keys.Length; keyIndex++ )
        {
            if ( keyIndex > 0 )
            {
                cursorX += keyGap;
            }

            cursorX += UIKeyCap.Draw(spriteBatch, pixelTexture, font, keys[keyIndex], new Vector2(cursorX, top), opacity);
        }

        return cursorX;
    }
}
