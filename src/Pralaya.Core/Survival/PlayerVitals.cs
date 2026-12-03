// Semua tipe di file ini masuk ke namespace Pralaya.Core.Survival.
namespace Pralaya.Core.Survival;

/**
 * Kondisi tubuh pemain selain nyawa (nyawa tetap di SimEntity.Health): kenyang, minum, dan stamina, semuanya 0..100.
 * Kenapa dipisah: dipisah dari SimEntity dan PlayerSurvival agar logika metabolisme mudah diuji terpisah dan tidak mengotori SimEntity
 * yang juga dipakai oleh zombie.
 * Konteks: dimiliki oleh `PlayerSurvival.Vitals`, diperbarui tiap frame lewat `PlayerSurvival.Update`, dan dibaca oleh `HudRenderer` untuk bar HUD.
 * 100 = penuh/aman, 0 = habis. Laju perubahan sengaja ditulis langsung di kode (konsep awal, bukan dari JSON)
 * dan dihitung per DETIK memakai elapsedSeconds, jadi hasilnya sama di 30 FPS maupun 144 FPS.
 * Angka dibuat cepat agar mudah dites: kenyang habis ~12 menit, minum ~8 menit.
 * Contoh: saat `Hunger = 20` (di bawah `LowThreshold = 25`), stamina pulih separuh lebih lambat (`5/detik`); jika makan item dengan `Hunger = 30`, `Restore(30, 0)` menaikkan kenyang menjadi `50`.
 */
public sealed class PlayerVitals
{
    public const float Maximum = 100f;
    // Pengurangan per detik (100 / detik sampai habis).
    public const float HungerDrainPerSecond = Maximum / 720f;
    public const float ThirstDrainPerSecond = Maximum / 480f;
    // Stamina: berkurang saat lari, pulih saat tidak lari; pulih separuh lebih lambat saat lapar/haus.
    public const float SprintDrainPerSecond = 15f;
    public const float StaminaRegenPerSecond = 10f;
    // Duduk (beristirahat) memulihkan stamina dua kali lebih cepat.
    public const float RestingRegenMultiplier = 2f;
    // Di bawah batas ini pemain dianggap lapar/haus (pulihnya stamina melambat, HUD memberi peringatan).
    public const float LowThreshold = 25f;
    // Setelah stamina habis, lari baru boleh lagi saat stamina kembali ke angka ini (mencegah lari putus-putus).
    public const float SprintRecoverThreshold = 25f;
    // Nyawa berkurang per detik untuk tiap kebutuhan yang habis (lapar dan haus bisa bertumpuk).
    public const float StarvingDamagePerSecond = 0.5f;
    // Nyawa pulih pelan saat kenyang DAN minum di atas angka ini.
    public const float WellFedThreshold = 60f;
    public const float WellFedHealPerSecond = 0.2f;

    public float Hunger { get; private set; } = Maximum;
    public float Thirst { get; private set; } = Maximum;
    public float Stamina { get; private set; } = Maximum;
    // True setelah stamina habis sampai pulih ke SprintRecoverThreshold.
    public bool IsExhausted { get; private set; }

    public bool CanSprint => !IsExhausted && Stamina > 0f;

    // Mengembalikan semua nilai ke penuh (mulai ulang).
    public void Reset()
    {
        Hunger = Maximum;
        Thirst = Maximum;
        Stamina = Maximum;
        IsExhausted = false;
    }

    /**
     * Memajukan kondisi tubuh sebesar elapsedSeconds. isSprinting = pemain sedang lari (sudah dicek CanSprint oleh pemanggil),
     * isResting = pemain sedang duduk.
     * Sengaja mengembalikan perubahan nyawa (float) alih-alih memodifikasi SimEntity.Health secara langsung,
     * agar PlayerVitals tetap terisolasi dan tidak bergantung pada SimEntity.
     */
    public float Update(float elapsedSeconds, bool isSprinting, bool isResting = false)
    {
        Hunger = Math.Max(0f, Hunger - ( HungerDrainPerSecond * elapsedSeconds ));
        Thirst = Math.Max(0f, Thirst - ( ThirstDrainPerSecond * elapsedSeconds ));

        if ( isSprinting )
        {
            Stamina = Math.Max(0f, Stamina - ( SprintDrainPerSecond * elapsedSeconds ));
            IsExhausted |= Stamina <= 0f;
        }
        else
        {
            var regen = Hunger < LowThreshold || Thirst < LowThreshold ? StaminaRegenPerSecond * 0.5f : StaminaRegenPerSecond;
            regen *= isResting ? RestingRegenMultiplier : 1f;
            Stamina = Math.Min(Maximum, Stamina + ( regen * elapsedSeconds ));
            IsExhausted &= Stamina < SprintRecoverThreshold;
        }

        var healthDelta = 0f;
        if ( Hunger <= 0f )
        {
            healthDelta -= StarvingDamagePerSecond;
        }

        if ( Thirst <= 0f )
        {
            healthDelta -= StarvingDamagePerSecond;
        }

        if ( Hunger >= WellFedThreshold && Thirst >= WellFedThreshold )
        {
            healthDelta += WellFedHealPerSecond;
        }

        return healthDelta * elapsedSeconds;
    }

    // Efek makan/minum dari item: menambahkan `hunger` dan `thirst` lalu mengunci nilainya di rentang 0..100.
    // Dipanggil oleh PlayerSurvival.Complete saat aksi UseItem selesai.
    public void Restore(float hunger, float thirst)
    {
        Hunger = Math.Clamp(Hunger + hunger, 0f, Maximum);
        Thirst = Math.Clamp(Thirst + thirst, 0f, Maximum);
    }
}
