using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Pralaya.Core.Input;
// Memberi nama alias karena Pralaya.Core memakai Vector2 standar .NET, bukan Vector2 milik MonoGame.
using NumericVector2 = System.Numerics.Vector2;

namespace Pralaya.Engine.Input;

/**
 * Pusat pembacaan input untuk Keyboard (WASD/Panah + Enter/Esc), Mouse (hover/klik), dan GamePad.
 *
 * Dipisah ke kelas tersendiri agar layar-layar UI maupun simulasi tidak membaca Keyboard/Mouse langsung
 * secara terpisah. Dengan satu pintu input: status tombol konsisten dalam satu frame, area mati stik (deadzone)
 * cukup diatur di satu tempat, dan tombol yang baru ditekan tidak memicu aksi ganda saat berpindah layar.
 * Dibuat "sealed" karena cukup ada satu implementasi pengarah input di Engine.
 *
 * Cara kerjanya: simpan kondisi tombol di frame sebelumnya (previous) dan frame sekarang (current).
 * Sebuah tombol dianggap "baru saja ditekan" jika sekarang sedang ditekan TETAPI di frame lalu belum ditekan,
 * sehingga menahan tombol beberapa frame hanya memicu aksi satu kali (misal saat memilih menu).
 *
 * Semua status input di sini bertipe struct (nilai ringan), jadi menyalinnya setiap frame tidak
 * memesan memori baru dan tidak membebani performa game.
 */
public sealed class InputRouter
{
    // Pasangan status frame lalu dan frame sekarang untuk tiap perangkat agar kita bisa mendeteksi tombol baru ditekan/dilepas.
    private KeyboardState _previousKeyboardState;
    private KeyboardState _currentKeyboardState;
    private MouseState _previousMouseState;
    private MouseState _currentMouseState;
    private GamePadState _previousGamePadState;
    private GamePadState _currentGamePadState;
    // Jenis gamepad yang terpasang (Xbox, PlayStation, dll.); bawaannya Xbox sampai terdeteksi.
    private InputDeviceKind _connectedGamePadKind = InputDeviceKind.Xbox;

    // Posisi kursor mouse dalam piksel jendela game, dihitung dari pojok kiri atas (0, 0).
    public Point MousePosition => _currentMouseState.Position;

    /**
     * Bernilai true hanya pada frame ketika mouse digeser. Dipakai untuk hover menu supaya
     * kursor yang diam di atas tombol tidak terus-menerus merebut pilihan dari keyboard atau GamePad.
     */
    public bool HasMouseMoved => _currentMouseState.Position != _previousMouseState.Position;

    /**
     * Selisih putaran scroll mouse sejak frame lalu. ScrollWheelValue adalah total kumulatif sejak game
     * dimulai, jadi perubahan per frame = sekarang - sebelumnya. 1 notch roda = 120 unit (positif = ke atas).
     */
    public int ScrollWheelDelta => _currentMouseState.ScrollWheelValue - _previousMouseState.ScrollWheelValue;

    // Perangkat yang terakhir dipakai pemain; dipakai UI untuk menampilkan petunjuk tombol yang sesuai.
    public InputDeviceKind ActiveDevice { get; private set; } = InputDeviceKind.KeyboardMouse;

    /**
     * Bernilai true hanya pada frame pertama tombol kiri mouse ditekan (sekarang Pressed, frame lalu Released).
     * Menahan tombol kiri tidak akan memicu klik berulang-ulang.
     */
    public bool IsLeftClickJustPressed =>
        _currentMouseState.LeftButton == ButtonState.Pressed &&
        _previousMouseState.LeftButton == ButtonState.Released;

    // Bernilai true selama tombol kiri mouse ditahan (dipakai untuk menggeser slider dan drag & drop item).
    public bool IsLeftButtonDown => _currentMouseState.LeftButton == ButtonState.Pressed;

    // Tombol kiri mouse baru dilepas (akhir drag & drop, atau klik yang tidak jadi drag).
    public bool IsLeftClickJustReleased =>
        _currentMouseState.LeftButton == ButtonState.Released &&
        _previousMouseState.LeftButton == ButtonState.Pressed;

    // Klik kanan baru ditekan: aksi cepat di slot inventory, atau menu konteks di dunia (peti, lantai, karakter).
    public bool IsRightClickJustPressed =>
        _currentMouseState.RightButton == ButtonState.Pressed &&
        _previousMouseState.RightButton == ButtonState.Released;

