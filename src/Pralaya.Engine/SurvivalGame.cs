using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Core.DevTools;
using Pralaya.Core.Entities;
using Pralaya.Core.Settings;
using Pralaya.Core.Simulation;
using Pralaya.Core.Survival;
using Pralaya.Core.UI;
using Pralaya.Core.World;
using Pralaya.Engine.Camera;
using Pralaya.Engine.Input;
using Pralaya.Engine.Rendering;
using Pralaya.Engine.Settings;
using Pralaya.Engine.UI.Components;
using Pralaya.Engine.UI.Hud;
using Pralaya.Engine.UI.Screens;
using Pralaya.Engine.UI.Theme;

// Gaya penulisan namespace satu baris (C# 10+): seluruh isi file ini otomatis masuk ke Pralaya.Engine.
namespace Pralaya.Engine;

/**
 * Kelas Game utama yang memisahkan logika simulasi (Pralaya.Core) dari urusan menggambar di layar (GPU).
 * Dipisah ke proyek Pralaya.Engine agar Platforms/DesktopVK cukup menjadi peluncur tipis (Program.cs)
 * dan seluruh alur game bisa dipakai ulang jika nanti ada target platform lain.
 *
 * Mewarisi kelas Game milik MonoGame. Urutan hidup game yang dipanggil MonoGame secara berurutan:
 * constructor -> Initialize -> LoadContent -> (loop terus-menerus: Update -> Draw) -> UnloadContent.
 * - Constructor: menyiapkan jendela game dan pengatur kartu grafis.
 * - LoadContent: memuat aset dan membuat objek gambar di GPU.
 * - Update: menjalankan logika (baca tombol, gerak pemain, kamera).
 * - Draw: hanya menggambar hasil akhirnya ke layar.
 *
 * Kata kunci "sealed" menandakan kelas ini tidak boleh diwarisi lagi oleh kelas lain.
 */
public sealed class SurvivalGame : Game
{
    /**
     * Pengatur kartu grafis (ukuran layar, mode layar penuh, penghalusan tepi).
     * Wajib dibuat di constructor karena MonoGame menyiapkan perangkat grafis dari pengaturan ini.
     */
    private readonly GraphicsDeviceManager _graphics;
    // Dunia simulasi murni (tanpa GPU); kelas ini hanya membaca posisinya untuk digambar. Peta uji ikut dimuat (boleh gagal).
    private readonly SimulationWorld _simulationWorld = new(map: LoadMap(TestMapPath));
    // Kamera isometrik yang menghitung sudut pandang setiap frame.
    private readonly IsometricCamera _camera = new();
    // Satu pintu pembaca input (keyboard, mouse, gamepad) agar semua layar memakai kondisi tombol yang sama per frame.
    private readonly InputRouter _inputRouter = new();
    // Layar-layar UI dibuat sekali di awal agar tidak memesan memori baru saat berpindah layar.
    private readonly SplashScreen _splashScreen = new();
    private readonly MainMenuScreen _mainMenuScreen = new();
    private readonly PauseMenuScreen _pauseMenuScreen = new();
    private readonly SettingsScreen _settingsScreen = new();
    // Layar inventory/crafting yang tampil di atas dunia saat bermain (dunia tetap berjalan, pemain tetap bisa berjalan).
    private readonly InventoryScreen _inventoryScreen = new();
    // Menu radial pin saat bermain (tahan LB / Q).
    private readonly QuickPinMenu _quickPinMenu = new();
    // Menu radial konteks dunia: klik kanan pada pemain / peti / lantai / karakter, atau E / A untuk yang terdekat.
    private readonly ContextActionMenu _contextMenu = new();
    // Penghitung FPS dipisah ke kelas sendiri agar perhitungannya tidak mengotori logika SurvivalGame dan bisa tampil di semua layar.
    private readonly FpsCounter _fpsCounter = new();

    /**
     * Pengaturan pemain, dimuat dari file saat game dibuka dan disimpan saat keluar dari layar Settings.
     * _settingsReturnScreen mencatat layar asal (Main Menu atau Gameplay dengan menu jeda) untuk tombol kembali.
     */
    private readonly string _settingsPath = GameSettingsStore.DefaultPath;
    private GameSettings _settings;
    private GameScreenId _settingsReturnScreen = GameScreenId.MainMenu;
    /**
     * Pengaman crash grafis (lihat LaunchGuard): file penanda dibuat sebelum grafis diterapkan dan dihapus
     * setelah game berjalan stabil selama LaunchStableSeconds detik.
     */
    private const float LaunchStableSeconds = 3f;
    private readonly string _launchMarkerPath = LaunchGuard.MarkerPathFor(GameSettingsStore.DefaultPath);
    private float _launchStableCountdown;
    // Renderer HUD dipisah agar SurvivalGame cukup menjadi koordinator tanpa tahu detail tata letak bar HP, aksi, dan pesan.
    private readonly HudRenderer _hudRenderer = new();

    // Penanda layar mana yang sedang tampil sekarang (Splash -> MainMenu -> Gameplay).
    private GameScreenId _activeScreen;
    // Layar yang digambar pada frame sebelumnya; dipakai untuk mendeteksi pergantian layar dan memulai pemudaran.
    private GameScreenId _lastDrawnScreen = ( GameScreenId )255;
    private readonly UIScreenFade _screenFade = new();

    /**
     * Objek-objek GPU di bawah ini baru dibuat di LoadContent (bukan di constructor) karena kartu grafis
     * belum siap saat constructor berjalan. Tanda "= null!" memberi tahu compiler bahwa variabel ini pasti
     * akan diisi sebelum dipakai.
     *
     * SpriteBatch dipakai untuk menggambar banyak teks atau gambar 2D sekaligus agar lebih cepat.
     */
    private SpriteBatch _spriteBatch = null!;
    // Tekstur putih polos berukuran 1x1 piksel yang diwarnai ulang untuk menggambar kotak dan garis UI.
    private Texture2D _pixelTexture = null!;
    // Shader bawaan MonoGame untuk tanah polos, cadangan jika TerrainSplat.fx atau teksturnya gagal dimuat.
    private BasicEffect _fallbackTerrainEffect = null!;
    /**
     * Shader tanah TerrainSplat.fx + 5 tekstur Poly Haven (Content/Assets/Textures/Terrain). Boleh null:
     * jika shader atau salah satu tekstur gagal dimuat, tanah digambar polos dengan _fallbackTerrainEffect.
     */
    private TerrainSplatEffect? _terrainEffect;
    // Bentuk 3D (titik dan segitiga) di memori GPU untuk setiap petak tanah world (satu mesh per chunk).
    private readonly List<TerrainChunkMesh> _chunkMeshes = new();
    // Shader & mesh kubus placeholder karakter (dibuat di kode, belum memakai model .glb dari Blender).
    private BasicEffect _characterEffect = null!;
    private CubeMesh _playerCubeMesh = null!;
    // Kubus placeholder untuk peti (coklat) dan tumpukan barang di lantai (abu-abu pipih).
    private CubeMesh _crateMesh = null!;
    private CubeMesh _groundPileMesh = null!;
    // Versi kotak yang diterangi siang-malam dan tertutup kabut (LitModel.fx); null jika shader gagal dimuat (pakai kubus di atas).
    private StaticGlbMesh? _litCrateMesh;
    private StaticGlbMesh? _litGroundPileMesh;
    private static readonly Color CrateColor = new(150, 112, 72);
    private static readonly Color GroundPileColor = new(96, 96, 104);
    private static readonly Color OutOfReachTint = new(140, 140, 140);
    /**
     * Model entitas dari Content/Models/Characters/dummy_person.glb dan shader LitModel.fx (cahaya arah).
     * Boleh null: jika salah satu gagal dimuat, entitas digambar sebagai kubus (_playerCubeMesh) agar game tetap jalan.
     */
    private const string DummyPersonModelPath = "Content/Models/Characters/dummy_person.glb";
    private StaticGlbMesh? _dummyPersonMesh;
    private LitModelEffect? _litModelEffect;
    /**
     * Peta uji (Content/Assets/Maps/test_map.json, disalin Builder.cs) beserta model dinding dan furniturnya.
     * Matriks posisi dihitung sekali saat dimuat karena dinding dan furnitur tidak bergerak; mesh null = gagal dimuat, dilewati.
     * Mesh yang sama dipakai bersama (mis. dua kursi), jadi _mapMeshCache yang menyimpan dan membuangnya.
     */
    private const string TestMapPath = "Content/Maps/test_map.json";
    private readonly Dictionary<string, StaticGlbMesh?> _mapMeshCache = new();
    private StaticGlbMesh?[] _wallMeshes = [];
    private Matrix[] _wallMatrices = [];
    // Cutaway per dinding: target dari raycast tiap frame (WallCutaway di Core) dan nilai halusnya 0 (utuh) .. 1 (terpotong).
    private bool[] _wallCutTargets = [];
    private float[] _wallCutAmounts = [];
    // Kecepatan transisi potong dinding per detik (5 = sekitar 0.2 detik dari utuh ke terpotong).
    private const float WallCutSpeed = 5f;
    private StaticGlbMesh?[] _furnitureMeshes = [];
    // true = furnitur ini lampu dinding (bercahaya saat menyala, tidak ikut menghalangi cahayanya sendiri).
    private bool[] _furnitureIsLamp = [];
    /**
     * Bayangan matahari/bulan dan lampu (ShadowRenderer), plus titik cahaya semua lampu dinding peta (posisi dunia dan arah
     * hadapnya, dihitung sekali dari Core). Tiap frame dipilih paling banyak ShadowRenderer.MaxLamps lampu terdekat pemain.
     */
    private ShadowRenderer _shadowRenderer = null!;
    // Tekstur ambient occlusion tanah (dipanggang sekali dari collider diam, lihat GroundOcclusion di Core).
    private Texture2D? _groundOcclusionMap;
    private (Vector3 Position, Vector2 Forward)[] _lampLights = [];
    // Jangkauan cahaya lampu (meter), warna hangat bohlam pijar x kekuatan, dan jarak lampu masih dihitung dari pemain.
    private const float LampRadiusMeters = 7f;
    private static readonly Vector3 LampColor = new(1.6f, 1.12f, 0.66f);
    private const float LampActiveDistanceMeters = 30f;
    // shortcut: seluruh model lampu bercahaya (termasuk pelat logam), ganti dengan emissive per material saat loader membacanya.
    private const float LampGlowStrength = 1.4f;
    // Kotak bayangan matahari minimal 20 m dari pemain, membesar saat kamera di-zoom keluar (sudut layar tetap tertutup).
    private const float MinimumSunShadowRadiusMeters = 20f;
    private const float SunShadowRadiusPerCameraMeter = 1.3f;
    private Matrix[] _furnitureMatrices = [];
    // Permukaan air kolam peta (Water.fx); keduanya null jika peta tidak punya air atau shader gagal dimuat.
    private WaterMesh? _waterMesh;
    private WaterEffect? _waterEffect;
    // Warna pengali model: emas untuk pemain (warna tema), hijau keabuan untuk entitas lain.
    private static readonly Color PlayerTint = UITheme.GoldLight;
    private static readonly Color OtherEntityTint = new(128, 148, 128);
    /**
     * DevTools: panel F1 / Back (jam, kabut, collider, wireframe), jalan pintas F3 garis collider dan F4 wireframe.
     * Status di Core (DevToolsState), panel di DevToolsPanel, garis collider di DebugColliderRenderer.
     */
    private readonly DevToolsPanel _devToolsPanel = new();
    private readonly DevToolsState _devTools = new();
    private DebugColliderRenderer _debugColliderRenderer = null!;
    private RasterizerState _wireframeRasterizerState = null!;
    /**
     * Kanvas dunia 3D seukuran RESOLUTION, dipakai jika ukurannya beda dengan layar (mis. 1280 x 720 di layar penuh FHD):
     * dunia digambar di sini lalu diskalakan ke layar. Tanda "?" = boleh null sebelum pertama kali dibutuhkan.
     */
    private RenderTarget2D? _worldRenderTarget;
    // Font boleh bernilai null: jika file font gagal dimuat, game tetap berjalan tanpa crash.
    private SpriteFont? _uiFont;
    private SpriteFont? _uiSmallFont;
    // Font tombol Main Menu dan Pause (sedikit lebih besar dari _uiFont).
    private SpriteFont? _uiMenuFont;
    private SpriteFont? _splashTitleFont;
    // Penghitung frame untuk perbaikan sementara ukuran layar Vulkan di Linux (lihat ApplySwapchainSizeWorkaround).
    private int _swapchainWorkaroundFrame;

