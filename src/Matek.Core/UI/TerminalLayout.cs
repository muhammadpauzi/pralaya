// StringBuilder dipakai untuk menyusun teks panjang tanpa membuat string baru berulang kali.
using System.Text;

// Semua tipe di file ini masuk ke namespace Matek.Core.UI.
namespace Matek.Core.UI;

/**
 * Bentuk persegi panjang berbasis bilangan bulat milik Core (pengganti Rectangle milik MonoGame).
 * Core sengaja tidak memakai MonoGame agar tetap murni logika; bagian Engine nanti mengubahnya
 * ke Rectangle MonoGame saat menggambar. Tipe "readonly record struct" membuatnya ringan dan
 * isinya tidak berubah setelah dibuat, cocok untuk data kecil yang sering dipakai tiap frame.
 */
public readonly record struct RectI(int X, int Y, int Width, int Height)
{
    /**
     * Mengecek apakah titik (misalnya posisi kursor mouse) berada di dalam persegi ini.
     * Batas kiri dan atas ikut dihitung (>=), sedangkan batas kanan dan bawah tidak (<),
     * sama seperti aturan MonoGame agar dua kotak yang bersebelahan tidak berebut piksel perbatasan.
     */
    public bool Contains(int pointX, int pointY) =>
        pointX >= X && pointX < X + Width && pointY >= Y && pointY < Y + Height;
}

/**
 * Alat bantu tata letak Terminal ASCII tanpa memesan memori baru saat layar digambar,
 * sekaligus perhitungan posisi tengah terhadap ukuran layar.
 * Memakai karakter bingkai Unicode (╔═╗║╚╝) dan balok progres (█░).
 * Semua method Append* menulis ke StringBuilder yang dibuat sekali lalu dikosongkan tiap frame,
 * sehingga game berjalan mulus. Pastikan karakter bingkai ini terdaftar di TerminalFont.
 */
public static class TerminalLayout
{
    // Menghitung posisi (X, Y) agar sebuah panel berada tepat di tengah layar.
    public static RectI CenterRect(int viewportWidth, int viewportHeight, int panelWidth, int panelHeight)
    {
        /**
         * Sisa ruang kosong (layar dikurangi panel) dibagi dua agar kiri-kanan dan atas-bawah seimbang.
         * Pembagian bilangan bulat menghasilkan koordinat piksel utuh supaya teks tetap tajam.
         */
        int originX = ( viewportWidth - panelWidth ) / 2;
        int originY = ( viewportHeight - panelHeight ) / 2;
        return new RectI(originX, originY, panelWidth, panelHeight);
    }

    /**
     * Menghitung ukuran dan posisi gambar agar selalu memenuhi seluruh layar di rasio aspek apa pun
     * (mirip CSS "object-fit: cover"), tanpa gambar menjadi gepeng atau menyisakan garis hitam.
     * Bagian gambar yang melebihi ukuran layar akan terpotong merata di kedua sisi.
     */
    public static RectI ComputeCoverRectangle(int viewportWidth, int viewportHeight, int imageWidth, int imageHeight)
    {
        /**
         * Jika ukuran layar atau gambar 0/negatif (misalnya jendela sedang di-minimize),
         * kembalikan ukuran layar apa adanya sebagai pengaman agar tidak terjadi pembagian dengan nol.
         */
        if (viewportWidth <= 0 || viewportHeight <= 0 || imageWidth <= 0 || imageHeight <= 0)
        {
            return new RectI(0, 0, Math.Max(0, viewportWidth), Math.Max(0, viewportHeight));
        }

        /**
         * Hitung skala untuk mencocokkan lebar dan skala untuk mencocokkan tinggi.
         * Konversi ke (float) wajib dilakukan agar angka pecahannya tidak hilang terpotong.
         */
        float scaleX = (float)viewportWidth / imageWidth;
        float scaleY = (float)viewportHeight / imageHeight;
        // Untuk mode "cover", pilih skala TERBESAR supaya seluruh layar tertutup penuh.
        float coverScale = MathF.Max(scaleX, scaleY);

        // Bulatkan ke atas agar tidak ada celah 1 piksel di tepi layar.
        int drawWidth = (int)MathF.Ceiling(imageWidth * coverScale);
        int drawHeight = (int)MathF.Ceiling(imageHeight * coverScale);
        // Pusatkan gambar; koordinat bisa negatif jika gambar lebih besar dari layar.
        int originX = (viewportWidth - drawWidth) / 2;
        int originY = (viewportHeight - drawHeight) / 2;

        return new RectI(originX, originY, drawWidth, drawHeight);
    }

