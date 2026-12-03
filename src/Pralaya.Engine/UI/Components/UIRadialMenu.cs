using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Core.Input;
using Pralaya.Core.UI;
using Pralaya.Engine.Input;
using Pralaya.Engine.UI.Theme;

namespace Pralaya.Engine.UI.Components;

// Hasil satu frame menu radial untuk pemanggilnya.
public enum RadialResult : byte
{
    None = 0,
    // Entri dipilih: baca ChosenId (dan ParentId jika dari cincin anak). Menu sudah tertutup.
    Chosen,
    // Masuk ke cincin anak entri ParentId: pemanggil mengisi entri anak dengan AddEntry pada frame ini juga.
    OpenedChild,
    // Ditutup tanpa memilih apa pun.
    Closed
}

/**
 * Menu radial bertingkat (pengganti menu klik kanan + sub-menu ala Project Zomboid) yang nyaman untuk gamepad:
 * - Tahan LB / Q (atau klik kanan untuk menu konteks dunia) untuk membuka, arahkan dengan stik kanan, mouse, atau panah kiri/kanan.
 * - Lepas tombol tahan = pilih entri yang ditunjuk. A / Enter / klik kiri = buka sub-menu (atau pilih jika tidak punya).
 * - B / Esc = kembali dari sub-menu, atau tutup.
 * - Ditekan sebentar (tap) tanpa membidik: menu tetap terbuka sampai dipilih/ditutup, jadi bisa dipakai tanpa menahan.
 * Entri digambar sebagai irisan "pizza" di sekeliling lingkaran tengah (entri 0 di atas, searah jarum jam), tanpa tekstur tambahan.
 * Isi entri diisi pemanggil dengan AddEntry (teks label konstan/nama item + detail di StringBuilder yang dipakai ulang).
 *
 * Alasan pemisahan & `sealed class`: geometri cincin GPU (`VertexPositionColor` + `BasicEffect`), logika bidikan
 * stik/mouse/keyboard, dan state dua tingkat (induk/anak) dipisah dari `GameplayScreen` agar menu konteks dunia
 * maupun quick-action tidak mengotori logika dunia 3D. Dibuat non-static karena memegang buffer vertex, `_effect`,
 * serta `RadialMenuState`.
 *
 * Konteks: dipegang dan dipanggil oleh `SurvivalGame` / layar gameplay. `Open()` dipanggil saat tombol radial
 * atau klik kanan ditekan, diikuti `AddEntry()` untuk mengisi opsi; setiap frame `Update()` dijalankan sebelum input
 * gameplay agar tombol menu tidak memicu aksi lain, dan `Draw()` dijalankan di atas HUD.
 *
 * Contoh: pada layar 1280x720, `_scale` otomatis dihitung agar cincin berdiameter ~660 px muat di bawah bar petunjuk.
 * Jika ada 4 entri (`sector = 90 derajat`), entri 0 berada di arah jam 12 (atas) dan entri 1 di arah jam 3 (kanan).
 */
