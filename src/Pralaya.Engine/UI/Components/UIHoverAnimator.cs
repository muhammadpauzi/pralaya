namespace Matek.Engine.UI.Components;

/**
 * Penyimpan animasi "sorotan" untuk deretan item (tombol atau tab): tiap item punya angka 0..1
 * yang bergerak halus menuju 1 saat item dipilih/di-hover dan kembali ke 0 saat tidak. Tanpa ini,
 * perpindahan pilihan terasa patah (langsung ganti); dengan angka ini warna dan ukuran bisa meluncur.
 * Dibuat sekali (array tetap) sehingga tidak memesan memori baru saat game berjalan.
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