    /**
     * Area mati stik kiri (0..1) untuk gerak pemain; di bawah nilai ini dorongan stik dianggap nol.
     * Diisi dari pengaturan pemain (GameSettings.StickDeadzone) oleh SurvivalGame.
     */
    public float StickDeadzone { get; set; } = 0.2f;

    /**
     * Tahan-untuk-ulang (key repeat) arah kiri/kanan, seperti keyboard di editor teks: setelah ditahan 0.35 detik,
     * arah dianggap ditekan lagi setiap 0.05 detik. Dipakai slider agar nilai bisa digeser cepat dengan menahan tombol.
     */
    private const float RepeatDelaySeconds = 0.35f;
    private const float RepeatIntervalSeconds = 0.05f;
    private int _heldHorizontalDirection;
    private float _heldHorizontalSeconds;
    private float _nextHorizontalRepeatSeconds;

    /**
     * Arah ulang kiri/kanan pada frame ini: -1 atau +1 saat pengulangan terjadi, 0 jika tidak.
     * Tidak termasuk tekanan pertama (itu tetap dibaca lewat IsMenuLeftPressed/IsMenuRightPressed).
     */
    public int MenuHorizontalRepeat { get; private set; }

    /**
     * Dipanggil tepat satu kali di awal SurvivalGame.Update.
     * Menggeser status sekarang menjadi status sebelumnya, lalu membaca status input terbaru dari sistem.
     * Parameter elapsedSeconds dibutuhkan untuk menghitung durasi tombol arah ditahan pada fitur
     * tahan-untuk-ulang (UpdateHorizontalRepeat) agar kecepatan geser slider tetap sama di semua FPS.
     */
    public void Update(float elapsedSeconds)
    {
        // Langkah 1: simpan status frame ini sebagai "frame sebelumnya".
        _previousKeyboardState = _currentKeyboardState;
        _previousMouseState = _currentMouseState;
        _previousGamePadState = _currentGamePadState;

        // Langkah 2: baca status terbaru dari keyboard, mouse, dan gamepad pertama (game ini single-player).
        _currentKeyboardState = Keyboard.GetState();
        _currentMouseState = Mouse.GetState();
        _currentGamePadState = GamePad.GetState(PlayerIndex.One);

        UpdateActiveDevice();
        UpdateHorizontalRepeat(elapsedSeconds);
    }

    // Menghitung lama arah kiri/kanan ditahan dan menyalakan MenuHorizontalRepeat sesuai jadwal pengulangan.
    private void UpdateHorizontalRepeat(float elapsedSeconds)
    {
        MenuHorizontalRepeat = 0;
        var direction = IsMenuLeftHeld() ? -1 : IsMenuRightHeld() ? 1 : 0;
        // Arah berubah atau dilepas: mulai hitung dari awal (tekanan pertama tidak diulang sebelum jeda awal).
        if ( direction != _heldHorizontalDirection )
        {
            _heldHorizontalDirection = direction;
            _heldHorizontalSeconds = 0f;
            _nextHorizontalRepeatSeconds = RepeatDelaySeconds;
            return;
        }

        if ( direction == 0 )
        {
            return;
        }

        _heldHorizontalSeconds += elapsedSeconds;
        if ( _heldHorizontalSeconds >= _nextHorizontalRepeatSeconds )
        {
            MenuHorizontalRepeat = direction;
            _nextHorizontalRepeatSeconds += RepeatIntervalSeconds;
        }
    }

    // Arah kiri sedang ditahan (A, Panah Kiri, D-Pad Kiri, atau stik kiri didorong ke kiri lebih dari setengah).
    private bool IsMenuLeftHeld() =>
        _currentKeyboardState.IsKeyDown(Keys.A) ||
        _currentKeyboardState.IsKeyDown(Keys.Left) ||
        _currentGamePadState.IsButtonDown(Buttons.DPadLeft) ||
        _currentGamePadState.ThumbSticks.Left.X < -0.5f;