public sealed class UIRadialMenu
{
    public const int MaxEntries = 10;
    /**
     * Bentuk "pizza": lingkaran penuh di tengah (judul), dikelilingi cincin yang dipotong menjadi irisan per entri.
     * Irisan hanya dipisah celah tipis, dan yang ditunjuk lebih terang dengan garis putih di tepi luarnya.
     */
    // Ukuran penuh (pixel); di layar pendek semuanya diperkecil bersama lewat _scale agar cincin tetap muat.
    private const float CenterRadiusPx = 112f;
    private const float InnerRadiusPx = 122f;
    private const float OuterRadiusPx = 330f;
    private const float AccentWidthPx = 4f;
    // Celah antar irisan (radian, setiap sisi) dan kehalusan busur: 120 potongan per lingkaran penuh.
    private const float SliceGapRadians = 0.012f;
    private const int CircleSegments = 120;
    // Cukup untuk lingkaran tengah + semua irisan + garis tepi irisan yang ditunjuk (3 titik per segitiga).
    private const int MaxVertices = ( CircleSegments * 3 ) + ( ( CircleSegments + MaxEntries ) * 6 * 2 );
    private const int EdgeMarginPx = 12;
    // Ruang atas untuk bar petunjuk menu (ControlHintBar.DrawMenuHints) agar tidak tertimpa cincin.
    private const int TopReservePx = ControlHintBar.MenuHintTopPx + 40;
    // Kursor mouse dalam jarak ini dari pusat = tidak menunjuk apa pun (di dalam lingkaran tengah).
    private const float MouseDeadzonePx = 56f;
    private const float StickAimThresholdSquared = 0.5f * 0.5f;
    // Lebih singkat dari ini = tap: menu tidak tertutup saat tombol dilepas.
    private const float TapSeconds = 0.25f;
    private static readonly Color CenterColor = new Color(14, 14, 14) * 0.96f;
    private static readonly Color SliceColor = new Color(28, 28, 28) * 0.92f;
    private static readonly Color SliceHoverColor = new Color(72, 72, 72) * 0.96f;
    private static readonly Color SliceDisabledColor = new Color(18, 18, 18) * 0.85f;

    private readonly Level _root = new();
    private readonly Level _child = new();
    // Titik segitiga irisan, dibuat sekali dan diisi ulang tiap frame (tanpa memori baru).
    private readonly VertexPositionColor[] _vertices = new VertexPositionColor[MaxVertices];
    private int _vertexCount;
    private BasicEffect? _effect;
    private Vector2 _center;
    // Pengali ukuran cincin (1 = ukuran penuh), dihitung saat Open dari tinggi layar.
    private float _scale = 1f;
    private string _rootTitle = string.Empty;
    private string _childTitle = string.Empty;
    private float _heldSeconds;
    // true setelah tap: tombol tahan tidak lagi dibaca, menu menunggu pilihan/tutup.
    private bool _isSticky;

    public RadialMenuState State { get; } = new();

    public bool IsOpen => State.IsOpen;

    // Id entri yang dipilih/dibuka (berlaku setelah Update mengembalikan Chosen atau OpenedChild).
    public int ChosenId { get; private set; } = -1;

    // Id entri induk cincin anak yang sedang/terakhir terbuka (-1 = pilihan dari cincin utama).
    public int ParentId { get; private set; } = -1;

    private Level Current => State.Depth == 0 ? _root : _child;

    /**
     * Membuka menu berpusat di center (dijepit agar seluruh cincin muat di layar) dengan judul di tengah.
     * Setelah ini pemanggil mengisi entri cincin utama dengan AddEntry.
     */
    public void Open(Vector2 center, Viewport viewport, string title)
    {
        _scale = Math.Clamp(( viewport.Height - TopReservePx - ( EdgeMarginPx * 2 ) ) / ( OuterRadiusPx * 2f ), 0.5f, 1f);
        var outer = OuterRadiusPx * _scale;
        var reach = outer + EdgeMarginPx;
        _center = new Vector2(
            MathF.Round(Math.Clamp(center.X, reach, Math.Max(reach, viewport.Width - reach))),
            MathF.Round(Math.Clamp(center.Y, TopReservePx + outer, Math.Max(TopReservePx + outer, viewport.Height - reach)))
        );
        _rootTitle = title;
        _root.Count = 0;
        _child.Count = 0;
        ChosenId = -1;
        ParentId = -1;
        _heldSeconds = 0f;
        _isSticky = false;
        State.Open();
    }

    public void Close() => State.Close();


    /**
     * Menambah entri ke cincin yang sedang tampil. hasChildren = punya sub-menu (dibuka dengan A/Enter/klik),
     * canChoose = bisa dipilih langsung (lepas tombol / A). Entri tanpa keduanya digambar redup (tidak tersedia).
     * Kembalian = penampung teks detail kecil di bawah label (sudah dikosongkan).
     */
    public StringBuilder AddEntry(string label, int id, bool hasChildren, bool canChoose)
    {
        var level = Current;
        var entryIndex = Math.Min(level.Count, MaxEntries - 1);
        level.Count = entryIndex + 1;
        level.Labels[entryIndex] = label;
        level.Ids[entryIndex] = id;
        level.HasChildren[entryIndex] = hasChildren;
        level.CanChoose[entryIndex] = canChoose;
        return level.Details[entryIndex].Clear();
    }

