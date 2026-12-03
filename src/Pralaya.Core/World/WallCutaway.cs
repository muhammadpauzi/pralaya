using System.Numerics;

namespace Pralaya.Core.World;

/**
 * Potong dinding (cutaway) gaya Project Zomboid: dinding yang menghalangi pandangan kamera ke pemain dan ke area kecil
 * di sekitarnya dipotong rendah, supaya isi ruangan terlihat. Dinding lain (sisi belakang ruangan, rumah yang jauh) tetap utuh,
 * dan furnitur/prop tidak pernah dipotong.
 *
 * Caranya (raycast sudut pandang): dari beberapa titik ditarik garis lurus ke posisi kamera; dinding yang dilewati garis itu ditandai.
 * - Titik tubuh pemain: kaki, perut, kepala (BodyHeights).
 * - Titik lingkaran di tanah sekitar pemain (2 cincin x RingSamples titik, sampai RevealRadiusMeters). Titik cincin hanya dipakai jika
 *   terlihat dari pemain (garis datar pemain -> titik tidak menembus dinding), supaya area di balik dinding belakang tidak ikut
 *   membuka dinding itu.
 * Lalu potongan diteruskan sepanjang garis dinding yang bersambung (arah hadap & baris sama), supaya satu sisi ruangan terpotong
 * rata dan tidak menyisakan potongan tinggi di sela-selanya.
 * Dinding dianggap kotak padat setebal WallThicknessMeters di sisi belakang selnya (kusen pintu & jendela juga, karena ada ambangnya).
 * Konteks: dipanggil Engine (SurvivalGame.UpdateWallCutaway) tiap frame; Engine yang menghaluskan transisi dan memotong lewat shader.
 */
public static class WallCutaway
{
    // Tinggi sisa dinding yang dipotong (meter), cukup untuk tetap terlihat batas ruangannya.
    public const float StubHeightMeters = 0.35f;
    public const float RevealRadiusMeters = 2.5f;
    private const int RingSamples = 8;
    private const float RingSampleHeightMeters = 0.2f;
    /**
     * Dinding lebih jauh dari ini tidak mungkin terkena garis: garis ke kamera (miring ~42°) sudah di atas tinggi dinding
     * setelah ~3 m mendatar dari titik cincin terjauh. Batas ini menjaga biaya tetap kecil di peta besar.
     */
    private const float RelevantDistanceMeters = RevealRadiusMeters + 4f;
    private static readonly float[] BodyHeights = [0.3f, 1.0f, 1.7f];

    /**
     * Mengisi cut[i] = true untuk dinding pieces[i] yang harus dipotong. cut.Length harus >= pieces.Count.
     * focus = posisi kaki pemain, cameraPosition = posisi kamera di dunia. Tanpa alokasi memori (aman dipanggil tiap frame).
     */
    public static void FindCutWalls(IReadOnlyList<ModularCellPiece> pieces, Vector3 focus, Vector3 cameraPosition, Span<bool> cut)
    {
        cut[..pieces.Count].Clear();
        foreach ( var height in BodyHeights )
        {
            MarkHits(pieces, focus + new Vector3(0f, height, 0f), cameraPosition, focus, cut);
        }

        var ringCenter = focus + new Vector3(0f, RingSampleHeightMeters, 0f);
        for ( var ring = 1; ring <= 2; ring++ )
        {
            var radius = RevealRadiusMeters * ring * 0.5f;
            for ( var sampleIndex = 0; sampleIndex < RingSamples; sampleIndex++ )
            {
                var angle = sampleIndex * ( MathF.Tau / RingSamples );
                var sample = ringCenter + new Vector3(MathF.Cos(angle) * radius, 0f, MathF.Sin(angle) * radius);
                if ( !HitsAnyWall(pieces, ringCenter, sample, focus) )
                {
                    MarkHits(pieces, sample, cameraPosition, focus, cut);
                }
            }
        }

        SpreadAlongWallLines(pieces, focus, cut);
    }