    // Arah kanan sedang ditahan (D, Panah Kanan, D-Pad Kanan, atau stik kiri didorong ke kanan lebih dari setengah).
    private bool IsMenuRightHeld() =>
        _currentKeyboardState.IsKeyDown(Keys.D) ||
        _currentKeyboardState.IsKeyDown(Keys.Right) ||
        _currentGamePadState.IsButtonDown(Buttons.DPadRight) ||
        _currentGamePadState.ThumbSticks.Left.X > 0.5f;

    /**
     * Mendeteksi perangkat mana yang sedang disentuh pemain agar UI bisa menyesuaikan
     * label petunjuk tombol (misalnya "Enter" untuk keyboard, atau "A"/"Cross" untuk gamepad).
     */
    private void UpdateActiveDevice()
    {
        /**
         * Cek merek gamepad cukup sekali saat baru tersambung (sekarang terhubung, frame lalu belum),
         * supaya tidak membacanya berulang-ulang setiap frame.
         */
        if ( _currentGamePadState.IsConnected && !_previousGamePadState.IsConnected )
        {
            _connectedGamePadKind = InputDeviceClassifier.FromGamePadName(GamePad.GetCapabilities(PlayerIndex.One).DisplayName);
        }

        /**
         * Gamepad dianggap sedang dipakai jika ada tombol/D-Pad yang berubah atau stik kiri didorong lebih dari 0.5.
         * Kita memakai LengthSquared() > 0.25f (karena 0.5 kuadrat = 0.25) agar tidak perlu menghitung akar kuadrat.
         * Batas 0.5 ini juga mencegah stik yang sedikit goyang saat dilepas mengaktifkan mode gamepad.
         */
        var isGamePadTouched = _currentGamePadState.IsConnected && (
            _currentGamePadState.Buttons != _previousGamePadState.Buttons ||
            _currentGamePadState.DPad != _previousGamePadState.DPad ||
            _currentGamePadState.ThumbSticks.Left.LengthSquared() > 0.25f
        );

        if ( isGamePadTouched )
        {
            ActiveDevice = _connectedGamePadKind;
        }
        /**
         * Keyboard/mouse dianggap aktif jika ada tombol ditekan, kursor bergerak, atau klik kiri ditahan.
         * Memakai GetPressedKeyCount() (bukan GetPressedKeys()) agar tidak membuat array baru setiap frame.
         */
        else if ( _currentKeyboardState.GetPressedKeyCount() > 0 ||
                  _currentMouseState.Position != _previousMouseState.Position ||
                  _currentMouseState.LeftButton == ButtonState.Pressed )
        {
            ActiveDevice = InputDeviceKind.KeyboardMouse;
        }
    }

    // Bernilai true pada frame ketika tombol Esc (keyboard) atau Start (gamepad) baru ditekan untuk buka/tutup menu jeda.
    public bool IsPauseTogglePressed() =>
        IsKeyJustPressed(Keys.Escape) ||
        IsButtonJustPressed(Buttons.Start);

    /**
     * Bernilai true saat pemain menekan arah atas di menu (W, Panah Atas, D-Pad Atas, atau stik kiri didorong ke atas).
     * Stik dicek saat baru melewati angka 0.5 agar menahan stik hanya menggeser pilihan satu kali.
     */
    public bool IsMenuUpPressed() =>
        IsKeyJustPressed(Keys.W) ||
        IsKeyJustPressed(Keys.Up) ||
        IsButtonJustPressed(Buttons.DPadUp) ||
        ( _currentGamePadState.ThumbSticks.Left.Y > 0.5f && _previousGamePadState.ThumbSticks.Left.Y <= 0.5f );

    /**
     * Bernilai true saat pemain menekan arah bawah di menu (S, Panah Bawah, D-Pad Bawah, atau stik kiri didorong ke bawah).
     * Di MonoGame, sumbu Y stik ke atas bernilai positif, jadi ke bawah bernilai negatif.
     */
    public bool IsMenuDownPressed() =>
        IsKeyJustPressed(Keys.S) ||
        IsKeyJustPressed(Keys.Down) ||
        IsButtonJustPressed(Buttons.DPadDown) ||
        ( _currentGamePadState.ThumbSticks.Left.Y < -0.5f && _previousGamePadState.ThumbSticks.Left.Y >= -0.5f );