    // Memproses input satu frame. Dipanggil sebelum input lain agar tombol yang dipakai menu tidak ikut memicu aksi lain.
    public RadialResult Update(InputRouter inputRouter, float elapsedSeconds)
    {
        if ( !State.IsOpen )
        {
            return RadialResult.None;
        }

        var level = Current;
        Aim(inputRouter, level.Count);

        // Saat mode tap, menekan tombol menu / interact (E) / klik kanan lagi juga menutup (seperti toggle).
        if ( inputRouter.IsMenuBackPressed() || ( _isSticky && ( inputRouter.IsRadialJustPressed() || inputRouter.IsInteractPressed() || inputRouter.IsRightClickJustPressed ) ) )
        {
            if ( !State.Back() )
            {
                Close();
                return RadialResult.Closed;
            }

            return RadialResult.None;
        }

        var hovered = State.HoveredIndex;
        if ( hovered >= 0 && ( inputRouter.IsMenuConfirmPressed() || inputRouter.IsLeftClickJustPressed ) )
        {
            if ( level.HasChildren[hovered] && State.Depth == 0 )
            {
                ParentId = level.Ids[hovered];
                _childTitle = level.Labels[hovered];
                State.EnterChild();
                _child.Count = 0;
                return RadialResult.OpenedChild;
            }

            return level.CanChoose[hovered] ? Choose(level, hovered) : RadialResult.None;
        }

        if ( _isSticky )
        {
            return RadialResult.None;
        }

        if ( inputRouter.IsRadialHeld )
        {
            _heldSeconds += elapsedSeconds;
            return RadialResult.None;
        }

        // Tombol tahan dilepas: pilih yang ditunjuk; tap tanpa bidikan membuat menu tetap terbuka.
        if ( hovered >= 0 && level.CanChoose[hovered] )
        {
            return Choose(level, hovered);
        }

        if ( _heldSeconds < TapSeconds && hovered < 0 )
        {
            _isSticky = true;
            return RadialResult.None;
        }

        Close();
        return RadialResult.Closed;
    }

    /**
     * Menggambar menu di atas semua UI lain beserta bar petunjuknya. Tiga tahap: SpriteBatch (gelapkan layar),
     * segitiga berwarna (lingkaran tengah + irisan, lewat BasicEffect dengan proyeksi 2D seukuran layar), lalu SpriteBatch lagi (teks).
     */
    public void Draw(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont uiFont, SpriteFont smallFont, Viewport viewport, InputDeviceKind device)
    {
        if ( !State.IsOpen )
        {
            return;
        }

        var level = Current;
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, null);
        spriteBatch.Draw(pixelTexture, new Rectangle(0, 0, viewport.Width, viewport.Height), Color.Black * 0.45f);
        spriteBatch.End();

