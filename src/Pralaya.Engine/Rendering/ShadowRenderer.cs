using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Pralaya.Engine.Rendering;

/**
 * Pemilik shadow map dan kamera cahaya: satu untuk matahari/bulan (ortografis, mengikuti pemain) dan MaxLamps
 * untuk lampu (perspektif lebar dari lampu ke depan-bawah). Semua render target dibuat sekali di constructor;
 * matriks dan array parameter diisi ulang tiap frame tanpa memori baru.
 *
 * Urutan per frame (di SurvivalGame): UpdateSun + SetLamp/ClearLamps, lalu BeginSunPass -> gambar benda,
 * BeginLampPass(i) -> gambar benda, lalu kembali ke layar. Shader penerima membaca hasilnya lewat LightingParameters.
 * IDisposable karena render target ada di memori GPU.
 */
public sealed class ShadowRenderer : IDisposable
{
    public const int MaxLamps = 2;

    // 4096 piksel untuk sisi kotak bayangan matahari (~48 m saat zoom normal = ~1.2 cm per piksel, ~64 MB memori GPU).
    private const int SunMapSize = 4096;
    private const int LampMapSize = 2048;
    // Lebar kotak bayangan dibulatkan ke kelipatan ini (meter), supaya ukuran piksel tidak berubah terus selama zoom.
    private const float SunCoverStepMeters = 4f;
    // Kamera matahari berdiri sejauh ini dari pusat, ke arah datangnya sinar; jangkauannya dua kali lipat.
    private const float SunEyeDistance = 60f;
    /**
     * Kerucut lampu sconce: 120 derajat, mengarah ke depan dan ke bawah (sudut 45 derajat). Proyeksi perspektif selebar
     * 150 derajat dulu membuat piksel di tepi kerucut ~4x lebih besar (bayangan kabur), jadi dipersempit.
     */
    private static readonly float LampFieldOfView = MathHelper.ToRadians(120f);
    private const float LampNearPlane = 0.05f;

    private readonly RenderTarget2D _sunMap;
    private readonly RenderTarget2D[] _lampMaps = new RenderTarget2D[MaxLamps];
    private readonly ShadowDepthEffect? _depthEffect;

    /**
     * depthEffect null = ShadowDepth.fx gagal dimuat: shadow map tetap dibuat (diisi "tidak ada penghalang") supaya
     * shader penerima selalu punya tekstur yang sah, tetapi pass bayangan dilewati (CanRender = false).
     */
    public ShadowRenderer(GraphicsDevice graphicsDevice, ShadowDepthEffect? depthEffect)
    {
        _depthEffect = depthEffect;
        // Format Single = satu angka float 32-bit per piksel (jarak ke cahaya); depth buffer agar benda terdekat yang tersimpan.
        _sunMap = new RenderTarget2D(graphicsDevice, SunMapSize, SunMapSize, false, SurfaceFormat.Single, DepthFormat.Depth24);
        for ( var lampIndex = 0; lampIndex < MaxLamps; lampIndex++ )
        {
            _lampMaps[lampIndex] = new RenderTarget2D(graphicsDevice, LampMapSize, LampMapSize, false, SurfaceFormat.Single, DepthFormat.Depth24);
        }

        // Isi awal render target tidak pasti (bisa 0 = semua dalam bayangan), jadi dikosongkan sekali.
        BeginPass(graphicsDevice, _sunMap);
        foreach ( var lampMap in _lampMaps )
        {
            BeginPass(graphicsDevice, lampMap);
        }

        graphicsDevice.SetRenderTarget(null);
    }

    public bool CanRender => _depthEffect is not null;
    public IModelEffect DepthEffect => _depthEffect!;
    public Texture2D SunMap => _sunMap;
    public Texture2D LampMap(int lampIndex) => _lampMaps[lampIndex];
    public static float SunTexelSize => 1f / SunMapSize;
    public static float LampTexelSize => 1f / LampMapSize;

    public Matrix SunViewProjection { get; private set; }
    public Vector3 SunOrigin { get; private set; }
    public static float SunRange => SunEyeDistance * 2f;
    // Ukuran satu piksel bayangan matahari di dunia (meter), dipakai untuk bias dan geser normal.
    public float SunTexelMeters { get; private set; }

    // Data lampu untuk shader (xyz posisi + w jangkauan, warna) dan kamera bayangannya; jangkauan 0 = lampu mati.
    public Vector4[] LampPositions { get; } = new Vector4[MaxLamps];
    public Vector4[] LampColors { get; } = new Vector4[MaxLamps];
    public Matrix[] LampViewProjections { get; } = new Matrix[MaxLamps];

