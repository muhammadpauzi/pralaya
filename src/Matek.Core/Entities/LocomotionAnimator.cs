using System.Numerics;

namespace Matek.Core.Entities;

/// <summary>
/// Clip animasi lokomosi yang tersedia. Disimpan sebagai byte agar hemat memori.
/// </summary>
public enum LocomotionClip : byte
{
    // Diam di tempat (hanya gerak napas).
    Idle = 0,
    // Berjalan (kecepatan di bawah RunThresholdSpeed).
    Walk = 1,
    // Berlari (kecepatan >= RunThresholdSpeed); ayunan kaki lebih lebar.
    Run = 2
}

/// <summary>
/// Pengontrol animasi lokomosi in-place yang menyinkronkan
/// PlaybackSpeed = currentMoveSpeed / baseWalkSpeed agar kaki tidak meluncur (foot sliding).
/// </summary>
/// <remarks>
/// "In-place" berarti animasi tidak memindahkan karakter; posisi digerakkan oleh simulasi.
/// Agar kaki tampak menapak, kecepatan putar animasi diskalakan sebanding kecepatan gerak nyata.
/// Pose dihasilkan secara prosedural (gelombang sinus), bukan dari keyframe, dan ditulis
/// ke buffer milik pemanggil sehingga tidak ada alokasi per frame.
/// </remarks>
public sealed class LocomotionAnimator
{
    // Kecepatan gerak (m/detik) saat animasi jalan diputar dengan kecepatan normal 1.0x.
    public const float DefaultBaseWalkSpeed = 2.2f;
    // Mulai kecepatan ini (m/detik) clip berganti ke Run. Sama dengan PlayerMoveSpeed default 3.4.
    public const float RunThresholdSpeed = 3.4f;

    // Clip aktif; "private set" agar hanya animator ini yang boleh mengubahnya.
    public LocomotionClip CurrentClip { get; private set; } = LocomotionClip.Idle;
    // Kecepatan referensi yang bisa diatur per karakter (misal zombie lebih lambat).
    public float BaseWalkSpeed { get; set; } = DefaultBaseWalkSpeed;
    // Pengali kecepatan putar animasi (1.0 = normal).
    public float PlaybackSpeed { get; private set; } = 1.0f;
    // Fase siklus animasi dalam radian, selalu di rentang 0..2π (satu siklus langkah penuh).
    public float Phase { get; private set; }
    // Putaran kepala tambahan (radian, sumbu Y) yang di-set dari luar, misal oleh AI.
    public float HeadYawOffset { get; set; }

    /// <summary>
    /// Memilih clip dan memajukan fase animasi berdasarkan kecepatan gerak.
    /// </summary>
    /// <param name="elapsedSeconds">Durasi tick dalam detik.</param>
    /// <param name="currentMoveSpeed">Kecepatan horizontal nyata entitas dalam m/detik.</param>
    public void Update(float elapsedSeconds, float currentMoveSpeed)
    {
        // Di bawah 5 cm/detik dianggap diam (dead zone) agar tidak berkedip antara Idle dan Walk.
        if ( currentMoveSpeed < 0.05f )
        {
            CurrentClip = LocomotionClip.Idle;
            PlaybackSpeed = 1.0f;
            // Fase napas maju 1.2 radian/detik (satu tarikan napas ≈ 2π / 1.2 ≈ 5.2 detik).
            // Modulo MathF.Tau (2π) menjaga angka tetap kecil sehingga presisi float tidak hilang.
            Phase = ( Phase + elapsedSeconds * 1.2f ) % MathF.Tau;
            // Keluar lebih awal (early return) agar logika jalan/lari di bawah tidak dijalankan.
            return;
        }

        // Pilih Run atau Walk berdasarkan ambang kecepatan.
        CurrentClip = currentMoveSpeed >= RunThresholdSpeed
            ? LocomotionClip.Run
            : LocomotionClip.Walk;

        // Skala kecepatan animasi mengikuti kecepatan gerak nyata di dunia 3D.
        // MathF.Max(0.01f, ...) mencegah pembagian dengan nol bila BaseWalkSpeed di-set 0.
        PlaybackSpeed = currentMoveSpeed / MathF.Max(0.01f, BaseWalkSpeed);
        // 4.5 radian/detik pada PlaybackSpeed 1.0: satu siklus 2 langkah ≈ 1.4 detik.
        // Angka ini dikalibrasi agar panjang langkah cocok dengan 2.2 m/detik.
        Phase = ( Phase + elapsedSeconds * PlaybackSpeed * 4.5f ) % MathF.Tau;
    }