    // Bernilai true jika jendela sudah diubah ukurannya tapi kanvas layar belum disesuaikan.
    private bool _hasPendingResize;
    // Penghitung waktu tenang (dalam detik) sejak terakhir kali ukuran jendela digeser.
    private float _pendingResizeQuietSeconds;
    // Batas tunggu 0.15 detik: jika tidak ada perubahan ukuran selama waktu ini, pengguna dianggap selesai menggeser jendela.
    private const float ResizeSettleSeconds = 0.15f;

    /**
     * Constructor: menyiapkan pengatur grafis, lokasi folder aset (Content), dan jendela game.
     * Di sini kita belum boleh memakai GraphicsDevice karena baru dibuat setelah constructor selesai.
     * Parameter startScreen menentukan layar pertama yang muncul (bawaannya Splash, bisa diganti untuk testing).
     */
    public SurvivalGame(GameScreenId startScreen = GameScreenId.Splash)
    {
        _activeScreen = startScreen;
        // Mengatur properti GraphicsDeviceManager langsung saat dibuat ("this" merujuk ke SurvivalGame ini).
        _graphics = new GraphicsDeviceManager(this)
        {
            // Ukuran kanvas awal = 1280x720 piksel (rasio HD 16:9).
            PreferredBackBufferWidth = 1280,
            PreferredBackBufferHeight = 720,
            // Menyalakan penghalusan tepi (MSAA) agar garis miring objek 3D tidak bergerigi.
            PreferMultiSampling = true,
        };

        // Muat pengaturan tersimpan lalu isi nilai grafisnya sebelum kartu grafis dibuat (ApplyChanges belum boleh dipanggil).
        // Daftar resolusi disesuaikan dengan monitor dulu, karena Normalize saat Load memakai daftar itu.
        LoadDisplayResolutions();
        _settings = GameSettingsStore.Load(_settingsPath);
        // Percobaan grafis terakhir crash sebelum stabil: kembalikan grafis ke bawaan yang aman lalu simpan.
        if ( LaunchGuard.WasLastAttemptUnstable(_launchMarkerPath) )
        {
            Console.Error.WriteLine("Pralaya: game sebelumnya crash saat memakai pengaturan grafis, grafis dikembalikan ke bawaan.");
            _settings.ResetGraphics();
            GameSettingsStore.Save(_settingsPath, _settings);
        }

        ArmLaunchGuard();
        GameSettingsApplier.ApplyGraphics(this, _graphics, _settings, applyNow: false);

        // Folder tempat file aset (.xnb) disimpan dan dicari oleh Content.Load.
        Content.RootDirectory = "Content";
        // Tampilkan panah kursor mouse karena menu bisa diklik.
        IsMouseVisible = true;
        // Izinkan pemain menarik tepi jendela untuk mengubah ukuran layar.
        Window.AllowUserResizing = true;
        // Nama game yang tampil di judul jendela. "Pralaya" (Sanskerta) berarti kehancuran total, akhir zaman.
        Window.Title = "Pralaya";

        /**
         * Jika ukuran jendela diubah, kita hanya MENCATAT bahwa ada perubahan ukuran lalu menunggu
         * sampai pengguna selesai menarik jendela (ditangani di Update). Langsung menerapkan perubahan
         * ukuran di sini bisa membuat jendela game tarik-menarik dengan sistem operasi saat digeser.
         */
        Window.ClientSizeChanged += (_, _) =>
        {
            var clientBounds = Window.ClientBounds;
            // Saat jendela diperkecil ke taskbar (minimize), ukurannya bisa 0; abaikan karena kanvas 0x0 tidak sah.
            if ( clientBounds.Width <= 0 || clientBounds.Height <= 0 )
            {
                return;
            }

            // Catat ada perubahan ukuran yang tertunda dan ulangi penghitung waktu tenangnya dari 0.
            _hasPendingResize = true;
            _pendingResizeQuietSeconds = 0f;
        };
    }

    /**
     * Dipanggil MonoGame satu kali setelah kartu grafis siap. Ini tempat yang tepat untuk membuat
     * semua objek GPU (SpriteBatch, tekstur, shader, buffer) dan memuat aset dari folder Content,
     * supaya saat loop Update/Draw berjalan tidak ada lagi pembuatan memori baru.
     */
    protected override void LoadContent()
    {
        // SpriteBatch membutuhkan GraphicsDevice, karena itu baru dibuat di sini.
        _spriteBatch = new SpriteBatch(GraphicsDevice);

        // Buat tekstur putih 1x1 yang akan dipakai ulang untuk menggambar semua kotak dan bingkai UI tanpa file PNG.
        _pixelTexture = new Texture2D(GraphicsDevice, 1, 1);
        // Isi tekstur 1x1 tersebut dengan satu piksel warna putih.
        _pixelTexture.SetData([Color.White]);

        _fallbackTerrainEffect = new BasicEffect(GraphicsDevice)
        {
            // Warna titik tanah berisi bobot material (R = rumput), bukan warna asli, sehingga tampil merah.
            // Dimatikan dulu: tanah digambar polos putih keabuan memakai DiffuseColor (RGB 0..1).
            VertexColorEnabled = false,
            DiffuseColor = new Vector3(0.82f, 0.82f, 0.80f),
            // Matikan pencahayaan dulu karena mesh tanah belum punya data arah pantulan cahaya (normal).
            LightingEnabled = false,
        };

        // Shader terpisah untuk kubus karakter: warnanya diambil dari warna tiap titik (shading palsu per sisi)
        _characterEffect = new BasicEffect(GraphicsDevice)
        {
            VertexColorEnabled = true,
            LightingEnabled = false,
        };

        // Kubus karakter berwarna emas (warna tema UI) agar kontras di atas tanah abu-abu
        _playerCubeMesh = new CubeMesh(GraphicsDevice, UITheme.GoldLight);
        _crateMesh = new CubeMesh(GraphicsDevice, CrateColor);
        _groundPileMesh = new CubeMesh(GraphicsDevice, GroundPileColor);
        LoadEntityModel();
        LoadMapModels();
        LoadShadows();
        LoadTerrainEffect();
        BakeGroundOcclusion();
        _debugColliderRenderer = new DebugColliderRenderer(GraphicsDevice);
        // Wireframe: segitiga digambar sebagai garis tepi saja; CullNone agar sisi belakang mesh juga terlihat.
        _wireframeRasterizerState = new RasterizerState
        {
            FillMode = FillMode.WireFrame,
            CullMode = CullMode.None,
        };

        // Kirim data semua petak tanah dari CPU ke memori kartu grafis satu kali saja (5x5 = 25 mesh).
        foreach ( var chunk in _simulationWorld.Chunks )
        {
            _chunkMeshes.Add(new TerrainChunkMesh(GraphicsDevice, chunk));
        }

        // Muat font dari folder Content (tanpa ekstensi .xnb). Jika gagal, nilainya jadi null agar game tidak langsung mati.
        _uiFont = TryLoadContent<SpriteFont>("Fonts/UIFont");
        _uiSmallFont = TryLoadContent<SpriteFont>("Fonts/UISmallFont");
        _uiMenuFont = TryLoadContent<SpriteFont>("Fonts/UIMenuFont");
        _splashTitleFont = TryLoadContent<SpriteFont>("Fonts/SplashTitleFont");

        // Volume diterapkan setelah sistem audio MonoGame siap.
        GameSettingsApplier.ApplyAudio(_settings);
    }

