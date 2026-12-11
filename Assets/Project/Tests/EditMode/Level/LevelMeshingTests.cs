using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CGD.Level;

namespace CGD.Tests
{
    // The level's box meshes: floor tiles merged into as few boxes as fit (TileSlabs), the faces
    // pressed between two solids hidden (HiddenFaceCuller), and pieces split into chunks (and,
    // on a grid built by room, apart per room: ChunkGrid).
    public class LevelMeshingTests
    {
        private const float Tile = 3f;

        [Test]
        public void TwoBoxesSideBySideLoseTheFacesBetweenThem()
        {
            var builder = new BoxMeshBuilder();
            builder.AddBox(new Vector3(0f, 0f, 0f), Vector3.one);
            builder.AddBox(new Vector3(1f, 0f, 0f), Vector3.one);

            Assert.AreEqual(2, HiddenFaceCuller.Cull(new[] { builder }), "the touching faces, one of each box");
        }

        [Test]
        public void FacesAreHiddenAcrossBuilders()
        {
            var room = new BoxMeshBuilder();
            var corridor = new BoxMeshBuilder();
            room.AddBox(new Vector3(0f, 0f, 0f), Vector3.one);
            corridor.AddBox(new Vector3(0f, 0f, 1f), Vector3.one);

            Assert.AreEqual(2, HiddenFaceCuller.Cull(new[] { room, corridor }), "a room floor and the corridor floor beside it");
        }

        [Test]
        public void FacesAreHiddenAcrossChunkEdges()
        {
            var builder = new BoxMeshBuilder(chunkSize: 1f);
            builder.AddBox(new Vector3(0.5f, 0f, 0.5f), Vector3.one);
            builder.AddBox(new Vector3(1.5f, 0f, 0.5f), Vector3.one);

            Assert.AreEqual(2, HiddenFaceCuller.Cull(new[] { builder }));
        }

        [Test]
        public void PartlyCoveredFacesStay()
        {
            var builder = new BoxMeshBuilder();
            builder.AddBox(Vector3.zero, Vector3.one);
            // Touching, but taller: their faces don't cover the same patch.
            builder.AddBox(new Vector3(1f, 0.5f, 0f), new Vector3(1f, 2f, 1f));
            // Apart by a gap.
            builder.AddBox(new Vector3(3.1f, 0f, 0f), Vector3.one);

            Assert.AreEqual(0, HiddenFaceCuller.Cull(new[] { builder }));
        }

        [Test]
        public void ARectangleOfTilesIsOneBox()
        {
            var floors = new BoxMeshBuilder();
            var slabs = new TileSlabs(new LevelLayout(Tile));
            foreach (Vector2Int tile in new RectInt(0, 0, 4, 3).allPositionsWithin) slabs.Add(floors, tile, -0.2f, 0f);
            slabs.Build();

            Assert.AreEqual(6, floors.Faces.Count, "one box");
            BoxFace top = TopFace(floors);
            Assert.AreEqual(new Vector3(0f, 0f, 0f), Min(top), "from the first tile's corner");
            Assert.AreEqual(new Vector3(4f * Tile, 0f, 3f * Tile), Max(top), "to the last tile's");
        }

        [Test]
        public void TilesOfDifferentHeightsOrBuildersStayApart()
        {
            var floors = new BoxMeshBuilder();
            var corridors = new BoxMeshBuilder();
            var slabs = new TileSlabs(new LevelLayout(Tile));
            slabs.Add(floors, new Vector2Int(0, 0), -0.2f, 0f);
            slabs.Add(floors, new Vector2Int(1, 0), -0.2f, 0.5f);
            slabs.Add(corridors, new Vector2Int(2, 0), -0.2f, 0f);
            slabs.Build();

            Assert.AreEqual(12, floors.Faces.Count, "two boxes: a raised tile isn't merged with a level one");
            Assert.AreEqual(6, corridors.Faces.Count);
        }

        [Test]
        public void AnLShapeIsCoveredWithoutOverlap()
        {
            var floors = new BoxMeshBuilder();
            var slabs = new TileSlabs(new LevelLayout(Tile));
            var tiles = new List<Vector2Int>();
            foreach (Vector2Int tile in new RectInt(0, 0, 4, 1).allPositionsWithin) tiles.Add(tile);
            foreach (Vector2Int tile in new RectInt(0, 1, 1, 3).allPositionsWithin) tiles.Add(tile);
            foreach (Vector2Int tile in tiles) slabs.Add(floors, tile, -0.2f, 0f);
            slabs.Build();

            float area = 0f;
            foreach (BoxFace face in floors.Faces)
                if (face.Normal == Vector3.up)
                {
                    Vector3 size = Max(face) - Min(face);
                    area += size.x * size.z;
                }
            Assert.AreEqual(tiles.Count * Tile * Tile, area, 1e-3f, "the tops cover each tile once");
            Assert.AreEqual(12, floors.Faces.Count, "two boxes: the row and the arm");
        }