    /// <summary>
    /// Menulis rotasi lokal tiap tulang untuk pose saat ini.
    /// </summary>
    /// <param name="outputLocalRotations">
    /// Buffer milik pemanggil sepanjang minimal <see cref="Skeleton19.BoneCount"/>.
    /// <c>Span&lt;T&gt;</c> adalah "jendela" ke memori yang sudah ada, jadi tidak ada salinan/alokasi.
    /// </param>
    public void EvaluatePose(Span<Quaternion> outputLocalRotations)
    {
        // Reset semua tulang ke Identity (rest pose) dulu; di bawah hanya tulang yang bergerak ditimpa.
        for ( int boneIndex = 0; boneIndex < Skeleton19.BoneCount; boneIndex++ )
        {
            outputLocalRotations[boneIndex] = Quaternion.Identity;
        }

        if ( CurrentClip == LocomotionClip.Idle )
        {
            // Napas: dada mengangguk maju-mundur di sumbu X sebesar ±0.02 rad (≈ ±1.1 derajat).
            float breathingAngle = MathF.Sin(Phase) * 0.02f;
            outputLocalRotations[Skeleton19.Chest] = Quaternion.CreateFromAxisAngle(Vector3.UnitX, breathingAngle);
        }
        else
        {
            // Amplitudo ayunan paha: lari 0.65 rad (≈ 37°), jalan 0.40 rad (≈ 23°).
            float strideAmplitude = CurrentClip == LocomotionClip.Run ? 0.65f : 0.40f;
            // Sinus memberi ayunan maju-mundur yang halus dan berulang setiap 2π fase.
            float swingAngle = MathF.Sin(Phase) * strideAmplitude;
            // Lutut hanya menekuk satu arah, jadi bagian negatif sinus dipotong dengan Max(0, ...).
            // Kaki kiri menekuk di setengah siklus yang berlawanan dengan kaki kanan. 0.55 rad ≈ 31°.
            float leftKneeBend = MathF.Max(0f, -MathF.Sin(Phase)) * 0.55f;
            float rightKneeBend = MathF.Max(0f, MathF.Sin(Phase)) * 0.55f;

            // Paha kiri dan kanan berayun berlawanan arah (tanda + dan -) di sumbu X (pitch).
            outputLocalRotations[Skeleton19.Thigh_L] = Quaternion.CreateFromAxisAngle(Vector3.UnitX, swingAngle);
            outputLocalRotations[Skeleton19.Thigh_R] = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -swingAngle);
            // Betis menekuk sesuai fase masing-masing kaki.
            outputLocalRotations[Skeleton19.Calf_L] = Quaternion.CreateFromAxisAngle(Vector3.UnitX, leftKneeBend);
            outputLocalRotations[Skeleton19.Calf_R] = Quaternion.CreateFromAxisAngle(Vector3.UnitX, rightKneeBend);
            // Lengan berayun berlawanan dengan kaki di sisi yang sama (seperti manusia asli),
            // dengan 70% amplitudo kaki agar tidak berlebihan.
            outputLocalRotations[Skeleton19.UpperArm_L] = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -swingAngle * 0.7f);
            outputLocalRotations[Skeleton19.UpperArm_R] = Quaternion.CreateFromAxisAngle(Vector3.UnitX, swingAngle * 0.7f);
        }

        // Putaran kepala prosedural (dipakai misalnya saat bot IdleWatch mengawasi belakang).
        // Hanya diterapkan bila offset cukup besar (> 0.001 rad) agar tidak menghitung quaternion sia-sia.
        if ( MathF.Abs(HeadYawOffset) > 0.001f )
        {
            // Sumbu Y = menoleh kiri/kanan.
            outputLocalRotations[Skeleton19.Head] = Quaternion.CreateFromAxisAngle(Vector3.UnitY, HeadYawOffset);
        }
    }
}