    /**
     * Dipanggil MonoGame setiap frame (bawaannya 60 kali per detik) untuk menjalankan logika game:
     * membaca input, berpindah layar, serta memperbarui simulasi dan kamera. Tidak menggambar apa pun di sini.
     * Parameter gameTime berisi info durasi frame ini (ElapsedGameTime) dan total waktu main (TotalGameTime).
     */
    protected override void Update(GameTime gameTime)
    {
        // Penyesuaian ukuran layar Vulkan dan resize jendela harus berjalan di semua layar, jadi ditaruh paling atas.
        ApplySwapchainSizeWorkaround();
        ApplyPendingResize(( float )gameTime.ElapsedGameTime.TotalSeconds);
        UpdateLaunchGuard(( float )gameTime.ElapsedGameTime.TotalSeconds);
        // Durasi frame ini dalam detik; mengalikan kecepatan gerak dengan angka ini membuat laju pemain sama di semua FPS.
        var elapsedSeconds = ( float )gameTime.ElapsedGameTime.TotalSeconds;
        // Baca input SEKALI saja per frame agar deteksi tombol "baru ditekan" seragam di seluruh bagian game.
        _inputRouter.Update(elapsedSeconds);
        // Area mati stik dari pengaturan (persen -> 0..1), dibaca ulang tiap frame agar perubahan di Settings langsung terasa.
        _inputRouter.StickDeadzone = _settings.StickDeadzone / 100f;

        // 1. Layar Pembuka (Splash): jika selesai atau dilewati, lanjut ke Menu Utama.
        if ( _activeScreen == GameScreenId.Splash )
        {
            // Update mengembalikan true saat animasi logo selesai atau tombol dilewati ditekan.
            if ( _splashScreen.Update(elapsedSeconds, _inputRouter) )
            {
                _activeScreen = GameScreenId.MainMenu;
            }

            // Tetap panggil base.Update agar komponen internal bawaan MonoGame ikut diperbarui.
            base.Update(gameTime);
            // Langsung keluar dari fungsi agar layar lain tidak ikut diproses pada frame ini.
            return;
        }

        // 2. Menu Utama: pilih START NEW GAME untuk mulai bermain, atau QUIT untuk keluar.
        if ( _activeScreen == GameScreenId.MainMenu )
        {
            /**
             * Nilainya bisa null jika belum ada tombol menu yang dipilih pada frame ini.
             * Ukuran layar (Viewport) dikirim agar menu tahu posisi kotak tombol untuk klik mouse.
             */
            var chosenOption = _mainMenuScreen.Update(_inputRouter, GraphicsDevice.Viewport);
            if ( chosenOption == MainMenuOption.StartNewGame )
            {
                _activeScreen = GameScreenId.Gameplay;
            }
            else if ( chosenOption == MainMenuOption.Settings )
            {
                OpenSettings(GameScreenId.MainMenu);
            }
            else if ( chosenOption == MainMenuOption.Quit )
            {
                // Meminta MonoGame menutup game dengan rapi, lalu langsung keluar dari Update frame ini.
                Exit();
                return;
            }

            base.Update(gameTime);
            return;
        }

        // 3. Settings: perubahan baru berlaku saat APPLY (diterapkan + disimpan); Esc/B kembali tanpa menerapkan sisa perubahan.
        if ( _activeScreen == GameScreenId.Settings )
        {
            var settingsAction = _settingsScreen.Update(_inputRouter, GraphicsDevice.Viewport);
            if ( settingsAction == SettingsScreenAction.Apply )
            {
                ApplySettings(_settingsScreen.Draft.Clone());
            }
            else if ( settingsAction == SettingsScreenAction.Back )
            {
                _activeScreen = _settingsReturnScreen;
            }

            base.Update(gameTime);
            return;
        }

        /**
         * 4. Bermain. Inventory dan menu radial TIDAK menghentikan permainan (seperti PUBG / Project Zomboid):
         * keduanya hanya mengambil tombol menu (panah, D-pad, A/B/X, LB/RB), sedangkan WASD / stik kiri / lari tetap menggerakkan pemain.
         * Yang terbuka paling atas menerima input lebih dulu: menu konteks -> inventory -> menu radial pin -> menu jeda + kontrol bermain.
         */
        // DevTools berlaku sepanjang bermain, termasuk saat inventory atau menu jeda terbuka.
        if ( _inputRouter.IsDevToolsTogglePressed() )
        {
            _devToolsPanel.Toggle();
        }

        if ( _inputRouter.IsDebugCollidersTogglePressed() )
        {
            _devTools.ToggleColliders();
        }

        if ( _inputRouter.IsDebugWireframeTogglePressed() )
        {
            _devTools.ToggleWireframe();
        }

        if ( _devToolsPanel.IsOpen && !_pauseMenuScreen.IsVisible )
        {
            // Panel terbuka mengambil tombol menu (panah, D-pad, Enter/A, Esc/B); dunia dan gerak pemain tetap berjalan.
            var clock = _simulationWorld.Clock;
            var automaticFog = DayNightCycle.Evaluate(clock.TimeOfDayHours, clock.TotalHours).FogDensity;
            _devToolsPanel.Update(_inputRouter, GraphicsDevice.Viewport, _simulationWorld, _devTools, automaticFog, elapsedSeconds);
        }
        else if ( _contextMenu.IsOpen && !_pauseMenuScreen.IsVisible )
        {
            UpdateContextMenu(elapsedSeconds);
        }
        else if ( _inventoryScreen.IsVisible && !_pauseMenuScreen.IsVisible )
        {
            _inventoryScreen.Update(_inputRouter, GraphicsDevice.Viewport, _simulationWorld, elapsedSeconds);
            // Inventory tidak menutupi dunia: klik kanan di luar panel tetap membuka menu konteks dunia.
            if ( _inventoryScreen.IsVisible && !_inventoryScreen.IsRadialOpen && _inputRouter.IsRightClickJustPressed &&
                 !_inventoryScreen.IsPointerOverPanels(_inputRouter.MousePosition) )
            {
                TryOpenContextMenuAt(_inputRouter.MousePosition);
            }
        }
        else if ( _quickPinMenu.IsOpen && !_pauseMenuScreen.IsVisible )
        {
            _quickPinMenu.Update(_inputRouter, elapsedSeconds, _simulationWorld);
        }
        else if ( UpdatePauseAndGameplayInput() )
        {
            base.Update(gameTime);
            return;
        }

        if ( !_simulationWorld.Player.IsAlive )
        {
            _quickPinMenu.Close();
            _contextMenu.Close();
        }

        /**
         * Simulasi dunia hanya menerima angka (waktu frame, arah gerak, lari, status jeda) tanpa tahu soal GPU atau keyboard.
         * Saat menu jeda terbuka (isPaused bernilai true), simulasi otomatis berhenti bersih.
         * Tombol panah dipakai navigasi selama inventory / menu radial terbuka, jadi saat itu hanya WASD dan stik yang menggerakkan pemain.
         */
        var isMenuOpen = _inventoryScreen.IsVisible || _quickPinMenu.IsOpen || _contextMenu.IsOpen || _devToolsPanel.IsOpen;
        _simulationWorld.Update(
            elapsedSeconds,
            _inputRouter.GetIsometricMoveVector(includeArrowKeys: !isMenuOpen),
            isPaused: _pauseMenuScreen.IsVisible,
            isSprinting: _inputRouter.IsSprintHeld
        );

        // Bekukan kamera saat jeda agar tampilan di belakang menu tidak ikut bergeser.
        if ( !_pauseMenuScreen.IsVisible )
        {
            UpdateCamera(elapsedSeconds);
            UpdateWallCutaway(elapsedSeconds);
        }

        base.Update(gameTime);
    }

    // Menu konteks terbuka; OPEN membuka inventory dengan wadah yang diklik sebagai panel kanan.
    private void UpdateContextMenu(float elapsedSeconds)
    {
        _contextMenu.Update(_inputRouter, elapsedSeconds, _simulationWorld);
        if ( _contextMenu.ContainerToOpen is { } container )
        {
            _contextMenu.ContainerToOpen = null;
            _inventoryScreen.Open(_simulationWorld, container);
        }
    }

    /**
     * Klik kanan di dunia: posisi kursor diubah menjadi sinar 3D dari kamera (Viewport.Unproject di jarak dekat 0 dan jauh 1),
     * lalu Core mencari benda pertama yang terkena. Dunia digambar di RESOLUTION yang bisa berbeda dari layar,
     * jadi kursor dipetakan dulu ke kotak gambar dunia (WorldDestination) lalu ke pixel RESOLUTION.
     */
    private void TryOpenContextMenuAt(Point pointer)
    {
        var destination = WorldDestination();
        if ( !destination.Contains(pointer) )
        {
            return;
        }

        var resolution = _settings.Resolution;
        var worldViewport = new Viewport(0, 0, resolution.Width, resolution.Height);
        var x = ( pointer.X - destination.X ) * resolution.Width / ( float )destination.Width;
        var y = ( pointer.Y - destination.Y ) * resolution.Height / ( float )destination.Height;
        var near = worldViewport.Unproject(new Vector3(x, y, 0f), _camera.Projection, _camera.View, Matrix.Identity);
        var far = worldViewport.Unproject(new Vector3(x, y, 1f), _camera.Projection, _camera.View, Matrix.Identity);
        var direction = far - near;
        // Core memakai System.Numerics, jadi vektor MonoGame disalin per komponen.
        if ( _simulationWorld.TryPickContextTarget(
                new System.Numerics.Vector3(near.X, near.Y, near.Z),
                new System.Numerics.Vector3(direction.X, direction.Y, direction.Z),
                out var target) )
        {
            _contextMenu.Open(GraphicsDevice.Viewport, _simulationWorld, target, pointer.ToVector2());
        }
    }