    // Bernilai true saat pemain menekan arah kiri di menu (A, Panah Kiri, D-Pad Kiri, atau stik kiri didorong ke kiri).
    public bool IsMenuLeftPressed() =>
        IsKeyJustPressed(Keys.A) ||
        IsKeyJustPressed(Keys.Left) ||
        IsButtonJustPressed(Buttons.DPadLeft) ||
        ( _currentGamePadState.ThumbSticks.Left.X < -0.5f && _previousGamePadState.ThumbSticks.Left.X >= -0.5f );

    // Bernilai true saat pemain menekan arah kanan di menu (D, Panah Kanan, D-Pad Kanan, atau stik kiri didorong ke kanan).
    public bool IsMenuRightPressed() =>
        IsKeyJustPressed(Keys.D) ||
        IsKeyJustPressed(Keys.Right) ||
        IsButtonJustPressed(Buttons.DPadRight) ||
        ( _currentGamePadState.ThumbSticks.Left.X > 0.5f && _previousGamePadState.ThumbSticks.Left.X <= 0.5f );

    // Kembali dari layar menu (Settings): Esc/Start seperti menutup menu jeda, ditambah tombol B gamepad.
    public bool IsMenuBackPressed() =>
        IsPauseTogglePressed() ||
        IsButtonJustPressed(Buttons.B);

    // Menerapkan pengaturan di layar Settings: F (keyboard) atau Y / Segitiga (gamepad).
    public bool IsApplyPressed() =>
        IsKeyJustPressed(Keys.F) ||
        IsButtonJustPressed(Buttons.Y);

    // Reset kelompok pengaturan yang sedang disorot ke nilai bawaan: R (keyboard) atau X / Kotak (gamepad).
    public bool IsResetPressed() =>
        IsKeyJustPressed(Keys.R) ||
        IsButtonJustPressed(Buttons.X);

    // Pindah ke tab sebelumnya: Q (keyboard) atau tombol bahu kiri LB/L1 (gamepad).
    public bool IsTabPreviousPressed() =>
        IsKeyJustPressed(Keys.Q) ||
        IsButtonJustPressed(Buttons.LeftShoulder);

    // Pindah ke tab berikutnya: E (keyboard) atau tombol bahu kanan RB/R1 (gamepad).
    public bool IsTabNextPressed() =>
        IsKeyJustPressed(Keys.E) ||
        IsButtonJustPressed(Buttons.RightShoulder);

    // Membuka inventory saat bermain: Tab atau I (keyboard), Y / Segitiga (gamepad), mirip game konsol.
    public bool IsInventoryTogglePressed() =>
        IsKeyJustPressed(Keys.Tab) ||
        IsKeyJustPressed(Keys.I) ||
        IsButtonJustPressed(Buttons.Y);

    // Menutup inventory: tombol pembukanya lagi, atau Esc/B/Start seperti kembali dari menu.
    public bool IsInventoryClosePressed() =>
        IsInventoryTogglePressed() ||
        IsMenuBackPressed();

    /**
     * Lari ditahan: Shift (keyboard) atau pelatuk kanan RT / R2 (gamepad). Memakai IsKeyDown/IsButtonDown (ditahan),
     * bukan "baru ditekan", karena lari berlangsung selama tombol ditekan.
     */
    public bool IsSprintHeld =>
        _currentKeyboardState.IsKeyDown(Keys.LeftShift) ||
        _currentKeyboardState.IsKeyDown(Keys.RightShift) ||
        _currentGamePadState.IsButtonDown(Buttons.RightTrigger);

    // Memakai item di inventory (makan/minum/obat): F (keyboard) atau X / Kotak (gamepad).
    public bool IsUseItemPressed() =>
        IsKeyJustPressed(Keys.F) ||
        IsButtonJustPressed(Buttons.X);

    // Memindah semua isi panel yang difokuskan ke panel seberang: R (keyboard). Gamepad lewat menu radial (RT dipakai lari).
    public bool IsMoveAllPressed() => IsKeyJustPressed(Keys.R);

    /**
     * Menu radial pin / aksi item: tahan Q (keyboard) atau LB / L1 (gamepad). "JustPressed" membuka menu,
     * "Held" dibaca tiap frame karena melepas tombol = memilih entri yang ditunjuk. Klik kanan tidak membuka menu ini
     * (klik kanan = menu konteks dunia), tetapi menahannya tetap dihitung "Held" agar menu konteks bisa tahan-lepas juga.
     */
    public bool IsRadialJustPressed() =>
        IsKeyJustPressed(Keys.Q) ||
        IsButtonJustPressed(Buttons.LeftShoulder);