    /**
     * Menulis bar progres ASCII seperti [████████░░░░] ke StringBuilder milik pemanggil.
     * Nilai normalizedValue (0..1, misalnya HP / MaxHP) di luar rentang akan dijepit ke 0..1.
     */
    public static void AppendProgressBar(StringBuilder stringBuilder, float normalizedValue, int totalCells = 12)
    {
        // Jaga agar nilai di bawah 0 atau di atas 1 tidak membuat panjang bar menjadi kacau.
        float clampedValue = Math.Clamp(normalizedValue, 0f, 1f);
        // Ubah persentase menjadi jumlah kotak yang terisi, dibulatkan ke angka terdekat.
        int filledCells = ( int )MathF.Round(clampedValue * totalCells);

        stringBuilder.Append('[');
        /**
         * Tulis satu karakter per kotak: '█' untuk yang terisi dan '░' untuk sisanya.
         * Menulis satu per satu dengan Append(char) tidak membuat teks sementara baru di memori.
         */
        for ( int cellIndex = 0; cellIndex < totalCells; cellIndex++ )
        {
            stringBuilder.Append(cellIndex < filledCells ? '█' : '░');
        }

        stringBuilder.Append(']');
    }

    // Menulis garis bingkai bagian atas kotak: ╔═══╗.
    public static void AppendTopBorder(StringBuilder stringBuilder, int innerWidth)
    {
        stringBuilder.Append('╔');
        // Append(char, jumlah) mengulang karakter '═' tanpa perlu menulis loop manual.
        stringBuilder.Append('═', innerWidth);
        stringBuilder.Append('╗');
    }

    // Menulis garis bingkai bagian bawah kotak: ╚═══╝.
    public static void AppendBottomBorder(StringBuilder stringBuilder, int innerWidth)
    {
        stringBuilder.Append('╚');
        stringBuilder.Append('═', innerWidth);
        stringBuilder.Append('╝');
    }

    /**
     * Menulis satu baris isi kotak dengan teks rata tengah: ║  TEKS  ║.
     * Jika teks lebih panjang dari lebar dalam kotak (innerWidth), teks akan dipotong.
     * Parameter ReadOnlySpan<char> memungkinkan pemotongan teks tanpa menyalin memori baru.
     */
    public static void AppendBoxedLine(StringBuilder stringBuilder, ReadOnlySpan<char> text, int innerWidth)
    {
        stringBuilder.Append('║');
        // Panjang teks yang benar-benar muat dan akan ditampilkan.
        int visibleLength = Math.Min(text.Length, innerWidth);
        // Spasi kiri = setengah sisa ruang.
        int leftPadding = ( innerWidth - visibleLength ) / 2;
        /**
         * Spasi kanan = sisa ruang sebenarnya, sehingga jika sisa ruangnya ganjil,
         * kelebihan 1 spasi masuk ke kanan dan garis ║ kanan tetap sejajar lurus.
         */
        int rightPadding = innerWidth - visibleLength - leftPadding;

        // Tambahkan spasi kiri jika memang ada ruang kosong.
        if ( leftPadding > 0 )
        {
            stringBuilder.Append(' ', leftPadding);
        }

        // Ambil potongan teks dari awal sampai visibleLength saja.
        stringBuilder.Append(text[..visibleLength]);

        // Tambahkan spasi kanan jika memang ada ruang kosong.
        if ( rightPadding > 0 )
        {
            stringBuilder.Append(' ', rightPadding);
        }

        stringBuilder.Append('║');
    }
}