    /**
     * Menu jeda (Esc / Start) dan kontrol bermain tanpa menu terbuka: mulai ulang saat mati, buka inventory,
     * buka menu radial pin, atau pakai pin dengan angka 1-0. Mengembalikan true jika Update harus berhenti (keluar game / Settings).
     */
    private bool UpdatePauseAndGameplayInput()
    {
        // Menu jeda selalu diperbarui agar bisa mendeteksi tombol Esc/Start kapan saja.
        var pauseAction = _pauseMenuScreen.Update(_inputRouter, GraphicsDevice.Viewport);
        if ( pauseAction == PauseMenuOption.QuitToDesktop )
        {
            Exit();
            return true;
        }

        // OPTIONS di menu jeda membuka Settings; menu jeda tetap terbuka sehingga saat kembali pemain masih dalam jeda.
        if ( pauseAction == PauseMenuOption.Options )
        {
            OpenSettings(GameScreenId.Gameplay);
            return true;
        }

        if ( _pauseMenuScreen.IsVisible )
        {
            return false;
        }

        // Mati -> Enter/A mulai ulang. Hidup -> Tab/I/Y inventory, tahan LB/Q menu pin, klik kanan / E / A menu konteks, angka 1-0 pakai pin.
        if ( !_simulationWorld.Player.IsAlive )
        {
            if ( _inputRouter.IsMenuConfirmPressed() )
            {
                _simulationWorld.ResetSurvival();
            }

            return false;
        }

        if ( _inputRouter.IsInventoryTogglePressed() )
        {
            _inventoryScreen.Open(_simulationWorld);
            return false;
        }

        if ( _inputRouter.IsRightClickJustPressed )
        {
            TryOpenContextMenuAt(_inputRouter.MousePosition);
            return false;
        }

        if ( _inputRouter.IsInteractPressed() )
        {
            var viewport = GraphicsDevice.Viewport;
            _contextMenu.Open(viewport, _simulationWorld, _simulationWorld.NearestContextTarget(), new Vector2(viewport.Width * 0.5f, viewport.Height * 0.5f));
            return false;
        }

        if ( _inputRouter.IsRadialJustPressed() )
        {
            _quickPinMenu.Open(GraphicsDevice.Viewport, _simulationWorld);
            return false;
        }

        var pinKey = _inputRouter.PinKeyPressed();
        if ( pinKey >= 0 )
        {
            _simulationWorld.Survival.UsePin(pinKey);
        }

        return false;
    }

    // Kamera mengikuti pemain (juga saat inventory terbuka, karena pemain tetap bisa berjalan).
    private void UpdateCamera(float elapsedSeconds)
    {
        /**
         * Scroll mouse: 1 notch = 120 unit di MonoGame, jadi dibagi 120 untuk mendapat jumlah notch,
         * lalu dikali kepekaan zoom (persen) dan dibalik arahnya jika INVERT ZOOM menyala.
         */
        var zoomDirection = _settings.InvertZoom ? -1f : 1f;
        _camera.Zoom(_inputRouter.ScrollWheelDelta / 120f * ( _settings.ZoomSensitivity / 100f ) * zoomDirection);

        // Rasio lebar/tinggi RESOLUTION (ukuran gambar dunia) dikirim agar tampilan 3D tidak terlihat gepeng.
        var resolution = _settings.Resolution;
        _camera.Update(resolution.Width / ( float )resolution.Height, _simulationWorld.Player.Position, elapsedSeconds);
    }

    /**
     * Raycast sudut pandang: dinding yang menghalangi kamera melihat pemain dan area sekitarnya ditandai (WallCutaway di Core),
     * lalu nilai potongnya bergerak halus ke target supaya dinding turun/naik, tidak meloncat.
     */
    private void UpdateWallCutaway(float elapsedSeconds)
    {
        // Model dinding belum dimuat (LitModel.fx gagal): tidak ada yang perlu dipotong.
        if ( _wallCutTargets.Length < _simulationWorld.Architecture.Pieces.Count )
        {
            return;
        }

        var camera = _camera.Position;
        WallCutaway.FindCutWalls(_simulationWorld.Architecture.Pieces, _simulationWorld.Player.Position, new System.Numerics.Vector3(camera.X, camera.Y, camera.Z), _wallCutTargets);
        var step = WallCutSpeed * elapsedSeconds;
        for ( var wallIndex = 0; wallIndex < _wallCutAmounts.Length; wallIndex++ )
        {
            var current = _wallCutAmounts[wallIndex];
            _wallCutAmounts[wallIndex] = _wallCutTargets[wallIndex] ? MathF.Min(current + step, 1f) : MathF.Max(current - step, 0f);
        }
    }

    /**
     * Dipanggil MonoGame setelah Update untuk menggambar isi frame ke kanvas layar, lalu menampilkannya ke monitor.
     * Fungsi Draw hanya boleh membaca data untuk digambar dan tidak boleh mengubah logika/posisi game.
     * Parameter gameTime dipakai di sini untuk efek animasi UI berbasis waktu (seperti teks berkedip).
     */
    protected override void Draw(GameTime gameTime)
    {
        var totalSeconds = ( float )gameTime.TotalGameTime.TotalSeconds;

        // Layar berganti sejak frame lalu: mulai pemudaran dari hitam agar transisinya halus.
        if ( _activeScreen != _lastDrawnScreen )
        {
            _lastDrawnScreen = _activeScreen;
            _screenFade.Restart(totalSeconds);
        }

        DrawActiveScreen(totalSeconds);
        // Penghitung FPS di atas semua layar jika SHOW FPS menyala.
        var fpsFont = _uiSmallFont ?? _uiFont;
        if ( _settings.ShowFps && fpsFont is not null )
        {
            _fpsCounter.Draw(_spriteBatch, fpsFont, GraphicsDevice.Viewport, totalSeconds);
        }

        // Pemudaran digambar paling akhir agar menutupi layar yang baru saja digambar.
        _screenFade.Draw(_spriteBatch, _pixelTexture, GraphicsDevice.Viewport, totalSeconds);
        base.Draw(gameTime);
    }

    // Menggambar layar yang sedang aktif (tanpa transisi); dipisah agar tiap cabang cukup memakai return.
    private void DrawActiveScreen(float totalSeconds)
    {
        if ( _activeScreen == GameScreenId.Splash )
        {
            // Tanda "??" berarti: pakai font judul jika ada, kalau tidak ada pakai font UI biasa.
            _splashScreen.Draw(GraphicsDevice, _spriteBatch, _splashTitleFont ?? _uiFont, GraphicsDevice.Viewport);
            return;
        }

        if ( _activeScreen == GameScreenId.MainMenu )
        {
            // Menu utama menggambar sendiri seluruh layarnya, jadi dunia 3D tidak perlu digambar di belakangnya.
            _mainMenuScreen.Draw(
                GraphicsDevice,
                _spriteBatch,
                _pixelTexture,
                _splashTitleFont,
                _uiFont,
                _uiMenuFont,
                _uiSmallFont,
                GraphicsDevice.Viewport,
                totalSeconds
            );
            return;
        }

        if ( _activeScreen == GameScreenId.Settings )
        {
            _settingsScreen.Draw(
                GraphicsDevice,
                _spriteBatch,
                _pixelTexture,
                _uiFont,
                _uiSmallFont,
                GraphicsDevice.Viewport,
                totalSeconds
            );
            return;
        }

        /**
         * Tahap 1: Gambar dunia 3D lebih dulu (di RESOLUTION pilihan pemain).
         * Urutan ini penting: gambar 3D di bawah, lalu tempel UI 2D di atasnya seperti melukis berlapis.
         */
        DrawWorldAtResolution();

        // Tahap 2: panel inventory (jika terbuka) di tepi kiri dan kanan; dunia di tengah tetap terlihat.
        _inventoryScreen.Draw(_spriteBatch, _pixelTexture, _uiFont, _uiSmallFont, GraphicsDevice.Viewport, _simulationWorld, totalSeconds);

        /**
         * Tahap 3: HUD di atas dunia/inventory (disembunyikan saat jeda agar tidak bertumpuk dengan menu jeda).
         * Saat inventory terbuka, bar petunjuk HUD dimatikan karena inventory punya petunjuknya sendiri,
         * tetapi kondisi tubuh dan progress aksi tetap tampil.
         */
        if ( !_pauseMenuScreen.IsVisible )
        {
            // ActiveDevice menentukan apakah petunjuk tombol menampilkan ikon Keyboard atau Gamepad.
            _hudRenderer.Draw(
                _spriteBatch,
                _pixelTexture,
                _uiFont,
                _uiSmallFont,
                _simulationWorld,
                GraphicsDevice.Viewport,
                _inputRouter.ActiveDevice,
                showPrompts: !_inventoryScreen.IsVisible && !_quickPinMenu.IsOpen && !_contextMenu.IsOpen
            );

            // Menu radial (pin saat bermain, atau aksi item di inventory) di atas HUD.
            _quickPinMenu.Draw(_spriteBatch, _pixelTexture, _uiFont, _uiSmallFont, GraphicsDevice.Viewport, _inputRouter.ActiveDevice);
            _inventoryScreen.DrawOverlay(_spriteBatch, _pixelTexture, _uiFont, _uiSmallFont, GraphicsDevice.Viewport);
            _contextMenu.Draw(_spriteBatch, _pixelTexture, _uiFont, _uiSmallFont, GraphicsDevice.Viewport, _inputRouter.ActiveDevice);
            var clock = _simulationWorld.Clock;
            var fogDensity = _devTools.FogDensity(DayNightCycle.Evaluate(clock.TimeOfDayHours, clock.TotalHours).FogDensity);
            _devToolsPanel.Draw(_spriteBatch, _pixelTexture, _uiFont, _uiSmallFont, GraphicsDevice.Viewport, _simulationWorld, _devTools, fogDensity);
        }

        // Menu jeda selalu dipanggil di paling atas; jika sedang tidak aktif, ia tidak menggambar apa pun.
        _pauseMenuScreen.Draw(
            _spriteBatch,
            _pixelTexture,
            _splashTitleFont,
            _uiFont,
            _uiMenuFont,
            _uiSmallFont,
            GraphicsDevice.Viewport,
            totalSeconds
        );

    }

