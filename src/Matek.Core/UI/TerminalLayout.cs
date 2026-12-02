// StringBuilder ada di System.Text; dipakai untuk menyusun teks tanpa membuat string baru berulang kali.
using System.Text;

// File-scoped namespace: semua tipe di bawah masuk ke Matek.Core.UI.
namespace Matek.Core.UI;

/// <summary>
/// Persegi panjang integer milik Core (pengganti <c>Microsoft.Xna.Framework.Rectangle</c>).
/// Core sengaja tidak mereferensikan MonoGame, jadi punya tipe sendiri; layer Engine
/// mengonversinya ke Rectangle MonoGame saat menggambar.
/// </summary>
/// <remarks>
/// <c>readonly record struct</c>: value type (disimpan di stack/inline, tanpa alokasi heap),
/// immutable, dan compiler otomatis membuat constructor, properti X/Y/Width/Height,
/// Equals/GetHashCode, serta ToString. Cocok untuk data kecil yang sering dibuat per frame.
/// </remarks>
/// <param name="X">Koordinat kiri (piksel).</param>
/// <param name="Y">Koordinat atas (piksel).</param>
/// <param name="Width">Lebar (piksel).</param>
/// <param name="Height">Tinggi (piksel).</param>
public readonly record struct RectI(int X, int Y, int Width, int Height)
{
    /// <summary>
    /// Mengecek apakah titik (mis. posisi mouse) berada di dalam persegi. Dipakai untuk hit-test hover/klik menu.
    /// </summary>
    /// <remarks>
    /// Batas kiri/atas inklusif (&gt;=), batas kanan/bawah eksklusif (&lt;), sama seperti Rectangle MonoGame,
    /// sehingga dua persegi yang bersebelahan tidak sama-sama "memiliki" piksel di garis batasnya.
    /// </remarks>
    /// <returns>True jika titik ada di dalam persegi.</returns>
    public bool Contains(int pointX, int pointY) =>
        pointX >= X && pointX < X + Width && pointY >= Y && pointY < Y + Height;
}

/// <summary>
/// Utilitas tata letak Terminal ASCII tanpa alokasi GC dan pemusatan matematis terhadap viewport.
/// Menggunakan karakter Unicode Box-Drawing (╔═╗║╚╝) dan Block Elements (█░).
/// </summary>
/// <remarks>
/// Semua method <c>Append*</c> menulis ke <see cref="StringBuilder"/> milik pemanggil yang dibuat sekali
/// lalu di-<c>Clear()</c> tiap frame. Dengan begitu Draw() tidak membuat string baru, GC tidak terpicu,
/// dan tidak ada stutter. Karakter Box-Drawing harus ada di TerminalFont (.spritefont), kalau tidak
/// SpriteFont akan melempar exception saat menggambar karakter yang tidak dikenalnya.
/// </remarks>
public static class TerminalLayout
{
    /// <summary>Menghitung posisi panel agar tepat di tengah viewport.</summary>
    /// <param name="viewportWidth">Lebar layar (piksel).</param>
    /// <param name="viewportHeight">Tinggi layar (piksel).</param>
    /// <param name="panelWidth">Lebar panel.</param>
    /// <param name="panelHeight">Tinggi panel.</param>
    /// <returns>Persegi panel yang sudah dipusatkan.</returns>
    public static RectI CenterRect(int viewportWidth, int viewportHeight, int panelWidth, int panelHeight)
    {
        // Sisa ruang (layar - panel) dibagi dua: setengah di kiri/atas, setengah di kanan/bawah.
        // Pembagian integer membulatkan ke bawah, jadi posisi selalu piksel utuh (teks tetap tajam).
        int originX = ( viewportWidth - panelWidth ) / 2;
        int originY = ( viewportHeight - panelHeight ) / 2;
        return new RectI(originX, originY, panelWidth, panelHeight);
    }

    /// <summary>
    /// Menghitung persegi tujuan bergaya CSS <c>object-fit: cover</c> agar gambar selalu memenuhi
    /// seluruh layar di rasio aspek apa pun tanpa gepeng atau garis hitam.
    /// </summary>
    /// <remarks>
    /// Bagian gambar yang melebihi layar akan terpotong (keluar viewport) secara merata di kedua sisi.
    /// </remarks>
    /// <returns>Persegi gambar; bisa lebih besar dari layar dan berkoordinat negatif.</returns>
    public static RectI ComputeCoverRectangle(int viewportWidth, int viewportHeight, int imageWidth, int imageHeight)
    {
        // Guard: ukuran nol/negatif (mis. jendela di-minimize) akan membuat pembagian tidak valid.
        // Kembalikan persegi seukuran layar (dijepit minimal 0) sebagai fallback aman.
        if (viewportWidth <= 0 || viewportHeight <= 0 || imageWidth <= 0 || imageHeight <= 0)
        {
            return new RectI(0, 0, Math.Max(0, viewportWidth), Math.Max(0, viewportHeight));
        }

        // Skala yang dibutuhkan agar lebar pas, dan skala agar tinggi pas.
        // Cast (float) wajib: tanpa itu pembagian int/int akan membuang pecahan (mis. 1920/1080 = 1).
        float scaleX = (float)viewportWidth / imageWidth;
        float scaleY = (float)viewportHeight / imageHeight;
        // "cover" memakai skala TERBESAR agar kedua sisi tertutup (versi "contain" memakai skala terkecil).
        float coverScale = MathF.Max(scaleX, scaleY);

        // Ceiling (bulat ke atas) agar tidak tersisa celah 1 piksel di tepi akibat pembulatan ke bawah.
        int drawWidth = (int)MathF.Ceiling(imageWidth * coverScale);
        int drawHeight = (int)MathF.Ceiling(imageHeight * coverScale);
        // Pusatkan; hasilnya bisa negatif bila gambar lebih besar dari layar (bagian luar terpotong).
        int originX = (viewportWidth - drawWidth) / 2;
        int originY = (viewportHeight - drawHeight) / 2;

        return new RectI(originX, originY, drawWidth, drawHeight);
    }