    // Ulangi sampai tidak ada tambahan: dinding dekat yang bersebelahan segaris dengan dinding terpotong ikut terpotong.
    private static void SpreadAlongWallLines(IReadOnlyList<ModularCellPiece> pieces, Vector3 focus, Span<bool> cut)
    {
        var changed = true;
        while ( changed )
        {
            changed = false;
            for ( var pieceIndex = 0; pieceIndex < pieces.Count; pieceIndex++ )
            {
                if ( cut[pieceIndex] || !TryGetNearbyBounds(pieces[pieceIndex], focus, out _, out _) )
                {
                    continue;
                }

                for ( var neighbourIndex = 0; neighbourIndex < pieces.Count; neighbourIndex++ )
                {
                    if ( cut[neighbourIndex] && AreNeighboursInLine(pieces[pieceIndex], pieces[neighbourIndex]) )
                    {
                        cut[pieceIndex] = true;
                        changed = true;
                        break;
                    }
                }
            }
        }
    }

    // Satu arah hadap, satu baris (Z sama untuk North/South, X sama untuk East/West), dan selnya bersebelahan.
    private static bool AreNeighboursInLine(in ModularCellPiece first, in ModularCellPiece second)
    {
        if ( first.Facing != second.Facing )
        {
            return false;
        }

        return first.Facing is CardinalDirection.North or CardinalDirection.South
            ? first.GridZ == second.GridZ && Math.Abs(first.GridX - second.GridX) == 1
            : first.GridX == second.GridX && Math.Abs(first.GridZ - second.GridZ) == 1;
    }

    private static void MarkHits(IReadOnlyList<ModularCellPiece> pieces, Vector3 from, Vector3 to, Vector3 focus, Span<bool> cut)
    {
        for ( var pieceIndex = 0; pieceIndex < pieces.Count; pieceIndex++ )
        {
            if ( !cut[pieceIndex] && TryGetNearbyBounds(pieces[pieceIndex], focus, out var min, out var max) && SegmentHitsBox(from, to, min, max) )
            {
                cut[pieceIndex] = true;
            }
        }
    }

    private static bool HitsAnyWall(IReadOnlyList<ModularCellPiece> pieces, Vector3 from, Vector3 to, Vector3 focus)
    {
        for ( var pieceIndex = 0; pieceIndex < pieces.Count; pieceIndex++ )
        {
            if ( TryGetNearbyBounds(pieces[pieceIndex], focus, out var min, out var max) && SegmentHitsBox(from, to, min, max) )
            {
                return true;
            }
        }

        return false;
    }

    // Kotak dinding (sama dengan collider dinding padat di SimulationWorld), false jika terlalu jauh dari pemain.
    private static bool TryGetNearbyBounds(in ModularCellPiece piece, Vector3 focus, out Vector3 min, out Vector3 max)
    {
        const float halfCell = TerrainConstants.ModularGridMeters * 0.5f;
        const float halfThickness = TerrainConstants.WallThicknessMeters * 0.5f;
        var center = CellOrientation.CellPoint(piece.GridX, piece.GridZ, piece.Facing, 0f, halfCell - halfThickness);
        var isAlongX = piece.Facing is CardinalDirection.North or CardinalDirection.South;
        var halfX = isAlongX ? halfCell : halfThickness;
        var halfZ = isAlongX ? halfThickness : halfCell;
        min = new Vector3(center.X - halfX, 0f, center.Y - halfZ);
        max = new Vector3(center.X + halfX, TerrainConstants.WallHeightMeters, center.Y + halfZ);
        return Vector2.DistanceSquared(center, new Vector2(focus.X, focus.Z)) <= RelevantDistanceMeters * RelevantDistanceMeters;
    }

    /**
     * Uji "slab": garis from->to (t = 0..1) dipotong dengan 3 pasang bidang kotak; garis kena kotak jika
     * rentang t di dalam ketiga pasang bidang masih saling tumpang tindih.
     */
    private static bool SegmentHitsBox(Vector3 from, Vector3 to, Vector3 min, Vector3 max)
    {
        var delta = to - from;
        var enter = 0f;
        var exit = 1f;
        return Slab(from.X, delta.X, min.X, max.X, ref enter, ref exit)
            && Slab(from.Y, delta.Y, min.Y, max.Y, ref enter, ref exit)
            && Slab(from.Z, delta.Z, min.Z, max.Z, ref enter, ref exit);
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
