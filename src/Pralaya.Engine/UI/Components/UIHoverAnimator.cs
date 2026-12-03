namespace Pralaya.Engine.UI.Components;

/**
 * Penyimpan animasi "sorotan" untuk deretan item (tombol atau tab): tiap item punya angka 0..1
 * yang bergerak halus menuju 1 saat item dipilih/di-hover dan kembali ke 0 saat tidak. Tanpa ini,
 * perpindahan pilihan terasa patah (langsung ganti); dengan angka ini warna dan ukuran bisa meluncur.
 * Dibuat sekali (array tetap) sehingga tidak memesan memori baru saat game berjalan.
 *
 * Alasan pemisahan & `sealed class`: logika transisi angka 0..1 dipisah menjadi komponen reusable (dipakai oleh
 * `MenuButtonList`, `UITabBar`, dan `SettingsScreen` untuk sorotan baris, saklar, maupun tombol APPLY)
 * agar rumus easing tidak ditulis berulang di setiap komponen UI.
 *
 * Konteks: diperbarui setiap frame di `Draw()` atau `Update()` sebelum membaca nilai `_hover[i]` untuk mewarnai
 * teks/saklar, dan dipanggil `Snap()` saat layar baru dibuka atau tab diganti agar animasi tidak tersisa dari state lama.
 *
 * Contoh: pada menu dengan 3 tombol, jika `selectedIndex` berubah dari 0 ke 1, nilai `animator[1]` bergerak
 * dari 0.0 -> ~0.33 -> ~0.55 -> 1.0 dalam ~0.2 detik, sementara `animator[0]` turun dari 1.0 ke 0.0.
 */
public sealed class UIHoverAnimator
{
    // Kecepatan pendekatan per detik; makin besar makin cepat (10 ~ selesai dalam sekitar 0.2 detik).
    private const float SpeedPerSecond = 12f;
    // Batas selang waktu antar frame (detik) agar lompatan waktu (mis. jendela di-drag) tidak membuat animasi meloncat.
    private const float MaxStepSeconds = 0.1f;

    private readonly float[] _amounts;
    // Nilai tujuan tiap item; diisi otomatis oleh Update(totalSeconds, selectedIndex) atau manual lewat SetTarget.
    private readonly float[] _targets;
    private float _lastSeconds = -1f;

    // Menyiapkan array nilai dan target berukuran tetap (`itemCount`) sekali di awal agar nol alokasi di hot loop.
    public UIHoverAnimator(int itemCount)
    {
        _amounts = new float[itemCount];
        _targets = new float[itemCount];
    }

    // Nilai sorotan item ke-i (0 = diam, 1 = sepenuhnya terpilih).
    public float this[int itemIndex] => _amounts[itemIndex];

    // Mengatur nilai tujuan item tertentu (mis. posisi saklar ON = 1, OFF = 0); nilainya meluncur ke sana saat Update.
    public void SetTarget(int itemIndex, float target) => _targets[itemIndex] = target;

    // Langsung menyamakan nilai dengan tujuannya tanpa animasi (mis. saat berganti tab agar tidak ada sisa animasi lama).
    public void Snap()
    {
        Array.Copy(_targets, _amounts, _amounts.Length);
    }

    // Mode "satu terpilih": item selectedIndex menuju 1, sisanya menuju 0.
    public void Update(float totalSeconds, int selectedIndex)
    {
        for ( var itemIndex = 0; itemIndex < _targets.Length; itemIndex++ )
        {
            _targets[itemIndex] = itemIndex == selectedIndex ? 1f : 0f;
        }

        Update(totalSeconds);
    }

    /**
     * Menggerakkan semua nilai selangkah menuju targetnya. Dipanggil sekali per frame.
     * Parameter `totalSeconds` (waktu total berjalan) dipakai untuk menghitung selang waktu dari frame sebelumnya (`_lastSeconds`)
     * sehingga komponen tidak bergantung pada pemanggil yang harus menghitung delta time sendiri.
     * Rumus 1 - exp(-kecepatan * dt) adalah easing eksponensial: lajunya sama di semua FPS dan tidak pernah melewati target.
     */
    public void Update(float totalSeconds)
    {
        var stepSeconds = _lastSeconds < 0f ? 0f : Math.Clamp(totalSeconds - _lastSeconds, 0f, MaxStepSeconds);
        _lastSeconds = totalSeconds;
        var blend = 1f - MathF.Exp(-SpeedPerSecond * stepSeconds);

        for ( var itemIndex = 0; itemIndex < _amounts.Length; itemIndex++ )
        {
            _amounts[itemIndex] += ( _targets[itemIndex] - _amounts[itemIndex] ) * blend;
        }
    }
}
