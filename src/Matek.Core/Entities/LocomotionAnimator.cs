using System.Numerics;

namespace Matek.Core.Entities;

/**
 * Pilihan jenis gerakan animasi yang tersedia.
 * Disimpan sebagai byte (1 byte) agar hemat memori.
 */
public enum LocomotionClip : byte
{
    // Diam di tempat (hanya ada gerakan napas ringan).
    Idle = 0,
    // Berjalan (saat kecepatan di bawah batas lari).
    Walk = 1,
    // Berlari (saat kecepatan mencapai batas lari atau lebih); ayunan kaki lebih lebar.
    Run = 2
}

/**
 * Pengatur animasi gerak karakter yang menyesuaikan kecepatan putar animasi dengan
 * kecepatan gerak asli di dunia game, supaya kaki karakter tidak terlihat meluncur di tanah.
 *
 * Animasi ini tidak memindahkan posisi karakter (perpindahan diurus oleh simulasi).
 * Pose tubuh dihitung langsung memakai rumus gelombang sinus dan ditulis ke wadah
 * yang sudah ada, sehingga tidak membebani memori saat layar digambar setiap frame.
 */
public sealed class LocomotionAnimator
{
    // Kecepatan gerak (meter/detik) saat animasi jalan diputar dengan kecepatan normal 1.0x.
    public const float DefaultBaseWalkSpeed = 2.2f;
    // Mulai kecepatan ini (meter/detik), animasi berganti menjadi berlari.
    public const float RunThresholdSpeed = 3.4f;

    // Animasi yang sedang aktif; hanya kelas ini yang boleh mengubah nilainya.
    public LocomotionClip CurrentClip { get; private set; } = LocomotionClip.Idle;
    // Kecepatan jalan acuan yang bisa diatur per karakter (misalnya zombie lebih lambat).
    public float BaseWalkSpeed { get; set; } = DefaultBaseWalkSpeed;
    // Pengali kecepatan putar animasi (1.0 berarti kecepatan normal).
    public float PlaybackSpeed { get; private set; } = 1.0f;
    // Posisi siklus langkah saat ini dalam satuan radian (dari 0 sampai 2π untuk satu siklus penuh).
    public float Phase { get; private set; }
    // Tambahan putaran kepala ke kiri/kanan (radian) yang bisa diatur dari luar, misalnya oleh AI.
    public float HeadYawOffset { get; set; }

    /**
     * Memilih jenis animasi dan memajukan siklus langkah berdasarkan kecepatan gerak.
     * elapsedSeconds adalah lama waktu berlalu (detik), currentMoveSpeed adalah kecepatan datar (m/detik).
     */
    public void Update(float elapsedSeconds, float currentMoveSpeed)
    {
        // Jika kecepatan di bawah 5 cm/detik dianggap diam agar animasi tidak berkedip antara diam dan jalan.
        if ( currentMoveSpeed < 0.05f )
        {
            CurrentClip = LocomotionClip.Idle;
            PlaybackSpeed = 1.0f;
            /**
             * Siklus napas maju 1.2 radian per detik (satu tarikan napas penuh sekitar 5.2 detik).
             * Sisa bagi dengan 2π (Tau) menjaga angkanya tetap kecil agar hitungan tetap akurat.
             */
            Phase = ( Phase + elapsedSeconds * 1.2f ) % MathF.Tau;
            // Langsung berhenti di sini agar logika jalan atau lari di bawah tidak ikut dijalankan.
            return;
        }

        // Pilih animasi berlari atau berjalan berdasarkan batas kecepatan.
        CurrentClip = currentMoveSpeed >= RunThresholdSpeed
            ? LocomotionClip.Run
            : LocomotionClip.Walk;

        /**
         * Sesuaikan kecepatan animasi dengan kecepatan gerak asli di dunia 3D.
         * MathF.Max(0.01f, ...) mencegah pembagian dengan angka nol jika BaseWalkSpeed bernilai 0.
         */
        PlaybackSpeed = currentMoveSpeed / MathF.Max(0.01f, BaseWalkSpeed);
        /**
         * Maju 4.5 radian/detik pada kecepatan normal: satu siklus 2 langkah butuh sekitar 1.4 detik.
         * Angka ini sudah disesuaikan agar panjang langkah cocok dengan kecepatan 2.2 m/detik.
         */
        Phase = ( Phase + elapsedSeconds * PlaybackSpeed * 4.5f ) % MathF.Tau;
    }

