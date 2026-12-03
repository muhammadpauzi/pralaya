// Semua tipe di file ini masuk ke namespace Pralaya.Core.UI.
namespace Pralaya.Core.UI;

/**
 * Bentuk persegi panjang berbasis bilangan bulat milik Core (pengganti Rectangle milik MonoGame).
 * Kenapa dipisah: Core sengaja tidak memakai MonoGame agar tetap murni logika; bagian Engine nanti mengubahnya
 * ke Rectangle MonoGame saat menggambar.
 * Konteks: dipakai oleh helper layout dan hit-testing UI di Core, lalu dikonversi ke `Microsoft.Xna.Framework.Rectangle` di `Pralaya.Engine`.
 * Tipe "readonly record struct" membuatnya ringan dan isinya tidak berubah setelah dibuat, cocok untuk data kecil yang sering dipakai tiap frame.
 * Contoh: `new RectI(10, 20, 100, 40).Contains(10, 20)` bernilai `true`, sedangkan `Contains(110, 20)` bernilai `false`.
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
