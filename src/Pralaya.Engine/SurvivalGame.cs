using Matek.Core.Settings;
using Matek.Core.Simulation;
using Matek.Core.UI;
using Matek.Engine.Camera;
using Matek.Engine.Input;
using Matek.Engine.Rendering;
using Matek.Engine.Settings;
using Matek.Engine.UI.Components;
using Matek.Engine.UI.Hud;
using Matek.Engine.UI.Screens;
using Matek.Engine.UI.Theme;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

// Gaya penulisan namespace satu baris (C# 10+): seluruh isi file ini otomatis masuk ke Matek.Engine.
namespace Matek.Engine;

/**
 * Kelas Game utama yang memisahkan logika simulasi (Matek.Core) dari urusan menggambar di layar (GPU).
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
    // Dunia simulasi murni (tanpa GPU); kelas ini hanya membaca posisinya untuk digambar.
    private readonly SimulationWorld _simulationWorld = new();
    // Kamera isometrik yang menghitung sudut pandang setiap frame.
    private readonly IsometricCamera _camera = new();
    // Satu pintu pembaca input (keyboard, mouse, gamepad) agar semua layar memakai kondisi tombol yang sama per frame.
    private readonly InputRouter _inputRouter = new();
    // Layar-layar UI dibuat sekali di awal agar tidak memesan memori baru saat berpindah layar.
    private readonly SplashScreen _splashScreen = new();
    private readonly MainMenuScreen _mainMenuScreen = new();
    private readonly PauseMenuScreen _pauseMenuScreen = new();
    private readonly SettingsScreen _settingsScreen = new();
    private readonly FpsCounter _fpsCounter = new();

    /**
     * Pengaturan pemain, dimuat dari file saat game dibuka dan disimpan saat keluar dari layar Settings.
     * _settingsReturnScreen mencatat layar asal (Main Menu atau Gameplay dengan menu jeda) untuk tombol kembali.
     */
    private readonly string _settingsPath = GameSettingsStore.DefaultPath;
    private GameSettings _settings;
    private GameScreenId _settingsReturnScreen = GameScreenId.MainMenu;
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
    // Shader bawaan MonoGame (warna + pencahayaan dasar), dipakai sementara untuk menggambar tanah.
    private BasicEffect _fallbackTerrainEffect = null!;
    // Bentuk 3D (titik dan segitiga) di memori GPU untuk setiap petak tanah world (satu mesh per chunk).
    private readonly List<TerrainChunkMesh> _chunkMeshes = new();
    // Shader & mesh kubus placeholder karakter (dibuat di kode, belum memakai model .glb dari Blender).
    private BasicEffect _characterEffect = null!;
    private CubeMesh _playerCubeMesh = null!;
    // Kanvas gambar sementara di memori GPU (tanda "?" berarti boleh kosong/null sebelum dibuat).
    private RenderTarget2D? _uiRenderTarget;
    // Font boleh bernilai null: jika file font gagal dimuat, game tetap berjalan tanpa crash.
    private SpriteFont? _uiFont;
    private SpriteFont? _uiSmallFont;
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
        GameSettingsApplier.ApplyGraphics(this, _graphics, _settings, applyNow: false);

        // Folder tempat file aset (.xnb) disimpan dan dicari oleh Content.Load.
        Content.RootDirectory = "Content";
        // Tampilkan panah kursor mouse karena menu bisa diklik.
        IsMouseVisible = true;
        // Izinkan pemain menarik tepi jendela untuk mengubah ukuran layar.
        Window.AllowUserResizing = true;
        Window.Title = "Matek // Isometric Survival";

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

        // Kirim data semua petak tanah dari CPU ke memori kartu grafis satu kali saja (5x5 = 25 mesh).
        foreach ( var chunk in _simulationWorld.Chunks )
        {
            _chunkMeshes.Add(new TerrainChunkMesh(GraphicsDevice, chunk));
        }

        // Muat font dari folder Content (tanpa ekstensi .xnb). Jika gagal, nilainya jadi null agar game tidak langsung mati.
        _uiFont = TryLoadContent<SpriteFont>("Fonts/UIFont");
        _uiSmallFont = TryLoadContent<SpriteFont>("Fonts/UISmallFont");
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

        // 4. Saat Bermain & Menu Jeda (Pause)
        // Menu jeda selalu diperbarui agar bisa mendeteksi tombol Esc/Start kapan saja.
        var pauseAction = _pauseMenuScreen.Update(_inputRouter, GraphicsDevice.Viewport);
        if ( pauseAction == PauseMenuOption.QuitToDesktop )
        {
            Exit();
            return;
        }

        // OPTIONS di menu jeda membuka Settings; menu jeda tetap terbuka sehingga saat kembali pemain masih dalam jeda.
        if ( pauseAction == PauseMenuOption.Options )
        {
            OpenSettings(GameScreenId.Gameplay);
            base.Update(gameTime);
            return;
        }

        /**
         * Simulasi dunia hanya menerima angka (waktu frame, arah gerak, status jeda) tanpa tahu soal GPU atau keyboard.
         * Saat menu jeda terbuka (isPaused bernilai true), simulasi otomatis berhenti bersih.
         */
        _simulationWorld.Update(elapsedSeconds, _inputRouter.GetIsometricMoveVector(), isPaused: _pauseMenuScreen.IsVisible);

        // Bekukan kamera saat jeda agar tampilan di belakang menu tidak ikut bergeser.
        if ( !_pauseMenuScreen.IsVisible )
        {
            /**
             * Scroll mouse: 1 notch = 120 unit di MonoGame, jadi dibagi 120 untuk mendapat jumlah notch,
             * lalu dikali kepekaan zoom (persen) dan dibalik arahnya jika INVERT ZOOM menyala.
             */
            var zoomDirection = _settings.InvertZoom ? -1f : 1f;
            _camera.Zoom(_inputRouter.ScrollWheelDelta / 120f * ( _settings.ZoomSensitivity / 100f ) * zoomDirection);
            // Rasio lebar/tinggi layar dikirim agar tampilan 3D tidak terlihat gepeng.
            _camera.Update(GraphicsDevice.Viewport.AspectRatio, _simulationWorld.Player.Position, elapsedSeconds);
        }

        base.Update(gameTime);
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
         * Tahap 1: Gambar dunia 3D lebih dulu.
         * Urutan ini penting: gambar 3D di bawah, lalu tempel UI 2D di atasnya seperti melukis berlapis.
         */
        DrawWorld();

        // Tahap 2: Gambar HUD di atas dunia 3D (disembunyikan saat jeda agar tulisan petunjuk tidak bertumpuk dengan menu jeda).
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
                _inputRouter.ActiveDevice
            );
        }

        // Menu jeda selalu dipanggil di paling atas; jika sedang tidak aktif, ia tidak menggambar apa pun.
        _pauseMenuScreen.Draw(
            _spriteBatch,
            _pixelTexture,
            _splashTitleFont,
            _uiFont,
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
        /**
         * Tanda "?." memastikan Dispose hanya dipanggil jika objeknya tidak null.
         * Urutannya dibuat terbalik dari urutan pembuatan (yang dibuat belakangan dilepas lebih dulu).
         */
        _uiRenderTarget?.Dispose();
        foreach ( var chunkMesh in _chunkMeshes )
        {
            chunkMesh.Dispose();
        }

        _playerCubeMesh?.Dispose();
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
     */
    private void ApplySettings(GameSettings applied)
    {
        var isGraphicsChanged = !_settings.HasSameGraphics(applied);
        _settings = applied;
        if ( isGraphicsChanged )
        {
            GameSettingsApplier.ApplyGraphics(this, _graphics, _settings, applyNow: true);
        }

        GameSettingsApplier.ApplyAudio(_settings);
        if ( !GameSettingsStore.Save(_settingsPath, _settings) )
        {
            Console.Error.WriteLine($"Matek: gagal menyimpan pengaturan ke {_settingsPath}");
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
            Console.Error.WriteLine($"Matek: gagal membaca mode layar, memakai daftar resolusi bawaan ({exception.Message})");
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
        // Isi layar dengan warna latar gelap dan bersihkan catatan kedalaman (depth buffer) dari frame lalu.
        GraphicsDevice.Clear(new Color(18, 22, 24));
        /**
         * Karena SpriteBatch sebelumnya mengubah GPU ke mode 2D, kita harus menyalakan ulang aturan 3D:
         * - DepthStencilState.Default: objek yang lebih dekat menutupi objek yang lebih jauh.
         * - CullCounterClockwise: sisi belakang segitiga yang tidak menghadap kamera tidak perlu digambar.
         */
        GraphicsDevice.DepthStencilState = DepthStencilState.Default;
        GraphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;

        // World memakai Identity karena koordinat titik tanah sudah berada di posisi dunia yang sebenarnya.
        _fallbackTerrainEffect.World = Matrix.Identity;
        // View memindahkan dunia ke sudut pandang kamera, Projection memberi efek perspektif 3D ke layar.
        _fallbackTerrainEffect.View = _camera.View;
        _fallbackTerrainEffect.Projection = _camera.Projection;
        // Satu draw call per chunk (25 total). Loop for, bukan foreach, agar jelas tanpa alokasi di Draw.
        for ( var chunkIndex = 0; chunkIndex < _chunkMeshes.Count; chunkIndex++ )
        {
            _chunkMeshes[chunkIndex].Draw(GraphicsDevice, _fallbackTerrainEffect);
        }

        /**
         * Kubus pemain 1 meter. Urutan matriks XNA dibaca kiri ke kanan: putar dulu, lalu pindahkan.
         * Posisi pemain ada di kaki, jadi kubus diangkat 0.5m agar alasnya pas di tanah.
         * Atan2(X, Z) mengubah arah hadap menjadi sudut putar (yaw) sehingga kubus ikut berbalik saat berjalan.
         */
        var player = _simulationWorld.Player;
        var yawRadians = MathF.Atan2(player.Forward.X, player.Forward.Z);
        _characterEffect.World =
            Matrix.CreateRotationY(yawRadians) *
            Matrix.CreateTranslation(player.Position.X, player.Position.Y + 0.5f, player.Position.Z);
        _characterEffect.View = _camera.View;
        _characterEffect.Projection = _camera.Projection;
        _playerCubeMesh.Draw(GraphicsDevice, _characterEffect);
    }

    /**
     * Memastikan kanvas UI sementara (_uiRenderTarget) sudah ada dan ukurannya sama dengan layar.
     * Hanya dibuat ulang jika ukuran layar berubah, supaya tidak memesan memori GPU setiap frame.
     */
    private void EnsureUiRenderTarget()
    {
        // Math.Max(1, ...) memastikan ukuran minimal 1x1 agar pembuatan RenderTarget2D tidak error saat ukuran 0.
        var viewportWidth = Math.Max(1, GraphicsDevice.Viewport.Width);
        var viewportHeight = Math.Max(1, GraphicsDevice.Viewport.Height);

        // Jika belum dibuat atau ukurannya berbeda setelah resize, buang yang lama lalu buat yang baru.
        if ( _uiRenderTarget is null || _uiRenderTarget.Width != viewportWidth || _uiRenderTarget.Height != viewportHeight )
        {
            _uiRenderTarget?.Dispose();
            _uiRenderTarget = new RenderTarget2D(GraphicsDevice, viewportWidth, viewportHeight);
        }
    }

    /**
     * Memuat aset lewat Content.Load dengan aman: jika file tidak ditemukan atau rusak,
     * kembalikan null daripada membuat game langsung berhenti (crash).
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