    /**
     * Kamera bayangan matahari: kotak ortografis selebar 2 x coverRadius berpusat di focus (pemain), dilihat dari arah sinar.
     * Pusatnya dibulatkan ke kelipatan 1 piksel bayangan supaya tepi bayangan tidak berkedip saat pemain berjalan, dan
     * coverRadius dibulatkan ke atas per SunCoverStepMeters supaya zoom hanya sesekali mengubah ukuran piksel.
     */
    public void UpdateSun(Vector3 focus, float coverRadius, Vector3 sunDirection)
    {
        coverRadius = MathF.Ceiling(coverRadius / SunCoverStepMeters) * SunCoverStepMeters;
        var up = MathF.Abs(sunDirection.Y) > 0.99f ? Vector3.Forward : Vector3.Up;
        var rotation = Matrix.CreateLookAt(Vector3.Zero, sunDirection, up);
        SunTexelMeters = coverRadius * 2f / SunMapSize;
        var focusInLight = Vector3.Transform(focus, rotation);
        focusInLight.X = MathF.Round(focusInLight.X / SunTexelMeters) * SunTexelMeters;
        focusInLight.Y = MathF.Round(focusInLight.Y / SunTexelMeters) * SunTexelMeters;
        var snappedFocus = Vector3.Transform(focusInLight, Matrix.Invert(rotation));

        SunOrigin = snappedFocus - ( sunDirection * SunEyeDistance );
        var view = Matrix.CreateLookAt(SunOrigin, snappedFocus, up);
        var projection = Matrix.CreateOrthographic(coverRadius * 2f, coverRadius * 2f, 0.5f, SunRange);
        SunViewProjection = view * projection;
    }

    /**
     * Mengisi slot lampu: posisi, arah hadap (menjauhi dinding, bidang XZ), jangkauan (meter), dan warna x kekuatan.
     * Kamera bayangannya menghadap 45 derajat ke bawah dari arah hadap lampu.
     */
    public void SetLamp(int lampIndex, Vector3 position, Vector2 forward, float radius, Vector3 color)
    {
        LampPositions[lampIndex] = new Vector4(position, radius);
        LampColors[lampIndex] = new Vector4(color, 1f);
        var axis = Vector3.Normalize(new Vector3(forward.X, -1f, forward.Y));
        var view = Matrix.CreateLookAt(position, position + axis, Vector3.Up);
        var projection = Matrix.CreatePerspectiveFieldOfView(LampFieldOfView, 1f, LampNearPlane, radius);
        LampViewProjections[lampIndex] = view * projection;
    }

    public void ClearLamp(int lampIndex)
    {
        LampPositions[lampIndex] = Vector4.Zero;
        LampColors[lampIndex] = Vector4.Zero;
    }

    public bool IsLampActive(int lampIndex) => LampPositions[lampIndex].W > 0f;

    // Mulai menggambar ke shadow map matahari: jarak terjauh (1) di semua piksel, lalu benda yang digambar menimpanya.
    public void BeginSunPass(GraphicsDevice graphicsDevice)
    {
        BeginPass(graphicsDevice, _sunMap);
        _depthEffect!.SetLight(SunViewProjection, SunOrigin, SunRange);
    }

    public void BeginLampPass(GraphicsDevice graphicsDevice, int lampIndex)
    {
        BeginPass(graphicsDevice, _lampMaps[lampIndex]);
        var lamp = LampPositions[lampIndex];
        _depthEffect!.SetLight(LampViewProjections[lampIndex], new Vector3(lamp.X, lamp.Y, lamp.Z), lamp.W);
    }

    /**
     * CullNone: dinding dan kap lampu tipis tetap menghalangi cahaya dari sisi mana pun.
     * Pemanggil wajib mengembalikan render target ke layar setelah semua pass selesai.
     */
    private static void BeginPass(GraphicsDevice graphicsDevice, RenderTarget2D target)
    {
        graphicsDevice.SetRenderTarget(target);
        graphicsDevice.Clear(Color.White);
        graphicsDevice.BlendState = BlendState.Opaque;
        graphicsDevice.DepthStencilState = DepthStencilState.Default;
        graphicsDevice.RasterizerState = RasterizerState.CullNone;
    }

    public void Dispose()
    {
        _sunMap.Dispose();
        foreach ( var lampMap in _lampMaps )
        {
            lampMap.Dispose();
        }
    }
}
