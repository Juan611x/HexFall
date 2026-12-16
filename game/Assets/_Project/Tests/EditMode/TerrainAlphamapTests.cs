using HexFall.Surfaces;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    public class TerrainAlphamapTests
    {
        [Test]
        public void DominantLayerPicksTheHeaviestWeight()
        {
            Assert.AreEqual(1, TerrainAlphamap.DominantLayer(new[] { 0.2f, 0.7f, 0.1f }));
        }

        [Test]
        public void DominantLayerBreaksTiesWithTheLowestIndex()
        {
            Assert.AreEqual(0, TerrainAlphamap.DominantLayer(new[] { 0.5f, 0.5f }));
        }

        [Test]
        public void DominantLayerIsMinusOneForNullEmptyOrAllZero()
        {
            Assert.AreEqual(-1, TerrainAlphamap.DominantLayer(null));
            Assert.AreEqual(-1, TerrainAlphamap.DominantLayer(new float[0]));
            Assert.AreEqual(-1, TerrainAlphamap.DominantLayer(new[] { 0f, 0f }));
        }

        [Test]
        public void CoordsMapWorldXAndZToAlphamapCells()
        {
            var origin = new Vector3(10f, 0f, 20f);
            var size = new Vector3(100f, 50f, 200f);

            Assert.IsTrue(TerrainAlphamap.TryGetCoords(new Vector3(10f, 5f, 20f), origin, size, 100, out int x, out int y));
            Assert.AreEqual((0, 0), (x, y));

            Assert.IsTrue(TerrainAlphamap.TryGetCoords(new Vector3(60f, 5f, 120f), origin, size, 100, out x, out y));
            Assert.AreEqual((50, 50), (x, y));
        }

        [Test]
        public void CoordsClampThePointOnTheFarEdgeToTheLastCell()
        {
            var size = new Vector3(100f, 50f, 200f);
            Assert.IsTrue(TerrainAlphamap.TryGetCoords(new Vector3(100f, 0f, 200f), Vector3.zero, size, 64, out int x, out int y));
            Assert.AreEqual((63, 63), (x, y));
        }

        [Test]
        public void CoordsRejectPointsOutsideTheFootprint()
        {
            var size = new Vector3(100f, 50f, 200f);
            Assert.IsFalse(TerrainAlphamap.TryGetCoords(new Vector3(-0.1f, 0f, 5f), Vector3.zero, size, 64, out _, out _));
            Assert.IsFalse(TerrainAlphamap.TryGetCoords(new Vector3(5f, 0f, 200.1f), Vector3.zero, size, 64, out _, out _));
        }

        [Test]
        public void CoordsRejectDegenerateTerrain()
        {
            Assert.IsFalse(TerrainAlphamap.TryGetCoords(Vector3.zero, Vector3.zero, Vector3.zero, 64, out _, out _));
            Assert.IsFalse(TerrainAlphamap.TryGetCoords(Vector3.zero, Vector3.zero, new Vector3(10f, 1f, 10f), 0, out _, out _));
        }
    }
}
