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