    /// <summary>
    /// Menulis bar progres ASCII seperti [████████░░░░] langsung ke StringBuilder yang dipakai ulang.
    /// </summary>
    /// <param name="stringBuilder">Buffer tujuan (dibuat sekali oleh pemanggil, bukan per frame).</param>
    /// <param name="normalizedValue">Nilai 0..1 (mis. HP / MaxHP); di luar rentang akan dijepit.</param>
    /// <param name="totalCells">Jumlah sel bar; default 12.</param>
    public static void AppendProgressBar(StringBuilder stringBuilder, float normalizedValue, int totalCells = 12)
    {
        // Clamp agar nilai aneh (negatif atau > 1) tidak membuat bar kelebihan/kekurangan sel.
        float clampedValue = Math.Clamp(normalizedValue, 0f, 1f);
        // Ubah persentase ke jumlah sel terisi; Round agar 0.5 sel dibulatkan ke terdekat.
        int filledCells = ( int )MathF.Round(clampedValue * totalCells);

        stringBuilder.Append('[');
        // Satu karakter per sel: '█' (penuh) untuk sel terisi, '░' (redup) untuk sisanya.
        // Append(char) tidak mengalokasi string, cukup menulis ke buffer internal StringBuilder.
        for ( int cellIndex = 0; cellIndex < totalCells; cellIndex++ )
        {
            stringBuilder.Append(cellIndex < filledCells ? '█' : '░');
        }

        stringBuilder.Append(']');
    }

    /// <summary>Menulis garis atas kotak: ╔═══╗.</summary>
    /// <param name="stringBuilder">Buffer tujuan.</param>
    /// <param name="innerWidth">Jumlah karakter di antara kedua sudut.</param>
    public static void AppendTopBorder(StringBuilder stringBuilder, int innerWidth)
    {
        stringBuilder.Append('╔');
        // Overload Append(char, repeatCount) mengulang karakter tanpa loop manual dan tanpa alokasi.
        stringBuilder.Append('═', innerWidth);
        stringBuilder.Append('╗');
    }

    /// <summary>Menulis garis bawah kotak: ╚═══╝.</summary>
    /// <param name="stringBuilder">Buffer tujuan.</param>
    /// <param name="innerWidth">Jumlah karakter di antara kedua sudut.</param>
    public static void AppendBottomBorder(StringBuilder stringBuilder, int innerWidth)
    {
        stringBuilder.Append('╚');
        stringBuilder.Append('═', innerWidth);
        stringBuilder.Append('╝');
    }

    /// <summary>
    /// Menulis satu baris isi kotak dengan teks di tengah: ║  TEKS  ║. Teks yang terlalu panjang dipotong.
    /// </summary>
    /// <remarks>
    /// <see cref="ReadOnlySpan{T}"/> adalah "jendela" ke data karakter yang sudah ada (string, array, stackalloc).
    /// Memotongnya dengan <c>text[..n]</c> tidak menyalin data, berbeda dengan <c>Substring</c> yang membuat string baru.
    /// </remarks>
    /// <param name="stringBuilder">Buffer tujuan.</param>
    /// <param name="text">Teks isi baris.</param>
    /// <param name="innerWidth">Lebar bagian dalam kotak (tanpa dua karakter ║).</param>
    public static void AppendBoxedLine(StringBuilder stringBuilder, ReadOnlySpan<char> text, int innerWidth)
    {
        stringBuilder.Append('║');
        // Panjang teks yang benar-benar tampil, maksimal selebar kotak.
        int visibleLength = Math.Min(text.Length, innerWidth);
        // Padding kiri = setengah sisa ruang (bulat ke bawah).
        int leftPadding = ( innerWidth - visibleLength ) / 2;
        // Padding kanan = sisa sebenarnya, jadi jika ganjil kelebihan 1 spasi jatuh ke kanan
        // dan total lebar baris selalu tepat innerWidth (garis ║ kanan tetap lurus).
        int rightPadding = innerWidth - visibleLength - leftPadding;

        // Isi spasi kiri hanya jika perlu.
        if ( leftPadding > 0 )
        {
            stringBuilder.Append(' ', leftPadding);
        }

        // Range operator [..visibleLength] = karakter indeks 0 sampai sebelum visibleLength (memotong teks panjang).
        stringBuilder.Append(text[..visibleLength]);

        // Isi spasi kanan hanya jika perlu.
        if ( rightPadding > 0 )
        {
            stringBuilder.Append(' ', rightPadding);
        }

        stringBuilder.Append('║');
    }
}
