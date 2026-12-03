// Semua tipe di file ini masuk ke namespace Pralaya.Core.UI.
namespace Pralaya.Core.UI;

/**
 * Kondisi menu radial bertingkat (tanpa gambar/GPU) supaya logika arah dan tingkatnya bisa diuji:
 * cincin utama (Depth 0) dan satu cincin anak (Depth 1) untuk entri yang punya sub-menu.
 * Kenapa dipisah: memisahkan matematika sudut/sektor dan state kedalaman menu dari `RadialMenu` di Engine yang menggambar kartu dan mengeksekusi aksi.
 * Konteks: dipegang oleh layar gameplay/inventory di Engine saat pemain menahan `LB` / `Q`; menerima arah stik kanan/mouse lewat `IndexFromDirection` atau D-Pad lewat `Step`.
 * Entri 0 ada di atas, lalu searah jarum jam. Isi entri (teks, aksi) diurus pemanggil di Engine.
 * Contoh: pada 8 entri, `IndexFromDirection(0f, -1f, 8)` (tepat ke atas) mengembalikan `0`, sedangkan `IndexFromDirection(1f, 0f, 8)` (ke kanan) mengembalikan `2`.
 */
public sealed class RadialMenuState
{
    public bool IsOpen { get; private set; }
    // 0 = cincin utama, 1 = cincin anak.
    public int Depth { get; private set; }
    // Entri yang sedang ditunjuk stik/mouse/panah (-1 = belum ada).
    public int HoveredIndex { get; private set; } = -1;

    public void Open()
    {
        IsOpen = true;
        Depth = 0;
        HoveredIndex = -1;
    }

    public void Close()
    {
        IsOpen = false;
        Depth = 0;
        HoveredIndex = -1;
    }

    // Masuk ke cincin anak; pilihan direset agar entri anak tidak langsung terpilih tanpa sengaja.
    public void EnterChild()
    {
        Depth = 1;
        HoveredIndex = -1;
    }

    // Kembali satu tingkat. Mengembalikan false jika sudah di cincin utama (pemanggil lalu menutup menu).
    public bool Back()
    {
        if ( Depth == 0 )
        {
            return false;
        }

        Depth = 0;
        HoveredIndex = -1;
        return true;
    }

    public void Hover(int index) => HoveredIndex = index;

    // Geser pilihan satu entri (panah/D-pad kiri-kanan), berputar di ujung.
    public void Step(int delta, int count)
    {
        if ( count <= 0 )
        {
            return;
        }

        HoveredIndex = HoveredIndex < 0
            ? ( delta > 0 ? 0 : count - 1 )
            : ( ( HoveredIndex + delta ) % count + count ) % count;
    }

    /**
     * Entri yang ditunjuk arah (x ke kanan, y ke BAWAH seperti koordinat layar). Sudut dihitung dari atas searah jarum jam,
     * lalu digeser setengah sektor supaya entri 0 menempati sektor yang berpusat tepat di atas.
     */
    public static int IndexFromDirection(float x, float y, int count)
    {
        if ( count <= 0 || ( x == 0f && y == 0f ) )
        {
            return -1;
        }

        var angle = MathF.Atan2(x, -y);
        if ( angle < 0f )
        {
            angle += MathF.Tau;
        }

        var sector = MathF.Tau / count;
        return ( int )( ( angle + ( sector * 0.5f ) ) / sector ) % count;
    }

    // Arah (x kanan, y bawah, panjang 1) titik tengah entri index: kebalikan IndexFromDirection, dipakai untuk menata kartu.
    public static (float X, float Y) DirectionOf(int index, int count)
    {
        var angle = index * MathF.Tau / count;
        return (MathF.Sin(angle), -MathF.Cos(angle));
    }
}
