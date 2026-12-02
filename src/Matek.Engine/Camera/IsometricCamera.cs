using Microsoft.Xna.Framework;

namespace Matek.Engine.Camera;

/**
 * Kamera 3D bergaya isometrik yang mengikuti posisi pemain dengan gerakan halus.
 *
 * Kamera ini mengorbit di sekitar titik Target dengan jarak tertentu (Distance),
 * sudut kemiringan ke bawah (PitchRadians), dan sudut putar mendatar (YawRadians).
 * Setiap frame, kamera menghasilkan dua matriks untuk shader:
 * View (mengubah posisi dunia ke sudut pandang kamera) dan Projection (efek perspektif ke layar).
 */
public sealed class IsometricCamera
{
    // Titik yang dilihat kamera (posisi pemain yang dihaluskan); (12, 0, 12) adalah area tengah tanah awal.
    public Vector3 Target { get; set; } = new(12f, 0f, 12f);
    // Jarak kamera ke titik Target saat ini (meter); bergerak halus menuju TargetDistance setiap frame.
    public float Distance { get; set; } = 16.0f;
    // Jarak tujuan zoom. Scroll hanya mengubah nilai ini; Distance mengejarnya di Update agar tidak melompat.
    public float TargetDistance { get; set; } = 16.0f;
    // Kecepatan mengejar zoom (makin besar makin cepat). 10 = sekitar 0.3 detik sampai hampir tiba.
    public float ZoomLerpSpeed { get; set; } = 10.0f;
    // Batas zoom (meter): terlalu dekat menembus karakter, terlalu jauh membuat dunia kecil & melewati FarPlane.
    public float MinDistance { get; set; } = 6.0f;
    public float MaxDistance { get; set; } = 45.0f;

    /**
     * Zoom memakai skala perkalian, bukan penjumlahan: tiap notch scroll mendekat 10% (0.9^notch).
     * Dengan perkalian, zoom terasa sama halusnya saat dekat maupun jauh.
     * notches positif = scroll ke atas = mendekat, negatif = menjauh. Hasilnya dijepit ke Min/MaxDistance.
     * Yang diubah hanya TargetDistance; perpindahan halusnya dikerjakan di Update.
     */
    public void Zoom(float notches)
    {
        if ( notches == 0f )
        {
            return;
        }

        TargetDistance = Math.Clamp(TargetDistance * MathF.Pow(0.9f, notches), MinDistance, MaxDistance);
    }
    /**
     * Sudut kemiringan kamera 42 derajat dari garis mendatar agar mirip sudut pandang isometrik klasik.
     * Diubah ke radian memakai MathHelper.ToRadians karena fungsi matematika Sin/Cos memakai radian.
     */
    public float PitchRadians { get; set; } = MathHelper.ToRadians(42f);
    // Putaran mendatar 45 derajat agar kamera melihat secara diagonal, serasi dengan arah gerak di InputRouter.
    public float YawRadians { get; set; } = MathHelper.ToRadians(45f);
    // Sudut pandang (FOV) sempit 35 derajat agar distorsi perspektif minim dan terasa lebih isometrik.
    public float FieldOfViewRadians { get; set; } = MathHelper.ToRadians(35f);
    /**
     * Batas jarak terdekat (NearPlane) dan terjauh (FarPlane) yang boleh digambar kamera (0.5 m - 150 m).
     * NearPlane tidak boleh 0 atau terlalu kecil karena bisa membuat kedalaman objek saling bertabrakan (berkedip).
     */
    public float NearPlane { get; set; } = 0.5f;
    public float FarPlane { get; set; } = 150.0f;

    // Hasil perhitungan setiap frame; "private set" artinya hanya kamera ini yang boleh mengubah nilainya.
    public Matrix View { get; private set; }
    // Matriks proyeksi untuk memetakan ruang 3D kamera ke layar 2D.
    public Matrix Projection { get; private set; }
    // Posisi kamera di dunia 3D yang dihitung dari Target dan sudut orbit.
    public Vector3 Position { get; private set; }

    /**
     * Menggeser Target mendekati posisi pemain secara halus, lalu menghitung ulang Position, View, dan Projection.
     * Dipanggil sekali setiap frame dari SurvivalGame.Update.
     *
     * Parameter:
     * - aspectRatio: rasio lebar dibagi tinggi layar agar gambar tidak terlihat gepeng.
     * - focusPoint: posisi pemain dari simulasi (memakai System.Numerics karena Matek.Core bebas MonoGame).
     * - elapsedSeconds: durasi frame dalam detik agar kehalusan gerak sama di semua kecepatan FPS.
     * - followLerpSpeed: seberapa cepat kamera mengejar pemain (makin besar makin responsif).
     */
    public void Update(
        float aspectRatio,
        System.Numerics.Vector3 focusPoint,
        float elapsedSeconds,
        float followLerpSpeed = 8.0f)
    {
        // Ubah Vector3 standar .NET ke Vector3 milik MonoGame (keduanya tipe nilai ringan, tidak membebani memori).
        var desiredTarget = new Vector3(focusPoint.X, focusPoint.Y, focusPoint.Z);

        /**
         * Menggunakan rumus peluruhan eksponensial agar kecepatan kamera mengikuti pemain selalu konsisten
         * berapa pun FPS-nya (baik 60 FPS maupun 120 FPS). Jika memakai faktor tetap biasa, kamera akan
         * bergerak lebih cepat pada layar ber-FPS tinggi.
         */
        float blendFactor = 1f - MathF.Exp(-followLerpSpeed * elapsedSeconds);
        Target = Vector3.Lerp(Target, desiredTarget, blendFactor);

        // Rumus peluruhan eksponensial yang sama dipakai untuk zoom, jadi kehalusannya tidak bergantung FPS.
        float zoomBlendFactor = 1f - MathF.Exp(-ZoomLerpSpeed * elapsedSeconds);
        Distance = MathHelper.Lerp(Distance, TargetDistance, zoomBlendFactor);

        // Pecah jarak orbit menjadi jarak mendatar (cos) dan ketinggian (sin) seperti menghitung segitiga siku-siku.
        float horizontalDistance = Distance * MathF.Cos(PitchRadians);
        float verticalOffset = Distance * MathF.Sin(PitchRadians);

        // Bagi jarak mendatar ke sumbu X dan Z sesuai sudut Yaw (pada 45 derajat, X dan Z sama besar).
        Position = new Vector3(
            Target.X + ( MathF.Sin(YawRadians) * horizontalDistance ),
            Target.Y + verticalOffset,
            Target.Z + ( MathF.Cos(YawRadians) * horizontalDistance )
        );

        // CreateLookAt menyusun matriks View dari posisi kamera, titik yang dilihat, dan arah atas dunia.
        View = Matrix.CreateLookAt(Position, Target, Vector3.Up);
        // MathF.Max(0.1f, ...) mencegah rasio layar bernilai 0 atau negatif saat jendela diperkecil/minimize.
        Projection = Matrix.CreatePerspectiveFieldOfView(
            FieldOfViewRadians,
            MathF.Max(0.1f, aspectRatio),
            NearPlane,
            FarPlane
        );
    }
}
