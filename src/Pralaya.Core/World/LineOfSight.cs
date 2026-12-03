using System.Numerics;

namespace Pralaya.Core.World;

/**
 * Garis pandang pemain gaya Project Zomboid: hanya area yang benar-benar bisa dilihat mata karakter yang terlihat jelas.
 * Area di balik dinding, atau di luar sudut pandang depan 140 derajat, digelapkan oleh
 * shader, dan entitas lain di sana tidak digambar sama sekali.
 *
 * Caranya (raycast 2D di bidang XZ): dari mata pemain ditembakkan RayCount sinar ke segala arah; tiap sinar mencatat jarak
 * ke dinding pertama yang menghalanginya (Distances). Hasilnya berupa "peta jarak per sudut" yang diunggah Engine sebagai
 * tekstur 1 baris, lalu shader cukup membandingkan jarak pixel ke pemain dengan jarak dinding di sudut yang sama.
 * - Dinding padat dan tiang kusen pintu menghalangi; lubang pintu dan jendela tidak (bisa melihat keluar lewat jendela).
 * - Furnitur dan peti tidak menghalangi karena lebih rendah dari mata.
 * Dibuat sebagai class (bukan static) karena menyimpan hasil dan buffer dinding yang dipakai ulang tiap frame tanpa alokasi.
 * Konteks: Update dipanggil Engine (SurvivalGame.Update) tiap frame; CanSee dipakai untuk menyembunyikan entitas.
 */
public sealed class LineOfSight
{
    public const int RayCount = 720;
    public const float MaxDistanceMeters = 40f;
    /**
     * Ujung kerucut pandang tepat di tengah karakter, tetapi dibulatkan: sudut titik dihitung dengan
     * dot(offset, forward) / sqrt(jarak^2 + ConeRoundingMeters^2). Jauh dari pemain hasilnya sama dengan cos sudut biasa,
     * dekat pemain nilainya mengecil, jadi batas kerucut melengkung (ujung tumpul ~0.2 m di depan tengah badan).
     */
    public const float ConeRoundingMeters = 0.6f;
    // Badan karakter sendiri (sedikit lebih besar dari radius pemain 0.25 m) tidak digelapkan di shader; tanah di bawahnya tetap ikut kerucut.
    public const float BodyRadiusMeters = 0.26f;
    // Setengah sudut pandang depan: total 140 derajat.
    public static readonly float HalfFieldOfViewRadians = 70f * ( MathF.PI / 180f );
    // Permukaan dinding sendiri (tebal 15 cm) masih dianggap terlihat walaupun sedikit di belakang titik kena sinar.
    public const float WallSurfaceToleranceMeters = 0.2f;
    // Kecepatan sudut pandang mengikuti arah hadap pemain (makin besar makin cepat), agar kerucutnya berputar halus.
    private const float TurnSpeed = 12f;

    private readonly List<(Vector2 Min, Vector2 Max)> _blockers = new(256);

    public LineOfSight()
    {
        Array.Fill(Distances, MaxDistanceMeters);
    }

    // Jarak dinding pertama untuk sinar ke-i, ke arah sudut (i + 0.5) / RayCount x 360 derajat dari +X menuju +Z.
    public float[] Distances { get; } = new float[RayCount];
    public Vector2 Eye { get; private set; }
    public Vector2 Forward { get; private set; } = Vector2.UnitY;

    /**
     * eye = posisi pemain (X, Z), forward = arah hadapnya (X, Z), elapsedSeconds = durasi frame untuk menghaluskan putaran.
     * forward panjang 0 (pemain belum pernah bergerak) mempertahankan arah sebelumnya.
     */
    public void Update(IReadOnlyList<ModularCellPiece> pieces, Vector2 eye, Vector2 forward, float elapsedSeconds)
    {
        Eye = eye;
        if ( forward.LengthSquared() > 1e-6f )
        {
            var blended = Vector2.Lerp(Forward, Vector2.Normalize(forward), 1f - MathF.Exp(-TurnSpeed * elapsedSeconds));
            // Berbalik 180 derajat tepat bisa membuat hasil campuran bernilai nol: langsung pakai arah baru.
            Forward = blended.LengthSquared() > 1e-6f ? Vector2.Normalize(blended) : Vector2.Normalize(forward);
        }

        CollectBlockers(pieces, eye);
        for ( var rayIndex = 0; rayIndex < RayCount; rayIndex++ )
        {
            var angle = ( rayIndex + 0.5f ) * ( MathF.Tau / RayCount );
            Distances[rayIndex] = CastRay(eye, new Vector2(MathF.Cos(angle), MathF.Sin(angle)));
        }
    }