    // Menu konteks tanpa mouse: E (keyboard) atau A / Cross (gamepad), untuk wadah terdekat atau diri sendiri.
    public bool IsInteractPressed() =>
        IsKeyJustPressed(Keys.E) ||
        IsButtonJustPressed(Buttons.A);

    public bool IsRadialHeld =>
        _currentKeyboardState.IsKeyDown(Keys.Q) ||
        _currentGamePadState.IsButtonDown(Buttons.LeftShoulder) ||
        _currentMouseState.RightButton == ButtonState.Pressed;

    // Stik kanan (-1..1, Y ke atas positif) untuk membidik entri menu radial.
    public Vector2 RightStick => _currentGamePadState.ThumbSticks.Right;

    /**
     * Navigasi slot saat inventory terbuka: HANYA tombol panah dan D-pad. WASD dan stik kiri tetap menggerakkan pemain,
     * karena inventory tidak menghentikan permainan (seperti PUBG / Project Zomboid).
     */
    public bool IsNavUpPressed() => IsKeyJustPressed(Keys.Up) || IsButtonJustPressed(Buttons.DPadUp);

    public bool IsNavDownPressed() => IsKeyJustPressed(Keys.Down) || IsButtonJustPressed(Buttons.DPadDown);

    public bool IsNavLeftPressed() => IsKeyJustPressed(Keys.Left) || IsButtonJustPressed(Buttons.DPadLeft);

    public bool IsNavRightPressed() => IsKeyJustPressed(Keys.Right) || IsButtonJustPressed(Buttons.DPadRight);

    // Tombol angka 1-9 lalu 0 untuk pin 1-10; mengembalikan nomor pin 0..9 yang baru ditekan, atau -1.
    public int PinKeyPressed()
    {
        for ( var pinIndex = 0; pinIndex < PinKeys.Length; pinIndex++ )
        {
            if ( IsKeyJustPressed(PinKeys[pinIndex]) )
            {
                return pinIndex;
            }
        }

        return -1;
    }

    private static readonly Keys[] PinKeys = [Keys.D1, Keys.D2, Keys.D3, Keys.D4, Keys.D5, Keys.D6, Keys.D7, Keys.D8, Keys.D9, Keys.D0];

    // Panel DevTools (jam, kabut, collider, wireframe): F1 (keyboard) atau Back / View / Share (gamepad).
    public bool IsDevToolsTogglePressed() =>
        IsKeyJustPressed(Keys.F1) ||
        IsButtonJustPressed(Buttons.Back);

    /**
     * Arah kiri/kanan yang sedang DITAHAN dari tombol panah atau D-pad saja (-1, 0, +1), untuk slider yang bergeser
     * terus selama ditahan. WASD dan stik kiri tidak dihitung karena tetap menggerakkan pemain.
     */
    public int NavHorizontalHeld =>
        _currentKeyboardState.IsKeyDown(Keys.Left) || _currentGamePadState.IsButtonDown(Buttons.DPadLeft) ? -1 :
        _currentKeyboardState.IsKeyDown(Keys.Right) || _currentGamePadState.IsButtonDown(Buttons.DPadRight) ? 1 : 0;

    // DevTools (khusus developer, keyboard saja): F3 = garis collider, F4 = wireframe dunia 3D.
    public bool IsDebugCollidersTogglePressed() => IsKeyJustPressed(Keys.F3);

    public bool IsDebugWireframeTogglePressed() => IsKeyJustPressed(Keys.F4);

    // Bernilai true pada frame ketika tombol Enter, Space, atau tombol A gamepad baru ditekan untuk memilih menu.
    public bool IsMenuConfirmPressed() =>
        IsKeyJustPressed(Keys.Enter) ||
        IsKeyJustPressed(Keys.Space) ||
        IsButtonJustPressed(Buttons.A);