    /**
     * Dipanggil MonoGame saat game ditutup. Semua objek GPU harus dilepas secara manual dengan Dispose()
     * karena pembersih memori otomatis .NET tidak mengelola memori kartu grafis.
     */
    protected override void UnloadContent()
    {
        // Keluar normal (bukan crash) sebelum hitungan stabil selesai: hapus file penanda agar grafis tidak direset.
        LaunchGuard.Disarm(_launchMarkerPath);

        /**
         * Tanda "?." memastikan Dispose hanya dipanggil jika objeknya tidak null.
         * Urutannya dibuat terbalik dari urutan pembuatan (yang dibuat belakangan dilepas lebih dulu).
         */
        _worldRenderTarget?.Dispose();
        foreach ( var chunkMesh in _chunkMeshes )
        {
            chunkMesh.Dispose();
        }

        _playerCubeMesh?.Dispose();
        _crateMesh?.Dispose();
        _groundPileMesh?.Dispose();
        _dummyPersonMesh?.Dispose();
        foreach ( var mapMesh in _mapMeshCache.Values )
        {
            mapMesh?.Dispose();
        }

        _waterMesh?.Dispose();
        _shadowRenderer?.Dispose();
        _groundOcclusionMap?.Dispose();
        _litCrateMesh?.Dispose();
        _litGroundPileMesh?.Dispose();
        _debugColliderRenderer?.Dispose();
        _wireframeRasterizerState?.Dispose();
        _characterEffect?.Dispose();
        _fallbackTerrainEffect?.Dispose();
        _pixelTexture?.Dispose();
        _spriteBatch?.Dispose();
        // Aset yang dimuat lewat Content.Load akan dibersihkan otomatis oleh base.UnloadContent().
        base.UnloadContent();
    }

    /**
     * Menjadikan applied sebagai pengaturan aktif: grafis hanya dibuat ulang jika memang berubah (ApplyChanges berat
     * dan bisa membuat layar berkedip), volume selalu diterapkan, lalu semuanya disimpan ke file.
     * Parameter applied dikirim sebagai salinan (Clone) dari SettingsScreen agar perubahan lanjutan di draf UI
     * tidak ikut mengubah pengaturan aktif sebelum tombol Apply ditekan lagi.
     */
    private void ApplySettings(GameSettings applied)
    {
        var isGraphicsChanged = !_settings.HasSameGraphics(applied);
        _settings = applied;
        if ( isGraphicsChanged )
        {
            // File penanda dipasang dulu: jika ApplyChanges atau frame sesudahnya crash, pembukaan berikutnya kembali ke grafis bawaan.
            ArmLaunchGuard();
            GameSettingsApplier.ApplyGraphics(this, _graphics, _settings, applyNow: true);
        }

        GameSettingsApplier.ApplyAudio(_settings);
        if ( !GameSettingsStore.Save(_settingsPath, _settings) )
        {
            Console.Error.WriteLine($"Pralaya: gagal menyimpan pengaturan ke {_settingsPath}");
        }
    }

    /**
     * Mengisi pilihan resolusi Settings dari mode yang didukung monitor, dibatasi ukuran desktop (jadi tidak ada 2K
     * di monitor 1080p). Jika platform gagal melaporkan mode layar, daftar bawaan Core tetap dipakai agar game tetap bisa dibuka.
     */
    private static void LoadDisplayResolutions()
    {
        try
        {
            var adapter = GraphicsAdapter.DefaultAdapter;
            var desktop = adapter.CurrentDisplayMode;
            DisplayResolutions.SetAvailable(
                adapter.SupportedDisplayModes.Select(mode => (mode.Width, mode.Height)),
                desktop.Width,
                desktop.Height
            );
        }
        catch ( Exception exception )
        {
            Console.Error.WriteLine($"Pralaya: gagal membaca mode layar, memakai daftar resolusi bawaan ({exception.Message})");
        }
    }

    // Memasang file penanda crash dan mulai menghitung mundur waktu stabil.
    private void ArmLaunchGuard()
    {
        LaunchGuard.Arm(_launchMarkerPath);
        _launchStableCountdown = LaunchStableSeconds;
    }

    // Setelah game berjalan stabil cukup lama sejak grafis diterapkan, hapus file penanda.
    private void UpdateLaunchGuard(float elapsedSeconds)
    {
        if ( _launchStableCountdown <= 0f )
        {
            return;
        }

        _launchStableCountdown -= elapsedSeconds;
        if ( _launchStableCountdown <= 0f )
        {
            LaunchGuard.Disarm(_launchMarkerPath);
        }
    }

    // Membuka layar Settings dan mencatat layar asal untuk tombol kembali.
    private void OpenSettings(GameScreenId returnScreen)
    {
        _settingsReturnScreen = returnScreen;
        _settingsScreen.Open(_settings);
        _activeScreen = GameScreenId.Settings;
    }

    /**
     * Perbaikan sementara untuk bug MonoGame DesktopVK 3.8.6 di Linux (X11/XWayland):
     * saat game baru dibuka, kanvas Vulkan pertama kali dibuat di ukuran bawaan 800x480 sebelum jendela
     * benar-benar tampil, sehingga hanya pojok kiri atas yang tergambar meski jendelanya 1280x720.
     *
     * Solusinya: tunggu sampai frame ke-5 (saat jendela sudah muncul), ubah lebar kanvas +1 piksel lalu
     * kembalikan lagi. Perubahan nyata ini memaksa Vulkan membuat ulang kanvas sesuai ukuran jendela asli.
     * Hapus fungsi ini jika nanti MonoGame sudah memperbaiki bug tersebut.
     */
    private void ApplySwapchainSizeWorkaround()
    {
        // Angka 5 dipilih dari hasil percobaan; frame ke-4 lebar +1px, frame ke-5 lebar dikembalikan.
        const int nudgeFrame = 5;
        /**
         * Bug ini hanya terjadi di Linux; di Windows/macOS ukuran jendela langsung benar sejak awal.
         * Setelah melewati frame ke-5, fungsi ini langsung berhenti agar tidak membebani frame berikutnya.
         */
        if ( !OperatingSystem.IsLinux() || _swapchainWorkaroundFrame > nudgeFrame )
        {
            return;
        }

        // Frame ke-4: geser lebar +1px dan terapkan perubahan agar kanvas Vulkan dibuat ulang.
        if ( _swapchainWorkaroundFrame == nudgeFrame - 1 )
        {
            _graphics.PreferredBackBufferWidth += 1;
            _graphics.ApplyChanges();
        }
        // Frame ke-5: kembalikan ke lebar semula agar ukuran piksel kembali pas.
        else if ( _swapchainWorkaroundFrame == nudgeFrame )
        {
            _graphics.PreferredBackBufferWidth -= 1;
            _graphics.ApplyChanges();
        }

        _swapchainWorkaroundFrame++;
    }

    /**
     * Menerapkan ukuran jendela baru ke kanvas layar hanya setelah tidak ada perubahan ukuran lagi
     * selama ResizeSettleSeconds (0.15 detik). Selama pengguna masih menggeser tepi jendela, gambar lama
     * cukup diregangkan sementara agar tidak terasa patah-patah.
     */
    private void ApplyPendingResize(float elapsedSeconds)
    {
        // Jika tidak ada perubahan ukuran yang tertunda, langsung keluar.
        if ( !_hasPendingResize )
        {
            return;
        }

        // Tambah waktu tenang; jika pengguna masih menggeser jendela, nilai ini direset ke 0 lagi.
        _pendingResizeQuietSeconds += elapsedSeconds;
        if ( _pendingResizeQuietSeconds < ResizeSettleSeconds )
        {
            return;
        }

        // Ambil ukuran jendela TERBARU saat ini agar ukuran akhir benar-benar akurat.
        _hasPendingResize = false;
        var clientBounds = Window.ClientBounds;
        // Abaikan jika jendela sedang diminimize (lebar atau tinggi 0).
        if ( clientBounds.Width <= 0 || clientBounds.Height <= 0 )
        {
            return;
        }

        // ApplyChanges cukup berat karena membuat ulang kanvas Vulkan, jadi hanya dipanggil bila ukurannya memang berubah.
        if ( _graphics.PreferredBackBufferWidth != clientBounds.Width || _graphics.PreferredBackBufferHeight != clientBounds.Height )
        {
            _graphics.PreferredBackBufferWidth = clientBounds.Width;
            _graphics.PreferredBackBufferHeight = clientBounds.Height;
            _graphics.ApplyChanges();
        }
    }

    /**
     * Menggambar dunia 3D: bersihkan layar, atur ulang mode 3D pada GPU,
     * lalu gambar petak tanah memakai matriks posisi dan kamera.
     */
    private void DrawWorld()
    {
        // Latar = warna langit/kabut saat ini, supaya tepi dunia menyatu dengan kabut. Depth buffer ikut dibersihkan.
        var atmosphere = CurrentAtmosphere();
        GraphicsDevice.Clear(new Color(atmosphere.FogColor));
        /**
         * Karena SpriteBatch sebelumnya mengubah GPU ke mode 2D, kita harus menyalakan ulang aturan 3D:
         * - DepthStencilState.Default: objek yang lebih dekat menutupi objek yang lebih jauh.
         * - CullCounterClockwise: sisi belakang segitiga yang tidak menghadap kamera tidak perlu digambar.
         *   Saat wireframe DevTools (F4) menyala, semua mesh dunia digambar sebagai rangka garis.
         */
        GraphicsDevice.DepthStencilState = DepthStencilState.Default;
        GraphicsDevice.RasterizerState = _devTools.ShowWireframe ? _wireframeRasterizerState : RasterizerState.CullCounterClockwise;

        /**
         * Tanah memakai shader splat (4 tekstur dicampur sesuai bobot di warna vertex + kerikil di dasar sungai).
         * View memindahkan dunia ke sudut pandang kamera, Projection memberi efek perspektif 3D ke layar.
         * World Identity (sudah diatur sekali) karena koordinat titik tanah sudah berada di posisi dunia yang sebenarnya.
         */
        Effect terrainEffect = _fallbackTerrainEffect;
        if ( _terrainEffect is not null )
        {
            _terrainEffect.SetFrame(_camera.View, _camera.Projection, atmosphere, _shadowRenderer);
            terrainEffect = _terrainEffect.Effect;
        }
        else
        {
            _fallbackTerrainEffect.World = Matrix.Identity;
            _fallbackTerrainEffect.View = _camera.View;
            _fallbackTerrainEffect.Projection = _camera.Projection;
        }

        // Satu draw call per chunk (25 total). Loop for, bukan foreach, agar jelas tanpa alokasi di Draw.
        for ( var chunkIndex = 0; chunkIndex < _chunkMeshes.Count; chunkIndex++ )
        {
            _chunkMeshes[chunkIndex].Draw(GraphicsDevice, terrainEffect);
        }

        _litModelEffect?.SetFrame(_camera.View, _camera.Projection, _camera.Position, atmosphere, _shadowRenderer);
        DrawEntities();
        DrawWorldContainers();
        if ( _litModelEffect is not null )
        {
            DrawMapModels(_litModelEffect, includeLamps: true);
        }

        // Air paling akhir dari mesh padat: transparan, jadi semua yang ada di bawahnya harus sudah tergambar.
        DrawWater(atmosphere);

        // Garis collider paling akhir, di atas semua mesh (tanpa depth test).
        if ( _devTools.ShowColliders )
        {
            _debugColliderRenderer.Draw(GraphicsDevice, _simulationWorld, _camera.View, _camera.Projection);
        }
    }