        DrawShapes(spriteBatch.GraphicsDevice, viewport, level);

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, null);
        // Tengah: judul cincin (di sub-menu ditambah judul induk kecil di atasnya).
        var titleTop = _center.Y - ( uiFont.LineSpacing * 0.5f );
        if ( State.Depth > 0 )
        {
            UITheme.DrawCenteredText(spriteBatch, smallFont, _rootTitle, _center.X, titleTop - smallFont.LineSpacing - 2, UITheme.TextMuted);
        }

        UITheme.DrawCenteredText(spriteBatch, uiFont, State.Depth > 0 ? _childTitle : _rootTitle, _center.X, titleTop, UITheme.TextActive);
        for ( var entryIndex = 0; entryIndex < level.Count; entryIndex++ )
        {
            DrawSliceText(spriteBatch, uiFont, smallFont, level, entryIndex);
        }

        ControlHintBar.DrawMenuHints(spriteBatch, pixelTexture, smallFont, ControlHints.Radial(device), viewport);
        spriteBatch.End();
    }

    // Lingkaran tengah, satu irisan per entri, dan garis tepi luar irisan yang ditunjuk; satu draw call.
    private void DrawShapes(GraphicsDevice graphicsDevice, Viewport viewport, Level level)
    {
        _vertexCount = 0;
        var inner = InnerRadiusPx * _scale;
        var outer = OuterRadiusPx * _scale;
        AddArc(0f, MathF.Tau, 0f, CenterRadiusPx * _scale, CenterColor);
        var sector = MathF.Tau / Math.Max(1, level.Count);
        for ( var entryIndex = 0; entryIndex < level.Count; entryIndex++ )
        {
            var isHovered = entryIndex == State.HoveredIndex;
            var isAvailable = level.HasChildren[entryIndex] || level.CanChoose[entryIndex];
            var color = isHovered ? SliceHoverColor : isAvailable ? SliceColor : SliceDisabledColor;
            var start = ( entryIndex * sector ) - ( sector * 0.5f ) + SliceGapRadians;
            var end = ( entryIndex * sector ) + ( sector * 0.5f ) - SliceGapRadians;
            AddArc(start, end, inner, outer, color);
            if ( isHovered )
            {
                AddArc(start, end, outer - AccentWidthPx, outer, Color.White);
            }
        }

        // shortcut: efek dibuat sekali saat menu pertama digambar dan tidak di-Dispose (hidup selama game), pindah ke LoadContent jika UI punya siklus muat sendiri.
        _effect ??= new BasicEffect(graphicsDevice) { VertexColorEnabled = true, LightingEnabled = false, TextureEnabled = false };
        _effect.World = Matrix.Identity;
        _effect.View = Matrix.Identity;
        // Proyeksi 2D: 1 unit = 1 pixel, (0, 0) di kiri atas seperti SpriteBatch.
        _effect.Projection = Matrix.CreateOrthographicOffCenter(0f, viewport.Width, viewport.Height, 0f, 0f, 1f);
        graphicsDevice.BlendState = BlendState.AlphaBlend;
        graphicsDevice.DepthStencilState = DepthStencilState.None;
        graphicsDevice.RasterizerState = RasterizerState.CullNone;
        foreach ( var pass in _effect.CurrentTechnique.Passes )
        {
            pass.Apply();
            graphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList, _vertices, 0, _vertexCount / 3);
        }
    }

    /**
     * Menambah busur cincin dari sudut start ke end (radian, 0 = atas, searah jarum jam) antara radius inner dan outer.
     * inner = 0 menghasilkan potongan lingkaran penuh (dipakai lingkaran tengah). Tiap potongan busur = 2 segitiga.
     */
    private void AddArc(float start, float end, float inner, float outer, Color color)
    {
        var segments = Math.Max(1, ( int )MathF.Ceiling(( end - start ) / ( MathF.Tau / CircleSegments )));
        var step = ( end - start ) / segments;
        for ( var segmentIndex = 0; segmentIndex < segments && _vertexCount + 6 <= _vertices.Length; segmentIndex++ )
        {
            var angleA = start + ( segmentIndex * step );
            var angleB = angleA + step;
            var innerA = PointAt(angleA, inner);
            var innerB = PointAt(angleB, inner);
            var outerA = PointAt(angleA, outer);
            var outerB = PointAt(angleB, outer);
            _vertices[_vertexCount++] = new VertexPositionColor(innerA, color);
            _vertices[_vertexCount++] = new VertexPositionColor(outerA, color);
            _vertices[_vertexCount++] = new VertexPositionColor(outerB, color);
            _vertices[_vertexCount++] = new VertexPositionColor(innerA, color);
            _vertices[_vertexCount++] = new VertexPositionColor(outerB, color);
            _vertices[_vertexCount++] = new VertexPositionColor(innerB, color);
        }
    }

    private Vector3 PointAt(float angle, float radius) =>
        new(_center.X + ( MathF.Sin(angle) * radius ), _center.Y - ( MathF.Cos(angle) * radius ), 0f);

    // Label dan detail di tengah irisan, ditambah tanda ">" di dekat tepi luar jika entri punya sub-menu.
    private void DrawSliceText(SpriteBatch spriteBatch, SpriteFont uiFont, SpriteFont smallFont, Level level, int entryIndex)
    {
        var (directionX, directionY) = RadialMenuState.DirectionOf(entryIndex, level.Count);
        var middleRadius = ( InnerRadiusPx + OuterRadiusPx ) * 0.5f * _scale;
        var centerX = _center.X + ( directionX * middleRadius );
        var centerY = _center.Y + ( directionY * middleRadius );
        var isHovered = entryIndex == State.HoveredIndex;
        var isAvailable = level.HasChildren[entryIndex] || level.CanChoose[entryIndex];
        var labelColor = !isAvailable ? Color.White * 0.25f : isHovered ? UITheme.TextActive : Color.White * 0.7f;
        var detail = level.Details[entryIndex];
        var contentHeight = uiFont.LineSpacing + ( detail.Length > 0 ? smallFont.LineSpacing : 0 );
        var top = centerY - ( contentHeight * 0.5f );
        UITheme.DrawCenteredText(spriteBatch, uiFont, level.Labels[entryIndex], centerX, top, labelColor);
        if ( detail.Length > 0 )
        {
            var detailWidth = smallFont.MeasureString(detail).X;
            spriteBatch.DrawString(smallFont, detail, new Vector2(MathF.Round(centerX - ( detailWidth * 0.5f )), MathF.Round(top + uiFont.LineSpacing)), UITheme.TextMuted);
        }

        if ( level.HasChildren[entryIndex] && State.Depth == 0 )
        {
            var markRadius = ( OuterRadiusPx * _scale ) - 20f;
            UITheme.DrawCenteredText(
                spriteBatch,
                smallFont,
                ">",
                _center.X + ( directionX * markRadius ),
                _center.Y + ( directionY * markRadius ) - ( smallFont.LineSpacing * 0.5f ),
                labelColor
            );
        }
    }

    /**
     * Bidikan: stik kanan (melepas stik ke tengah tetap mempertahankan pilihan, supaya lepas LB setelahnya tetap memilih),
     * mouse (arah dari pusat; di dekat pusat = tidak ada), atau panah / D-pad kiri-kanan untuk geser satu entri.
     */
    private void Aim(InputRouter inputRouter, int count)
    {
        var stick = inputRouter.RightStick;
        if ( stick.LengthSquared() > StickAimThresholdSquared )
        {
            State.Hover(RadialMenuState.IndexFromDirection(stick.X, -stick.Y, count));
        }
        else if ( inputRouter.HasMouseMoved )
        {
            var offset = inputRouter.MousePosition.ToVector2() - _center;
            State.Hover(offset.LengthSquared() > MouseDeadzonePx * MouseDeadzonePx ? RadialMenuState.IndexFromDirection(offset.X, offset.Y, count) : -1);
        }

        var step = inputRouter.IsNavLeftPressed() ? -1 : inputRouter.IsNavRightPressed() ? 1 : 0;
        if ( step != 0 )
        {
            State.Step(step, count);
        }
    }

    private RadialResult Choose(Level level, int entryIndex)
    {
        ChosenId = level.Ids[entryIndex];
        if ( State.Depth == 0 )
        {
            ParentId = -1;
        }

        Close();
        return RadialResult.Chosen;
    }

    // Isi satu cincin: array tetap berukuran MaxEntries, Count = jumlah yang terpakai.
    private sealed class Level
    {
        public readonly string[] Labels = new string[MaxEntries];
        public readonly StringBuilder[] Details = Enumerable.Range(0, MaxEntries).Select(_ => new StringBuilder(24)).ToArray();
        public readonly int[] Ids = new int[MaxEntries];
        public readonly bool[] HasChildren = new bool[MaxEntries];
        public readonly bool[] CanChoose = new bool[MaxEntries];
        public int Count;
    }
}
