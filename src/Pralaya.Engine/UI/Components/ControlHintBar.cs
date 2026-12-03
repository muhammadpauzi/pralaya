using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Core.Input;
using Pralaya.Engine.UI.Theme;

namespace Pralaya.Engine.UI.Components;

/**
 * Bar petunjuk tombol di bagian bawah atau atas layar, contohnya: [W][S][UP][DOWN] NAVIGATE   [ENTER] SELECT.
 * Setiap tombol digambar oleh komponen UIKeyCap (kotak abu-abu gelap, huruf putih), lalu diikuti nama aksinya.
 * Komponen ini bisa dipakai ulang oleh layar mana pun menggunakan data dari ControlHints.
 * Semua kotaknya digambar dengan meregangkan satu tekstur putih 1x1 pixel, tanpa file gambar PNG.
 *
 * Alasan pemisahan & `static class`: tata letak bar petunjuk dipisah dari layar masing-masing agar jarak antar
 * tombol dan gaya teks seragam di seluruh game. Dibuat `static` karena tidak menyimpan state antar frame (stateless),
 * cukup menerima daftar `ControlHint` lalu menggambarnya tanpa perlu instansiasi objek per layar.
 *
 * Konteks: dipanggil di tahap Draw() oleh layar menu (`MainMenuScreen`, `PauseMenuScreen`, `SettingsScreen`) melalui
 * `DrawAtBottomLeft`, atau oleh menu overlay (`InventoryScreen`, `UIRadialMenu`) melalui `DrawMenuHints`, serta
 * oleh `HudRenderer` melalui `Draw` untuk prompt kontekstual ("OPEN NEARBY", "RESTART").
 *
 * Contoh: pada viewport 1280x720 dengan tinggi key-cap 22 px, `DrawAtBottomLeft` menempatkan bar di (24, 674)
 * sehingga semua tombol dan label aksi sejajar rapi 24 px dari tepi kiri dan bawah layar.
 */
public static class ControlHintBar
{
    // Jarak antar kotak tombol dalam satu aksi, misalnya antara [W] dan [S] (pixel).
    private const int KeyGapPx = 3;
    // Jarak dari kotak tombol terakhir ke nama aksinya, misalnya dari [DOWN] ke "NAVIGATE" (pixel).
    private const int ActionGapPx = 7;
    // Jarak antar kelompok petunjuk, misalnya dari "NAVIGATE" ke [ENTER] (pixel). Dibuat paling lebar agar jelas terpisah.
    private const int HintGapPx = 22;

    // Tinggi bar dalam pixel = tinggi satu key-cap, dipakai untuk menempatkannya di bawah layar.
    public static int Height(SpriteFont font) => UIKeyCap.Height(font);

    /**
     * Jarak bar petunjuk dari tepi kiri dan tepi bawah layar (pixel). Satu nilai untuk semua layar
     * agar petunjuk selalu berada di posisi yang sama: pojok kiri bawah, dekat ke tepi.
     */
    public const int EdgeMarginPx = 24;

    /**
     * Menggambar bar petunjuk di pojok kiri bawah layar, berjarak EdgeMarginPx dari tepi kiri dan bawah.
     * Parameter `pixelTexture` (1x1 putih) dan `font` dikirim dari luar agar berbagi aset terpusat milik Engine;
     * `hints` dikirim sesuai layar dan perangkat aktif agar komponen tetap reusable; `viewport` memberi ukuran layar saat ini.
     */
    public static void DrawAtBottomLeft(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont font,
        ControlHint[] hints,
        Viewport viewport)
    {
        // Y = tinggi layar - jarak bawah - tinggi bar, supaya sisi bawah bar pas di atas margin.
        var position = new Vector2(EdgeMarginPx, viewport.Height - EdgeMarginPx - Height(font));
        Draw(spriteBatch, pixelTexture, font, hints, position, UITheme.HintText);
    }

    // Posisi atas bar petunjuk menu yang tampil di atas dunia (inventory, menu radial): di bawah deretan tab, tengah layar.
    public const int MenuHintTopPx = 72;

    /**
     * Bar petunjuk rata tengah di MenuHintTopPx dengan kotak gelap pas seukuran bar (bukan pita selebar layar).
     * Dipakai menu yang tampil di atas dunia 3D yang terang, supaya tidak bertumpuk dengan baris pin HUD di bawah.
     */
    public static void DrawMenuHints(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont font, ControlHint[] hints, Viewport viewport)
    {
        const int backdropPaddingPx = 8;
        var width = ( int )MathF.Ceiling(Width(font, hints));
        var position = new Vector2(MathF.Round(( viewport.Width - width ) * 0.5f), MenuHintTopPx);
        spriteBatch.Draw(
            pixelTexture,
            new Rectangle(( int )position.X - backdropPaddingPx, MenuHintTopPx - backdropPaddingPx, width + ( backdropPaddingPx * 2 ), Height(font) + ( backdropPaddingPx * 2 )),
            Color.Black * 0.6f
        );
        Draw(spriteBatch, pixelTexture, font, hints, position, UITheme.HintText);
    }

    // Lebar bar (pixel) dengan aturan jarak yang sama seperti Draw, dipakai untuk memusatkan atau memberi latar.
    public static float Width(SpriteFont font, ControlHint[] hints)
    {
        var width = 0f;
        for ( var hintIndex = 0; hintIndex < hints.Length; hintIndex++ )
        {
            var hint = hints[hintIndex];
            for ( var keyIndex = 0; keyIndex < hint.Keys.Length; keyIndex++ )
            {
                width += UIKeyCap.Width(font, hint.Keys[keyIndex]) + KeyGapPx;
            }

            width += ActionGapPx - KeyGapPx + font.MeasureString(hint.Action).X + ( hintIndex < hints.Length - 1 ? HintGapPx : 0 );
        }

        return width;
    }

    /**
     * Menggambar seluruh bar dari kiri ke kanan mulai dari position, memakai "kursor" X yang terus bergeser maju.
     * Parameter `position` dan `actionColor` dipisah agar pemanggil bebas menempatkan bar di posisi/warna mana saja.
     */
    public static void Draw(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont font,
        ControlHint[] hints,
        Vector2 position,
        Color actionColor)
    {
        // cursorX mencatat posisi X kosong berikutnya, mirip seperti kursor mesin ketik.
        var cursorX = position.X;

        for ( var hintIndex = 0; hintIndex < hints.Length; hintIndex++ )
        {
            var hint = hints[hintIndex];
            // UIKeyCap.Draw mengembalikan lebar kotak tombol, jadi kursor bisa langsung maju sebesar itu + jaraknya.
            for ( var keyIndex = 0; keyIndex < hint.Keys.Length; keyIndex++ )
            {
                cursorX += UIKeyCap.Draw(spriteBatch, pixelTexture, font, hint.Keys[keyIndex], new Vector2(cursorX, position.Y));
                cursorX += KeyGapPx;
            }

            // Sama seperti di Width: ganti jarak tombol terakhir dengan jarak ke nama aksi.
            cursorX += ActionGapPx - KeyGapPx;
            // Teks aksi digeser ke bawah sebesar UIKeyCap.PaddingY agar sejajar dengan huruf di dalam kotak tombol.
            spriteBatch.DrawString(font, hint.Action, new Vector2(cursorX, position.Y + UIKeyCap.PaddingY), actionColor);
            // HintGapPx ikut ditambah di kelompok terakhir, tidak masalah karena tidak ada lagi yang digambar sesudahnya.
            cursorX += font.MeasureString(hint.Action).X + HintGapPx;
        }
    }
}