    /**
     * Cahaya dan kabut frame ini: warna dari jam dunia (DayNightCycle), kepekatan kabut dari DevTools (AUTO / MANUAL),
     * pusat kabut di pemain, dan waktu simulasi untuk gerakan gumpalan kabut. Hanya hitungan struct, tanpa memori baru.
     * Contoh: pada pukul 18.00, DayNightCycle memberi warna langit senja jingga-gelap dan DevTools mengatur FogDensity
     * yang dikirim bersamaan ke TerrainSplatEffect, LitModelEffect, dan WaterEffect.
     */
    private AtmosphereFrame CurrentAtmosphere()
    {
        var clock = _simulationWorld.Clock;
        var sample = DayNightCycle.Evaluate(clock.TimeOfDayHours, clock.TotalHours);
        var player = _simulationWorld.Player.Position;
        return new AtmosphereFrame(
            new Vector3(sample.SunDirection.X, sample.SunDirection.Y, sample.SunDirection.Z),
            new Vector3(sample.SunColor.X, sample.SunColor.Y, sample.SunColor.Z),
            new Vector3(sample.AmbientColor.X, sample.AmbientColor.Y, sample.AmbientColor.Z),
            new Vector3(sample.SkyColor.X, sample.SkyColor.Y, sample.SkyColor.Z),
            _devTools.FogDensity(sample.FogDensity),
            new Vector2(player.X, player.Z),
            _simulationWorld.ElapsedSimulationSeconds
        );
    }

    /**
     * Semua entitas memakai model dummy_person.glb (tabung 1.75 m, titik asal di telapak kaki, jadi tidak perlu diangkat).
     * Urutan matriks XNA dibaca kiri ke kanan: putar dulu, lalu pindahkan. Atan2(X, Z) mengubah arah hadap menjadi
     * sudut putar (yaw). Jika model/shader gagal dimuat, dipakai kubus 1 m yang diangkat 0.5 m agar alasnya di tanah.
     */
    private void DrawEntities()
    {
        if ( _litModelEffect is not null && DrawEntityModels(_litModelEffect) )
        {
            return;
        }

        _characterEffect.View = _camera.View;
        _characterEffect.Projection = _camera.Projection;
        _characterEffect.DiffuseColor = Vector3.One;
        var entities = _simulationWorld.Entities;
        for ( var entityIndex = 0; entityIndex < entities.Count; entityIndex++ )
        {
            var entity = entities[entityIndex];
            var rotation = Matrix.CreateRotationY(MathF.Atan2(entity.Forward.X, entity.Forward.Z));
            _characterEffect.World = rotation * Matrix.CreateTranslation(entity.Position.X, entity.Position.Y + 0.5f, entity.Position.Z);
            _playerCubeMesh.Draw(GraphicsDevice, _characterEffect);
        }
    }

    // Semua entitas sebagai dummy_person.glb dengan effect apa pun (layar atau shadow map). False jika model gagal dimuat.
    private bool DrawEntityModels(IModelEffect effect)
    {
        if ( _dummyPersonMesh is null )
        {
            return false;
        }

        var entities = _simulationWorld.Entities;
        for ( var entityIndex = 0; entityIndex < entities.Count; entityIndex++ )
        {
            var entity = entities[entityIndex];
            var rotation = Matrix.CreateRotationY(MathF.Atan2(entity.Forward.X, entity.Forward.Z));
            // shortcut: duduk = model dipendekkan sesuai Height tanpa koreksi normal (benar untuk tabung dummy), ganti saat ada animasi duduk.
            var heightScale = entity.Height / SimEntity.StandingHeightMeters;
            var worldMatrix = Matrix.CreateScale(1f, heightScale, 1f) * rotation * Matrix.CreateTranslation(entity.Position.X, entity.Position.Y, entity.Position.Z);
            var tint = entity.Kind == EntityKind.Player ? PlayerTint : OtherEntityTint;
            effect.Draw(GraphicsDevice, _dummyPersonMesh, worldMatrix, tint);
        }

        return true;
    }

    /**
     * Membaca peta JSON. Gagal (file hilang atau isi rusak) hanya dicatat ke konsol; dunia tetap jalan tanpa peta.
     * Static karena dipanggil dari penginisialisasi field _simulationWorld, sebelum constructor berjalan.
     */
    private static MapDefinition? LoadMap(string mapPath)
    {
        try
        {
            using var stream = TitleContainer.OpenStream(mapPath);
            using var reader = new StreamReader(stream);
            return MapDefinition.Parse(reader.ReadToEnd());
        }
        // Semua jenis error ditangkap: file hilang, JSON rusak, atau data peta tidak sah.
        catch ( Exception exception )
        {
            Console.Error.WriteLine($"Pralaya: peta {mapPath} gagal dimuat ({exception.Message}), dunia tanpa peta.");
            return null;
        }
    }

    /**
     * Model dinding (per jenis) dan furnitur peta (butuh LitModel.fx; tanpa shader itu tidak digambar, tidak ada kubus
     * pengganti karena ini hanya dekorasi uji), plus permukaan air (Water.fx).
     */
    private void LoadMapModels()
    {
        var map = _simulationWorld.Map;
        if ( map is null )
        {
            return;
        }

        LoadWater(map);
        var lampLights = new List<(Vector3 Position, Vector2 Forward)>();
        foreach ( var item in map.Furniture )
        {
            if ( item.Model == FurnitureFootprints.WallLampModel )
            {
                lampLights.Add(FurnitureFootprints.WallLampLight(item));
            }
        }

        _lampLights = lampLights.ToArray();
        if ( _litModelEffect is null )
        {
            return;
        }

        var pieces = _simulationWorld.Architecture.Pieces;
        _wallMeshes = new StaticGlbMesh?[pieces.Count];
        _wallMatrices = new Matrix[pieces.Count];
        _wallCutTargets = new bool[pieces.Count];
        _wallCutAmounts = new float[pieces.Count];
        for ( var pieceIndex = 0; pieceIndex < pieces.Count; pieceIndex++ )
        {
            var piece = pieces[pieceIndex];
            var modelName = piece.Kind switch
            {
                ModularPieceKind.WallWindow => "Architecture/wall_window",
                ModularPieceKind.WallDoorFrame => "Architecture/wall_door_frame",
                _ => "Architecture/wall_solid",
            };
            _wallMeshes[pieceIndex] = LoadMapMesh(modelName);
            _wallMatrices[pieceIndex] = CellPlacement(piece.GridX, piece.GridZ, piece.FacingRadians);
        }

        var furniture = map.Furniture;
        _furnitureMeshes = new StaticGlbMesh?[furniture.Count];
        _furnitureMatrices = new Matrix[furniture.Count];
        _furnitureIsLamp = new bool[furniture.Count];
        for ( var furnitureIndex = 0; furnitureIndex < furniture.Count; furnitureIndex++ )
        {
            var item = furniture[furnitureIndex];
            _furnitureMeshes[furnitureIndex] = LoadMapMesh(item.Model);
            _furnitureMatrices[furnitureIndex] = CellPlacement(item.GridX, item.GridZ, ( int )item.Facing * ( MathF.PI * 0.5f ));
            _furnitureIsLamp[furnitureIndex] = item.Model == FurnitureFootprints.WallLampModel;
        }
    }

    /**
     * Shader shadow map dan render target bayangan. Jika ShadowDepth.fx gagal dimuat, ShadowRenderer tetap dibuat
     * (tanpa bayangan) supaya shader tanah dan model selalu punya tekstur bayangan yang sah.
     */
    private void LoadShadows()
    {
        ShadowDepthEffect? depthEffect = null;
        var effect = TryLoadContent<Effect>("Shaders/ShadowDepth");
        try
        {
            depthEffect = effect is null ? null : new ShadowDepthEffect(effect);
        }
        catch ( InvalidOperationException exception )
        {
            Console.Error.WriteLine($"Pralaya: {exception.Message} Bayangan dimatikan.");
        }

        if ( depthEffect is null )
        {
            Console.Error.WriteLine("Pralaya: shader Shaders/ShadowDepth gagal dimuat, dunia digambar tanpa bayangan.");
        }

        _shadowRenderer = new ShadowRenderer(GraphicsDevice, depthEffect);
    }