    /**
     * Menghitung rotasi tiap tulang untuk pose saat ini dan menuliskannya ke wadah hasil.
     * Parameter outputLocalRotations adalah jendela langsung ke array milik pemanggil
     * (minimal sepanjang Skeleton19.BoneCount) sehingga tidak ada pembuatan memori baru.
     */
    public void EvaluatePose(Span<Quaternion> outputLocalRotations)
    {
        // Reset semua tulang ke posisi netral (tanpa putaran) dulu sebelum mengisi tulang yang bergerak.
        for ( int boneIndex = 0; boneIndex < Skeleton19.BoneCount; boneIndex++ )
        {
            outputLocalRotations[boneIndex] = Quaternion.Identity;
        }

        if ( CurrentClip == LocomotionClip.Idle )
        {
            // Gerakan napas: dada mengangguk pelan maju-mundur sebesar ±0.02 radian (sekitar 1.1 derajat).
            float breathingAngle = MathF.Sin(Phase) * 0.02f;
            outputLocalRotations[Skeleton19.Chest] = Quaternion.CreateFromAxisAngle(Vector3.UnitX, breathingAngle);
        }
        else
        {
            // Lebar ayunan paha: saat berlari sekitar 37 derajat (0.65 rad), saat berjalan sekitar 23 derajat (0.40 rad).
            float strideAmplitude = CurrentClip == LocomotionClip.Run ? 0.65f : 0.40f;
            // Gelombang sinus menghasilkan ayunan maju-mundur yang mulus dan berulang.
            float swingAngle = MathF.Sin(Phase) * strideAmplitude;
            /**
             * Lutut hanya bisa menekuk ke satu arah, jadi bagian negatif dipotong dengan Max(0, ...).
             * Kaki kiri dan kanan menekuk secara bergantian hingga sekitar 31 derajat (0.55 rad).
             */
            float leftKneeBend = MathF.Max(0f, -MathF.Sin(Phase)) * 0.55f;
            float rightKneeBend = MathF.Max(0f, MathF.Sin(Phase)) * 0.55f;

            // Paha kiri dan kanan berayun berlawanan arah (tanda + dan -) maju-mundur.
            outputLocalRotations[Skeleton19.Thigh_L] = Quaternion.CreateFromAxisAngle(Vector3.UnitX, swingAngle);
            outputLocalRotations[Skeleton19.Thigh_R] = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -swingAngle);
            // Betis menekuk mengikuti giliran masing-masing kaki.
            outputLocalRotations[Skeleton19.Calf_L] = Quaternion.CreateFromAxisAngle(Vector3.UnitX, leftKneeBend);
            outputLocalRotations[Skeleton19.Calf_R] = Quaternion.CreateFromAxisAngle(Vector3.UnitX, rightKneeBend);
            /**
             * Lengan berayun berlawanan dengan kaki di sisi yang sama (seperti saat manusia berjalan),
             * dengan 70% lebar ayunan kaki agar gerakannya terlihat natural.
             */
            outputLocalRotations[Skeleton19.UpperArm_L] = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -swingAngle * 0.7f);
            outputLocalRotations[Skeleton19.UpperArm_R] = Quaternion.CreateFromAxisAngle(Vector3.UnitX, swingAngle * 0.7f);
        }

        /**
         * Putaran kepala tambahan (misalnya saat karakter menoleh melihat ke belakang).
         * Hanya dihitung jika sudutnya cukup terasa (> 0.001 rad) agar tidak membuang hitungan.
         */
        if ( MathF.Abs(HeadYawOffset) > 0.001f )
        {
            // Sumbu Y berarti menoleh ke kiri atau kanan.
            outputLocalRotations[Skeleton19.Head] = Quaternion.CreateFromAxisAngle(Vector3.UnitY, HeadYawOffset);
        }
    }
}