    /**
     * Menghasilkan arah gerak pemain di dunia 3D (sumbu X dan Z), sudah diputar 45 derajat agar
     * tombol "atas" benar-benar menggerakkan karakter ke atas layar mengikuti kamera isometrik.
     * Berbeda dari menu, berjalan mengecek apakah tombol sedang ditahan (IsKeyDown), bukan baru ditekan.
     * includeArrowKeys = false saat inventory/menu radial terbuka, karena tombol panah dipakai navigasi di sana.
     * Contoh: menekan W saja memberi inputY = -1 -> worldX = -0.71, worldZ = -0.71 (bergerak lurus ke atas layar).
     */
    public NumericVector2 GetIsometricMoveVector(bool includeArrowKeys = true)
    {
        // Koordinat input layar: X ke kanan positif, Y ke bawah positif (seperti posisi piksel layar).
        var inputX = 0f;
        var inputY = 0f;

        // Tekan atas (W / Panah Atas) mengarah ke Y negatif di koordinat layar.
        if ( _currentKeyboardState.IsKeyDown(Keys.W) || ( includeArrowKeys && _currentKeyboardState.IsKeyDown(Keys.Up) ) )
        {
            inputY -= 1f;
        }

        // Tekan bawah; memakai += dan -= supaya jika W dan S ditekan bersamaan hasilnya 0 (diam).
        if ( _currentKeyboardState.IsKeyDown(Keys.S) || ( includeArrowKeys && _currentKeyboardState.IsKeyDown(Keys.Down) ) )
        {
            inputY += 1f;
        }

        // Tekan kiri mengarah ke X negatif.
        if ( _currentKeyboardState.IsKeyDown(Keys.A) || ( includeArrowKeys && _currentKeyboardState.IsKeyDown(Keys.Left) ) )
        {
            inputX -= 1f;
        }

        // Tekan kanan mengarah ke X positif.
        if ( _currentKeyboardState.IsKeyDown(Keys.D) || ( includeArrowKeys && _currentKeyboardState.IsKeyDown(Keys.Right) ) )
        {
            inputX += 1f;
        }

        if ( _currentGamePadState.IsConnected )
        {
            // Nilai stik kiri berkisar antara -1 sampai 1 pada tiap sumbu.
            var leftStick = _currentGamePadState.ThumbSticks.Left;
            /**
             * Area mati (dead zone): stik hanya dianggap digerakkan jika dorongannya > StickDeadzone.
             * Dibandingkan dalam bentuk kuadrat (LengthSquared vs deadzone^2) agar tidak perlu menghitung akar kuadrat.
             */
            if ( leftStick.LengthSquared() > StickDeadzone * StickDeadzone )
            {
                /**
                 * Gerakan stik menimpa input keyboard agar kecepatan analog (jalan pelan/cepat) tetap terjaga.
                 * Nilai Y dibalik karena di stik Y positif = atas, sedangkan di layar Y positif = bawah.
                 */
                inputX = leftStick.X;
                inputY = -leftStick.Y;
            }
        }

        // Jika tidak ada input sama sekali, langsung kembalikan nol.
        if ( inputX == 0f && inputY == 0f )
        {
            return NumericVector2.Zero;
        }

        /**
         * Putar arah input layar sebesar 45 derajat agar selaras dengan sudut kamera isometrik.
         * Nilai 0.70710678f adalah cos(45°) = sin(45°) = 1/akar(2), ditulis langsung agar tidak perlu menghitung akar tiap frame.
         */
        const float inverseSqrt2 = 0.70710678f;
        /**
         * Campur sumbu X dan Y dengan bobot sama besar supaya menekan "atas" menggerakkan pemain
         * secara diagonal di peta dunia—yang terlihat lurus ke atas dari sudut pandang kamera.
         */
        var worldX = ( inputX + inputY ) * inverseSqrt2;
        var worldZ = ( inputY - inputX ) * inverseSqrt2;
        // Catatan: menahan dua tombol arah sekaligus (misal W+D) menghasilkan panjang vektor akar(2) dan belum dinormalkan di sini.
        return new NumericVector2(worldX, worldZ);
    }

    // Bernilai true hanya pada frame pertama tombol keyboard ditekan (sekarang ditekan, frame lalu tidak).
    private bool IsKeyJustPressed(Keys key) =>
        _currentKeyboardState.IsKeyDown(key) && !_previousKeyboardState.IsKeyDown(key);

    // Bernilai true hanya pada frame pertama tombol gamepad ditekan (sekarang ditekan, frame lalu tidak).
    private bool IsButtonJustPressed(Buttons button) =>
        _currentGamePadState.IsButtonDown(button) && !_previousGamePadState.IsButtonDown(button);
}
