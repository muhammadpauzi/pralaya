using Microsoft.Xna.Framework;

namespace Matek.Engine.Camera;

/// <summary>
/// Kamera 3D isometrik yang mengikuti titik fokus pemain secara halus.
/// <para>
/// Kamera berada di "orbit" sekitar <see cref="Target"/>: jaraknya <see cref="Distance"/>,
/// sudut naiknya <see cref="PitchRadians"/>, dan sudut putar horizontalnya <see cref="YawRadians"/>.
/// Setiap frame kamera menghasilkan dua matriks yang dipakai shader:
/// View (dunia -&gt; ruang kamera) dan Projection (ruang kamera -&gt; layar dengan perspektif).
/// </para>
/// </summary>
public sealed class IsometricCamera
{
    // Titik yang dilihat kamera (posisi pemain yang dihaluskan). Awal (12, 0, 12) = sekitar tengah chunk awal.
    public Vector3 Target { get; set; } = new(12f, 0f, 12f);
    // Jarak kamera ke Target dalam meter.
    public float Distance { get; set; } = 16.0f;
    // Pitch 42 derajat: sudut kamera dari bidang horizontal; mendekati tampilan isometrik klasik (~35-45 derajat).
    // MathHelper.ToRadians dipakai karena fungsi trigonometri bekerja dalam radian.
    public float PitchRadians { get; set; } = MathHelper.ToRadians(42f);
    // Yaw 45 derajat: kamera melihat diagonal ke grid, ciri khas sudut isometrik (sama dengan rotasi input di InputRouter).
    public float YawRadians { get; set; } = MathHelper.ToRadians(45f);
    // FOV vertikal 35 derajat: sempit agar distorsi perspektif kecil sehingga tampak mendekati isometrik.
    public float FieldOfViewRadians { get; set; } = MathHelper.ToRadians(35f);
    // Near/far plane: hanya objek berjarak 0.5 m sampai 150 m dari kamera yang digambar.
    // Near terlalu kecil membuat presisi depth buffer buruk (z-fighting), jadi tidak dibuat 0.
    public float NearPlane { get; set; } = 0.5f;
    public float FarPlane { get; set; } = 150.0f;

    // Hasil hitungan Update. "private set" agar hanya kamera sendiri yang boleh mengubahnya.
    // View: mengubah koordinat dunia ke koordinat relatif kamera.
    public Matrix View { get; private set; }
    // Projection: memproyeksikan ruang kamera ke layar 2D dengan efek perspektif.
    public Matrix Projection { get; private set; }
    // Posisi kamera di dunia (dihitung dari Target + orbit).
    public Vector3 Position { get; private set; }

    /// <summary>
    /// Menghaluskan Target menuju titik fokus, lalu menghitung ulang Position, View, dan Projection.
    /// Dipanggil sekali per frame dari SurvivalGame.Update.
    /// </summary>
    /// <param name="aspectRatio">Lebar dibagi tinggi viewport; harus sesuai window agar gambar tidak gepeng.</param>
    /// <param name="focusPoint">Posisi pemain dari simulasi (System.Numerics karena Matek.Core bebas MonoGame).</param>
    /// <param name="elapsedSeconds">Durasi frame dalam detik, untuk smoothing yang independen FPS.</param>
    /// <param name="followLerpSpeed">Kecepatan kamera mengejar target; makin besar makin cepat/kaku.</param>
    public void Update(
        float aspectRatio,
        System.Numerics.Vector3 focusPoint,
        float elapsedSeconds,
        float followLerpSpeed = 8.0f)
    {
        // Konversi System.Numerics.Vector3 -> Microsoft.Xna.Framework.Vector3 (struct, tanpa alokasi heap).
        var desiredTarget = new Vector3(focusPoint.X, focusPoint.Y, focusPoint.Z);

        // Exponential decay lerp agar pergerakan kamera mulus dan independen terhadap FPS
        // Lerp biasa dengan faktor tetap (misal 0.1 per frame) membuat kamera lebih cepat di FPS tinggi.
        // Dengan blend = 1 - e^(-speed * dt), dua frame 1/120 detik menghasilkan efek yang sama dengan satu frame 1/60 detik.
        // Dengan speed 8, sisa jarak ke target tinggal e^-8 (sekitar 0.03%) setelah 1 detik.
        float blendFactor = 1f - MathF.Exp(-followLerpSpeed * elapsedSeconds);
        Target = Vector3.Lerp(Target, desiredTarget, blendFactor);

        // Pecah jarak orbit menjadi komponen horizontal (cos pitch) dan vertikal (sin pitch), seperti segitiga siku-siku.
        float horizontalDistance = Distance * MathF.Cos(PitchRadians);
        float verticalOffset = Distance * MathF.Sin(PitchRadians);

        // Sin/Cos dari yaw membagi jarak horizontal ke sumbu X dan Z. Yaw 45 derajat -> X dan Z sama besar (diagonal).
        Position = new Vector3(
            Target.X + ( MathF.Sin(YawRadians) * horizontalDistance ),
            Target.Y + verticalOffset,
            Target.Z + ( MathF.Cos(YawRadians) * horizontalDistance )
        );

        // CreateLookAt(posisi kamera, titik yang dilihat, arah "atas") membangun matriks View.
        View = Matrix.CreateLookAt(Position, Target, Vector3.Up);
        // MathF.Max(0.1f, ...) menjaga aspect ratio tetap positif saat window sangat kecil/diminimize (cegah matriks tidak valid).
        Projection = Matrix.CreatePerspectiveFieldOfView(
            FieldOfViewRadians,
            MathF.Max(0.1f, aspectRatio),
            NearPlane,
            FarPlane
        );
    }
}