    /**
     * Ambient occlusion tanah untuk seluruh dunia (160 x 160 m x 4 titik per meter = 640 x 640 piksel, ~1.6 MB),
     * dihitung sekali dari collider diam (dinding, furnitur, peti) dan dipasang di shader tanah.
     */
    private void BakeGroundOcclusion()
    {
        if ( _terrainEffect is null )
        {
            return;
        }

        const int worldSize = ( int )( SimulationWorld.WorldMaxMeters - SimulationWorld.WorldMinMeters );
        var occlusion = GroundOcclusion.Bake(_simulationWorld.StaticColliders, SimulationWorld.WorldMinMeters, SimulationWorld.WorldMinMeters, worldSize, worldSize);
        var pixels = new Color[occlusion.Length];
        for ( var pixelIndex = 0; pixelIndex < occlusion.Length; pixelIndex++ )
        {
            pixels[pixelIndex] = new Color(occlusion[pixelIndex], occlusion[pixelIndex], occlusion[pixelIndex], ( byte )255);
        }

        var size = worldSize * GroundOcclusion.TexelsPerMeter;
        _groundOcclusionMap = new Texture2D(GraphicsDevice, size, size, false, SurfaceFormat.Color);
        _groundOcclusionMap.SetData(pixels);
        _terrainEffect.SetGroundOcclusion(_groundOcclusionMap, new Vector2(SimulationWorld.WorldMinMeters), worldSize);
    }

    /**
     * Menyiapkan cahaya frame ini lalu menggambar shadow map: kamera matahari mengikuti pemain, lampu menyala sesuai jam
     * (DayNightCycle.LampIntensity), dan hanya lampu terdekat pemain (maksimal MaxLamps, dalam LampActiveDistanceMeters)
     * yang dihitung. Dipanggil sebelum render target layar/dunia dipasang, karena pass bayangan memakai render target sendiri.
     */
    private void RenderShadowMaps()
    {
        var sunDirection = DayNightCycle.SunDirectionAt(_simulationWorld.Clock.TimeOfDayHours);
        var player = _simulationWorld.Player.Position;
        var focus = new Vector3(player.X, 0f, player.Z);
        _shadowRenderer.UpdateSun(focus, MathF.Max(MinimumSunShadowRadiusMeters, _camera.Distance * SunShadowRadiusPerCameraMeter), new Vector3(sunDirection.X, sunDirection.Y, sunDirection.Z));
        UpdateLamps(focus);
        if ( !_shadowRenderer.CanRender )
        {
            return;
        }

        _shadowRenderer.BeginSunPass(GraphicsDevice);
        DrawShadowCasters(includeLamps: true);
        for ( var lampIndex = 0; lampIndex < ShadowRenderer.MaxLamps; lampIndex++ )
        {
            if ( _shadowRenderer.IsLampActive(lampIndex) )
            {
                _shadowRenderer.BeginLampPass(GraphicsDevice, lampIndex);
                // Model lampu sendiri tidak ikut: kapnya akan menutupi semua cahaya lampu itu.
                DrawShadowCasters(includeLamps: false);
            }
        }

        GraphicsDevice.SetRenderTarget(null);
    }

    // Semua benda padat yang bisa membuat bayangan; tanah tidak ikut karena hampir datar.
    private void DrawShadowCasters(bool includeLamps)
    {
        var depthEffect = _shadowRenderer.DepthEffect;
        DrawEntityModels(depthEffect);
        DrawContainerModels(depthEffect);
        DrawMapModels(depthEffect, includeLamps);
    }

    // Mengisi slot lampu ShadowRenderer dengan lampu terdekat pemain; lampu mati (siang) mengosongkan semua slot.
    private void UpdateLamps(Vector3 focus)
    {
        var intensity = DayNightCycle.LampIntensity(_simulationWorld.Clock.TimeOfDayHours);
        var usedSlots = 0;
        if ( intensity > 0.01f )
        {
            // Pilih terdekat dulu: tandai lampu yang sudah dipakai lewat jarak minimum yang naik bertahap (tanpa memori baru).
            var previousDistance = -1f;
            for ( ; usedSlots < ShadowRenderer.MaxLamps; usedSlots++ )
            {
                var nearestIndex = -1;
                var nearestDistance = LampActiveDistanceMeters;
                for ( var lampIndex = 0; lampIndex < _lampLights.Length; lampIndex++ )
                {
                    var distance = Vector3.Distance(_lampLights[lampIndex].Position, focus);
                    if ( distance > previousDistance && distance < nearestDistance )
                    {
                        nearestIndex = lampIndex;
                        nearestDistance = distance;
                    }
                }

                if ( nearestIndex < 0 )
                {
                    break;
                }

                var (position, forward) = _lampLights[nearestIndex];
                _shadowRenderer.SetLamp(usedSlots, position, forward, LampRadiusMeters, LampColor * intensity);
                previousDistance = nearestDistance;
            }
        }

        for ( var lampIndex = usedSlots; lampIndex < ShadowRenderer.MaxLamps; lampIndex++ )
        {
            _shadowRenderer.ClearLamp(lampIndex);
        }
    }

    // Shader dan mesh air. Gagal dimuat = air tidak digambar (dasar kolam tetap terlihat), cukup dicatat ke konsol.
    private void LoadWater(MapDefinition map)
    {
        var effect = TryLoadContent<Effect>("Shaders/Water");
        if ( effect is null )
        {
            Console.Error.WriteLine("Pralaya: shader Shaders/Water gagal dimuat, permukaan air tidak digambar.");
            return;
        }

        try
        {
            _waterEffect = new WaterEffect(effect);
        }
        catch ( InvalidOperationException exception )
        {
            Console.Error.WriteLine($"Pralaya: {exception.Message} Permukaan air tidak digambar.");
            return;
        }

        _waterMesh = WaterMesh.Create(GraphicsDevice, map);
    }

    // Memuat Content/Models/<modelName>.glb sekali saja; model yang gagal dicatat sekali lalu disimpan sebagai null.
    private StaticGlbMesh? LoadMapMesh(string modelName)
    {
        if ( _mapMeshCache.TryGetValue(modelName, out var cachedMesh) )
        {
            return cachedMesh;
        }

        var modelPath = $"Content/Models/{modelName}.glb";
        StaticGlbMesh? mesh = null;
        try
        {
            mesh = StaticGlbMesh.Load(GraphicsDevice, modelPath);
        }
        // Sama seperti dummy_person: file hilang atau .glb rusak bisa gagal di banyak titik.
        catch ( Exception exception )
        {
            Console.Error.WriteLine($"Pralaya: model {modelPath} gagal dimuat ({exception.Message}), dilewati.");
        }

        _mapMeshCache[modelName] = mesh;
        return mesh;
    }

    /**
     * Matriks model aset modular di sel (gridX, gridZ): origin aset ada di tengah bawah sel, jadi digeser ke pusat sel.
     * Aset menempel di sisi -Z sel saat tanpa putaran (North); Facing berputar searah jarum jam dilihat dari atas,
     * sedangkan CreateRotationY positif berlawanan arah jarum jam, karena itu sudutnya dibalik (minus).
     * Contoh: sel (2, 3) dengan halfCell = 0.5f dan facingRadians = 0 menempatkan model di titik dunia (2.5, 0, 3.5).
     */
    private static Matrix CellPlacement(int gridX, int gridZ, float facingRadians)
    {
        const float halfCell = TerrainConstants.ModularGridMeters * 0.5f;
        return Matrix.CreateRotationY(-facingRadians) * Matrix.CreateTranslation(gridX + halfCell, 0f, gridZ + halfCell);
    }

    /**
     * Dinding dan furnitur peta dengan effect apa pun (layar atau shadow map); loop for dengan array yang sudah disiapkan.
     * Lampu dinding bercahaya (glow) sesuai kekuatan lampu saat ini; includeLamps = false melewatinya (pass bayangan lampu).
     */
    private void DrawMapModels(IModelEffect effect, bool includeLamps)
    {
        for ( var wallIndex = 0; wallIndex < _wallMeshes.Length; wallIndex++ )
        {
            var mesh = _wallMeshes[wallIndex];
            if ( mesh is not null )
            {
                // Potongan turun dari puncak dinding ke sisa rendah; SmoothStep agar gerakannya melambat di ujung.
                var cutAmount = _wallCutAmounts[wallIndex];
                var cutHeight = cutAmount <= 0f
                    ? IModelEffect.NoCutHeight
                    : MathHelper.Lerp(TerrainConstants.WallHeightMeters + 0.05f, WallCutaway.StubHeightMeters, MathHelper.SmoothStep(0f, 1f, cutAmount));
                effect.Draw(GraphicsDevice, mesh, _wallMatrices[wallIndex], Color.White, 0f, cutHeight);
            }
        }

        var lampGlow = DayNightCycle.LampIntensity(_simulationWorld.Clock.TimeOfDayHours) * LampGlowStrength;
        for ( var furnitureIndex = 0; furnitureIndex < _furnitureMeshes.Length; furnitureIndex++ )
        {
            var mesh = _furnitureMeshes[furnitureIndex];
            var isLamp = _furnitureIsLamp[furnitureIndex];
            if ( mesh is not null && ( includeLamps || !isLamp ) )
            {
                effect.Draw(GraphicsDevice, mesh, _furnitureMatrices[furnitureIndex], Color.White, isLamp ? lampGlow : 0f);
            }
        }
    }

    /**
     * Permukaan air (Water.fx): riak, pantulan langit, buih pantai, dan ikut cahaya siang-malam + kabut.
     * - BlendState.NonPremultiplied: warna shader belum dikali alpha, jadi pakai campuran "alpha biasa".
     * - DepthStencilState.DepthRead: air tetap tertutup tanah yang lebih tinggi, tetapi tidak menulis depth
     *   supaya tidak menutupi apa pun yang digambar sesudahnya.
     */
    private void DrawWater(in AtmosphereFrame atmosphere)
    {
        if ( _waterMesh is null || _waterEffect is null )
        {
            return;
        }

        _waterEffect.SetFrame(_camera.View, _camera.Projection, _camera.Position, atmosphere);
        GraphicsDevice.BlendState = BlendState.NonPremultiplied;
        GraphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
        _waterMesh.Draw(GraphicsDevice, _waterEffect.Effect);
        GraphicsDevice.BlendState = BlendState.Opaque;
        GraphicsDevice.DepthStencilState = DepthStencilState.Default;
    }