        [Test]
        public void SlabsNeverCrossAChunkEdge()
        {
            var floors = new BoxMeshBuilder(chunkSize: 4f * Tile);
            var slabs = new TileSlabs(new LevelLayout(Tile));
            foreach (Vector2Int tile in new RectInt(0, 0, 8, 1).allPositionsWithin) slabs.Add(floors, tile, -0.2f, 0f);
            slabs.Build();

            Assert.AreEqual(12, floors.Faces.Count, "a box on each side of the chunk edge");
        }

        [Test]
        public void PiecesOfTwoRoomsNeverShareAMesh()
        {
            var builder = new BoxMeshBuilder(new ChunkGrid(chunkSize: 0f, byRoom: true));
            using (builder.OwnedBy(1)) builder.AddBox(Vector3.zero, Vector3.one);
            using (builder.OwnedBy(2)) builder.AddBox(new Vector3(3f, 0f, 0f), Vector3.one);
            builder.AddBox(new Vector3(6f, 0f, 0f), Vector3.one);

            List<ChunkMesh> meshes = builder.ToMeshes("Part");
            try
            {
                Assert.That(meshes.ConvertAll(m => m.Room), Is.EqualTo(new[] { 1, 2, ChunkKey.NoRoom }), "one mesh per room, and a shared one, though one chunk");
            }
            finally
            {
                foreach (ChunkMesh mesh in meshes) Object.DestroyImmediate(mesh.Mesh);
            }
        }

        [Test]
        public void AGridNotBuiltByRoomKeepsEveryPieceShared()
        {
            var grid = new ChunkGrid(chunkSize: 0f);
            using (grid.OwnedBy(1))
                Assert.AreEqual(ChunkKey.NoRoom, grid.KeyOf(Vector3.zero).Room);
        }

        [Test]
        public void OwnersNestAndPutTheOuterOneBack()
        {
            var grid = new ChunkGrid(chunkSize: 0f, byRoom: true);
            using (grid.OwnedBy(1))
            {
                using (grid.OwnedBy(2)) Assert.AreEqual(2, grid.Room);
                Assert.AreEqual(1, grid.Room);
            }
            Assert.AreEqual(ChunkKey.NoRoom, grid.Room);
        }

        [Test]
        public void SlabsNeverJoinTwoRooms()
        {
            var floors = new BoxMeshBuilder(new ChunkGrid(chunkSize: 0f, byRoom: true));
            var slabs = new TileSlabs(new LevelLayout(Tile));
            foreach (Vector2Int tile in new RectInt(0, 0, 8, 1).allPositionsWithin)
                using (floors.OwnedBy(tile.x < 4 ? 1 : 2))
                    slabs.Add(floors, tile, -0.2f, 0f);
            slabs.Build();

            Assert.AreEqual(12, floors.Faces.Count, "a box for each room's half of the row");
            Assert.AreEqual(2, HiddenFaceCuller.Cull(new[] { floors }), "the faces between the rooms are still hidden");
            List<ChunkMesh> meshes = floors.ToMeshes("Floors");
            try
            {
                Assert.That(meshes.ConvertAll(m => m.Room), Is.EqualTo(new[] { 1, 2 }), "each box laid in its own room's mesh");
            }
            finally
            {
                foreach (ChunkMesh mesh in meshes) Object.DestroyImmediate(mesh.Mesh);
            }
        }

        private static BoxFace TopFace(BoxMeshBuilder builder)
        {
            foreach (BoxFace face in builder.Faces)
                if (face.Normal == Vector3.up) return face;
            Assert.Fail("no top face");
            return default;
        }

        private static Vector3 Min(BoxFace face)
        {
            Vector3 min = face.A;
            for (int i = 1; i < face.CornerCount; i++) min = Vector3.Min(min, face.Corner(i));
            return min;
        }

        private static Vector3 Max(BoxFace face)
        {
            Vector3 max = face.A;
            for (int i = 1; i < face.CornerCount; i++) max = Vector3.Max(max, face.Corner(i));
            return max;
        }
    }
}
