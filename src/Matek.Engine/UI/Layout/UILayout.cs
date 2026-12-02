using Matek.Core.UI;

namespace Matek.Engine.UI.Layout;

/**
 * Fungsi bantu tata letak yang dipakai ulang semua layar, supaya rumus "rata tengah" dan
 * "susun ke bawah" tidak ditulis ulang di tiap layar. Semua hasil dibulatkan ke pixel utuh
 * agar teks dan tepi tombol tetap tajam.
 */
public static class UILayout
{
    /**
     * Posisi Y sisi atas sebuah blok agar berada di tengah wadah (mis. layar) secara vertikal.
     * minTop menjaga jarak minimal dari tepi atas agar blok tidak terpotong saat jendela terlalu pendek.
     */
    public static float CenteredTop(float containerHeight, float contentHeight, float minTop = 20f) =>
        MathF.Round(Math.Max(minTop, (containerHeight - contentHeight) * 0.5f));

    /**
     * Tinggi total sebuah kolom berisi itemCount item yang sama tinggi dengan jarak gap di antaranya.
     * Jarak hanya ada di sela-sela item, jadi jumlahnya (itemCount - 1).
     */
    public static float ColumnHeight(int itemCount, float itemHeight, float gap) =>
        itemCount <= 0 ? 0f : (itemCount * itemHeight) + ((itemCount - 1) * gap);

    /**
     * Mengisi kotak-kotak untuk kolom item berukuran sama: rata tengah terhadap centerX, dimulai dari top ke bawah.
     * Hasil ditulis ke array milik pemanggil (bukan array baru) agar tidak memesan memori setiap frame.
     */
    public static void ArrangeColumn(RectI[] output, float centerX, float top, int itemWidth, int itemHeight, int gap)
    {
        int left = (int)MathF.Round(centerX - (itemWidth * 0.5f));
        int firstTop = (int)MathF.Round(top);
        for (int itemIndex = 0; itemIndex < output.Length; itemIndex++)
        {
            output[itemIndex] = new RectI(left, firstTop + (itemIndex * (itemHeight + gap)), itemWidth, itemHeight);
        }
    }
}