    /**
     * Memuat shader tanah dan 5 teksturnya sekali di LoadContent. Jika ada yang gagal, dicatat ke konsol
     * dan tanah tetap digambar polos (BasicEffect) agar game tetap jalan.
     */
    private void LoadTerrainEffect()
    {
        var effect = TryLoadContent<Effect>("Shaders/TerrainSplat");
        var grass = TryLoadContent<Texture2D>("Textures/Terrain/forrest_ground_01_diff_1k");
        var dirt = TryLoadContent<Texture2D>("Textures/Terrain/forest_ground_06_diff_1k");
        var sand = TryLoadContent<Texture2D>("Textures/Terrain/dense_sand_diff_1k");
        var asphalt = TryLoadContent<Texture2D>("Textures/Terrain/asphalt_02_diff_1k");
        var pebbles = TryLoadContent<Texture2D>("Textures/Terrain/dry_river_pebbles_diff_1k");
        if ( effect is null || grass is null || dirt is null || sand is null || asphalt is null || pebbles is null )
        {
            Console.Error.WriteLine("Pralaya: shader/tekstur tanah gagal dimuat, tanah digambar polos.");
            return;
        }

        try
        {
            _terrainEffect = new TerrainSplatEffect(effect, grass, dirt, sand, asphalt, pebbles);
        }
        catch ( InvalidOperationException exception )
        {
            Console.Error.WriteLine($"Pralaya: {exception.Message} Tanah digambar polos.");
        }
    }

    /**
     * Memuat model entitas dan shader-nya sekali di LoadContent. Kegagalan (file hilang, .glb rusak, shader gagal)
     * hanya dicatat ke konsol, lalu DrawEntities memakai kubus pengganti.
     */
    private void LoadEntityModel()
    {
        var effect = TryLoadContent<Effect>("Shaders/LitModel");
        if ( effect is null )
        {
            Console.Error.WriteLine("Pralaya: shader Shaders/LitModel gagal dimuat, entitas dan peti digambar sebagai kubus polos.");
            return;
        }

        try
        {
            // Cahaya dan kabut diatur tiap frame dari jam dunia (CurrentAtmosphere).
            _litModelEffect = new LitModelEffect(effect);
        }
        catch ( InvalidOperationException exception )
        {
            Console.Error.WriteLine($"Pralaya: {exception.Message} Entitas dan peti digambar sebagai kubus polos.");
            return;
        }

        _litCrateMesh = StaticGlbMesh.CreateBox(GraphicsDevice, CrateColor);
        _litGroundPileMesh = StaticGlbMesh.CreateBox(GraphicsDevice, GroundPileColor);
        try
        {
            _dummyPersonMesh = StaticGlbMesh.Load(GraphicsDevice, DummyPersonModelPath);
        }
        // Semua jenis error ditangkap (sama seperti TryLoadContent): file .glb rusak bisa gagal di banyak titik pembacaan JSON.
        catch ( Exception exception )
        {
            Console.Error.WriteLine($"Pralaya: model {DummyPersonModelPath} gagal dimuat ({exception.Message}), entitas digambar sebagai kubus.");
        }
    }

    /**
     * Peti (kubus coklat) dan tumpukan lantai (kotak abu-abu pipih) di tengah kotak gridnya. Yang dalam jangkauan pemain
     * digambar terang, yang di luar jangkauan diredupkan lewat DiffuseColor (warna titik dikali warna ini),
     * jadi pemain langsung tahu apa yang bisa dibuka tanpa perlu ikon tambahan. Tumpukan lantai kosong tidak digambar.
     */
    private void DrawWorldContainers()
    {
        if ( _litModelEffect is not null && DrawContainerModels(_litModelEffect) )
        {
            return;
        }

        var playerTileX = _simulationWorld.PlayerTileX;
        var playerTileZ = _simulationWorld.PlayerTileZ;
        var containers = _simulationWorld.Containers;
        for ( var containerIndex = 0; containerIndex < containers.Count; containerIndex++ )
        {
            var container = containers[containerIndex];
            var isCrate = container.Kind == WorldContainerKind.Crate;
            if ( !isCrate && container.Items.IsEmpty )
            {
                continue;
            }

            var isInReach = container.TileDistanceTo(playerTileX, playerTileZ) <= SimulationWorld.AccessRadiusTiles;
            var size = ContainerSize(isCrate);
            _characterEffect.DiffuseColor = isInReach ? Vector3.One : new Vector3(0.55f);
            // Kubus pengganti 1 m berpusat di 0, jadi diangkat setengah tingginya.
            _characterEffect.World =
                Matrix.CreateScale(size) *
                Matrix.CreateTranslation(container.TileX + 0.5f, size.Y * 0.5f, container.TileZ + 0.5f);
            ( isCrate ? _crateMesh : _groundPileMesh ).Draw(GraphicsDevice, _characterEffect);
        }

        _characterEffect.DiffuseColor = Vector3.One;
    }

    // Ukuran (lebar, tinggi, panjang) peti atau tumpukan lantai dalam meter.
    private static Vector3 ContainerSize(bool isCrate) => isCrate
        ? new Vector3(WorldContainer.CrateWidthMeters, WorldContainer.CrateHeightMeters, WorldContainer.CrateWidthMeters)
        : new Vector3(0.6f, 0.12f, 0.6f);

    /**
     * Peti dan tumpukan lantai sebagai kotak terang (LitModel / shadow map), alas di Y = 0. Warna sudah di titiknya,
     * tint hanya meredupkan yang di luar jangkauan. False jika kotak terang tidak tersedia (pakai kubus pengganti).
     */
    private bool DrawContainerModels(IModelEffect effect)
    {
        if ( _litCrateMesh is null || _litGroundPileMesh is null )
        {
            return false;
        }

        var playerTileX = _simulationWorld.PlayerTileX;
        var playerTileZ = _simulationWorld.PlayerTileZ;
        var containers = _simulationWorld.Containers;
        for ( var containerIndex = 0; containerIndex < containers.Count; containerIndex++ )
        {
            var container = containers[containerIndex];
            var isCrate = container.Kind == WorldContainerKind.Crate;
            if ( !isCrate && container.Items.IsEmpty )
            {
                continue;
            }

            var isInReach = container.TileDistanceTo(playerTileX, playerTileZ) <= SimulationWorld.AccessRadiusTiles;
            var worldMatrix = Matrix.CreateScale(ContainerSize(isCrate)) * Matrix.CreateTranslation(container.TileX + 0.5f, 0f, container.TileZ + 0.5f);
            effect.Draw(GraphicsDevice, isCrate ? _litCrateMesh : _litGroundPileMesh, worldMatrix, isInReach ? Color.White : OutOfReachTint);
        }

        return true;
    }

    /**
     * Menggambar dunia 3D di RESOLUTION pilihan pemain. Jika sama dengan ukuran layar, langsung ke layar (tanpa biaya tambahan).
     * Jika beda (layar penuh FHD dengan resolusi 1280 x 720, atau jendela yang diperkecil), dunia digambar ke _worldRenderTarget
     * lalu diskalakan ke layar dengan rasio tetap (bar hitam jika rasio layar berbeda). UI tetap digambar di ukuran asli layar
     * sesudahnya, jadi teks tetap tajam dan posisi klik mouse tetap cocok.
     */
    private void DrawWorldAtResolution()
    {
        RenderShadowMaps();
        var resolution = _settings.Resolution;
        var screen = GraphicsDevice.Viewport;
        if ( resolution.Width == screen.Width && resolution.Height == screen.Height )
        {
            DrawWorld();
            return;
        }

        EnsureWorldRenderTarget(resolution.Width, resolution.Height);
        GraphicsDevice.SetRenderTarget(_worldRenderTarget);
        DrawWorld();
        GraphicsDevice.SetRenderTarget(null);

        GraphicsDevice.Clear(Color.Black);
        _spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp, null, null);
        _spriteBatch.Draw(_worldRenderTarget, WorldDestination(), Color.White);
        _spriteBatch.End();
    }

    /**
     * Kotak di layar tempat gambar dunia ditampilkan: skala terbesar yang masih muat tanpa mengubah rasio RESOLUTION,
     * diletakkan di tengah (bar hitam di sisanya). Sama dengan layar penuh jika RESOLUTION = ukuran layar.
     * Dipakai saat menggambar dan saat memetakan klik mouse ke dunia 3D, jadi keduanya selalu cocok.
     */
    private Rectangle WorldDestination()
    {
        var resolution = _settings.Resolution;
        var screen = GraphicsDevice.Viewport;
        var scale = MathF.Min(screen.Width / ( float )resolution.Width, screen.Height / ( float )resolution.Height);
        var drawWidth = ( int )( resolution.Width * scale );
        var drawHeight = ( int )( resolution.Height * scale );
        return new Rectangle(( screen.Width - drawWidth ) / 2, ( screen.Height - drawHeight ) / 2, drawWidth, drawHeight);
    }

    /**
     * Memastikan _worldRenderTarget ada dan berukuran width x height (dengan depth buffer untuk 3D).
     * Hanya dibuat ulang jika ukurannya berubah, supaya tidak memesan memori GPU setiap frame.
     */
    private void EnsureWorldRenderTarget(int width, int height)
    {
        if ( _worldRenderTarget is not null && _worldRenderTarget.Width == width && _worldRenderTarget.Height == height )
        {
            return;
        }

        _worldRenderTarget?.Dispose();
        _worldRenderTarget = new RenderTarget2D(GraphicsDevice, width, height, false, SurfaceFormat.Color, DepthFormat.Depth24);
    }

    /**
     * Memuat aset lewat Content.Load dengan aman: jika file tidak ditemukan atau rusak,
     * kembalikan null daripada membuat game langsung berhenti (crash).
     * Memakai tipe generik <T> dengan syarat "where T : class" agar method ini bisa dipakai
     * untuk berbagai jenis aset referensi (seperti SpriteFont atau Texture2D) sekaligus boleh mengembalikan null.
     */
    private T? TryLoadContent<T>(string assetName) where T : class
    {
        try
        {
            return Content.Load<T>(assetName);
        }
        // Tangkap semua error pemuatan aset agar game tetap bisa berjalan dengan tampilan seadanya.
        catch
        {
            return null;
        }
    }
}