    // True jika titik (X, Z) bisa dilihat pemain: dalam jangkauan, di kerucut pandang depan, dan tidak terhalang dinding.
    public bool CanSee(Vector2 point)
    {
        var offset = point - Eye;
        var distance = offset.Length();
        if ( distance <= 1e-4f )
        {
            return true;
        }

        if ( distance > MaxDistanceMeters )
        {
            return false;
        }

        var roundedCosine = Vector2.Dot(offset, Forward) / MathF.Sqrt(( distance * distance ) + ( ConeRoundingMeters * ConeRoundingMeters ));
        if ( roundedCosine < MathF.Cos(HalfFieldOfViewRadians) )
        {
            return false;
        }

        var angle = MathF.Atan2(offset.Y, offset.X);
        var rayIndex = ( int )MathF.Floor(angle / MathF.Tau * RayCount);
        rayIndex = ( ( rayIndex % RayCount ) + RayCount ) % RayCount;
        return distance <= Distances[rayIndex] + WallSurfaceToleranceMeters;
    }

    // Dinding dalam jangkauan pandang disimpan sebagai kotak 2D sekali per frame, supaya 720 sinar tidak menghitung ulang semuanya.
    private void CollectBlockers(IReadOnlyList<ModularCellPiece> pieces, Vector2 eye)
    {
        const float halfCell = TerrainConstants.ModularGridMeters * 0.5f;
        const float reach = MaxDistanceMeters + TerrainConstants.ModularGridMeters;
        _blockers.Clear();
        for ( var pieceIndex = 0; pieceIndex < pieces.Count; pieceIndex++ )
        {
            var piece = pieces[pieceIndex];
            var cellCenter = new Vector2(piece.GridX + halfCell, piece.GridZ + halfCell);
            if ( piece.Kind == ModularPieceKind.WallWindow || Vector2.DistanceSquared(cellCenter, eye) > reach * reach )
            {
                continue;
            }

            if ( piece.Kind == ModularPieceKind.WallDoorFrame )
            {
                _blockers.Add(CellOrientation.WallStrip(piece.GridX, piece.GridZ, piece.Facing, -halfCell, -TerrainConstants.DoorPassageHalfWidthMeters));
                _blockers.Add(CellOrientation.WallStrip(piece.GridX, piece.GridZ, piece.Facing, TerrainConstants.DoorPassageHalfWidthMeters, halfCell));
                continue;
            }

            _blockers.Add(CellOrientation.WallStrip(piece.GridX, piece.GridZ, piece.Facing, -halfCell, halfCell));
        }
    }

    // Jarak terdekat sinar ke kotak penghalang (uji slab 2D); kotak yang berisi mata sendiri diabaikan.
    private float CastRay(Vector2 origin, Vector2 direction)
    {
        var nearest = MaxDistanceMeters;
        foreach ( var (min, max) in _blockers )
        {
            if ( origin.X >= min.X && origin.X <= max.X && origin.Y >= min.Y && origin.Y <= max.Y )
            {
                continue;
            }

            var enter = 0f;
            var exit = nearest;
            if ( Slab(origin.X, direction.X, min.X, max.X, ref enter, ref exit) && Slab(origin.Y, direction.Y, min.Y, max.Y, ref enter, ref exit) )
            {
                nearest = enter;
            }
        }

        return nearest;
    }

    private static bool Slab(float start, float delta, float min, float max, ref float enter, ref float exit)
    {
        if ( MathF.Abs(delta) < 1e-6f )
        {
            return start >= min && start <= max;
        }

        var near = ( min - start ) / delta;
        var far = ( max - start ) / delta;
        if ( near > far )
        {
            (near, far) = (far, near);
        }

        enter = MathF.Max(enter, near);
        exit = MathF.Min(exit, far);
        return enter <= exit;
    }
}
