using Microsoft.Xna.Framework;
using Pralaya.Core.UI;
using Pralaya.Engine.Input;

namespace Pralaya.Engine.UI.Layout;

/**
 * Fungsi bantu tata letak yang dipakai ulang semua layar, supaya rumus "rata tengah" dan
 * "susun ke bawah" tidak ditulis ulang di tiap layar. Semua hasil dibulatkan ke pixel utuh
 * agar teks dan tepi tombol tetap tajam.
 *
 * Alasan pemisahan & `static class`: dipisah ke kelas tersendiri di Engine/UI/Layout dan dibuat `static` karena hanya
 * berisi fungsi matematika tata letak dan hit-test murni tanpa menyimpan state UI, sekaligus menjembatani `RectI` (Core)
 * dengan `InputRouter` dan `Point` (Engine).
 *
 * Konteks: dipanggil di fase `Update()` oleh `MenuButtonList`, `UITabBar`, `SettingsScreen`, dan layar menu lainnya
 * untuk menghitung kotak tombol/baris serta mendeteksi item mana yang ditunjuk atau diklik mouse.
 *
 * Contoh: `CenteredTop(720, 116)` menghasilkan `302f`; `ArrangeColumn(rects, 640, 302, 300, 32, 10)` mengisi
 * 3 kotak `RectI` selebar 300 px di X=490 dengan Y berurutan 302, 344, dan 386.
 */
public static class UILayout
{
    /**
     * Posisi Y sisi atas sebuah blok agar berada di tengah wadah (mis. layar) secara vertikal.
     * minTop menjaga jarak minimal dari tepi atas agar blok tidak terpotong saat jendela terlalu pendek.
     */
    public static float CenteredTop(float containerHeight, float contentHeight, float minTop = 20f) =>
        MathF.Round(Math.Max(minTop, ( containerHeight - contentHeight ) * 0.5f));

    /**
     * Tinggi total sebuah kolom berisi itemCount item yang sama tinggi dengan jarak gap di antaranya.
     * Jarak hanya ada di sela-sela item, jadi jumlahnya (itemCount - 1).
     */
    public static float ColumnHeight(int itemCount, float itemHeight, float gap) =>
        itemCount <= 0 ? 0f : ( itemCount * itemHeight ) + ( ( itemCount - 1 ) * gap );

    /**
     * Mengisi kotak-kotak untuk kolom item berukuran sama: rata tengah terhadap centerX, dimulai dari top ke bawah.
     * Parameter output adalah array milik pemanggil yang diisi di tempat (in-place) bukan mengembalikan array baru,
     * agar pemanggilan berulang di dalam Update/Draw tidak memesan memori baru setiap frame.
     */
    public static void ArrangeColumn(RectI[] output, float centerX, float top, int itemWidth, int itemHeight, int gap)
    {
        var left = ( int )MathF.Round(centerX - ( itemWidth * 0.5f ));
        var firstTop = ( int )MathF.Round(top);
        for ( var itemIndex = 0; itemIndex < output.Length; itemIndex++ )
        {
            output[itemIndex] = new RectI(left, firstTop + ( itemIndex * ( itemHeight + gap ) ), itemWidth, itemHeight);
        }
    }

    /**
     * Seperti ArrangeColumn tetapi disusun ke samping (kiri ke kanan), rata tengah terhadap centerX.
     * Lebar total = (jumlah item * lebar) + (jumlah jarak * gap); dipakai untuk deretan tab.
     */
    public static void ArrangeRow(RectI[] output, float centerX, float top, int itemWidth, int itemHeight, int gap)
    {
        var totalWidth = ColumnHeight(output.Length, itemWidth, gap);
        var firstLeft = ( int )MathF.Round(centerX - ( totalWidth * 0.5f ));
        var rowTop = ( int )MathF.Round(top);
        for ( var itemIndex = 0; itemIndex < output.Length; itemIndex++ )
        {
            output[itemIndex] = new RectI(firstLeft + ( itemIndex * ( itemWidth + gap ) ), rowTop, itemWidth, itemHeight);
        }
    }

    /**
     * Mencari kotak mana yang sedang ditunjuk atau diklik mouse, atau mengembalikan -1 jika tidak ada.
     * Hanya aktif saat mouse benar-benar bergerak atau diklik, agar kursor yang diam tidak mengganggu navigasi keyboard/stick.
     */
    public static int FindPointerIndex(RectI[] rects, InputRouter inputRouter)
    {
        /**
         * Jika mouse diam dan tidak diklik, abaikan saja. Tanpa pengecekan ini, kursor yang kebetulan diam
         * di atas satu item akan terus memaksa pilihan kembali ke item itu saat pemain menekan tombol panah.
         */
        if ( !inputRouter.HasMouseMoved && !inputRouter.IsLeftClickJustPressed )
        {
            return -1;
        }

        return FindContainingIndex(rects, inputRouter.MousePosition);
    }

    // Mencari kotak yang berisi titik point (mis. posisi mouse), tanpa syarat mouse bergerak; -1 jika tidak ada.
    public static int FindContainingIndex(RectI[] rects, Point point)
    {
        for ( var itemIndex = 0; itemIndex < rects.Length; itemIndex++ )
        {
            if ( rects[itemIndex].Contains(point.X, point.Y) )
            {
                return itemIndex;
            }
        }

        return -1;
    }
}
