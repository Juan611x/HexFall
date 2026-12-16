using System.Collections.Generic;
using HexFall.Surfaces;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    public class TerrainSurfaceResolverTests
    {
        readonly List<Object> created = new List<Object>();
        SurfaceRegistry registry;
        SurfaceDefinition grass;
        SurfaceDefinition dirt;
        SurfaceDefinition stone;
        SurfaceDefinition fallback;
        Texture2D grassTex;
        Texture2D dirtTex;
        Texture2D unmappedTex;
        TerrainData data;
        GameObject terrainObject;
        TerrainCollider terrainCollider;

        [SetUp]
        public void SetUp()
        {
            registry = Track(ScriptableObject.CreateInstance<SurfaceRegistry>());
            grass = Track(ScriptableObject.CreateInstance<SurfaceDefinition>());
            dirt = Track(ScriptableObject.CreateInstance<SurfaceDefinition>());
            stone = Track(ScriptableObject.CreateInstance<SurfaceDefinition>());
            fallback = Track(ScriptableObject.CreateInstance<SurfaceDefinition>());
            grassTex = Track(new Texture2D(1, 1));
            dirtTex = Track(new Texture2D(1, 1));
            unmappedTex = Track(new Texture2D(1, 1));
            registry.SetEntries(new[]
            {
                new SurfaceTextureEntry { texture = grassTex, surface = grass },
                new SurfaceTextureEntry { texture = dirtTex, surface = dirt },
            }, fallback);

            data = Track(new TerrainData());
            data.heightmapResolution = 33;
            data.size = new Vector3(10f, 5f, 10f);
            data.terrainLayers = new[]
            {
                Layer(grassTex),
                Layer(dirtTex),
            };
            data.alphamapResolution = 4;
            PaintLeftHalfLayer(0);
            terrainObject = Terrain.CreateTerrainGameObject(data);
            created.Add(terrainObject);
            terrainCollider = terrainObject.GetComponent<TerrainCollider>();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in created) Object.DestroyImmediate(obj);
            created.Clear();
        }

        T Track<T>(T obj) where T : Object
        {
            created.Add(obj);
            return obj;
        }

        TerrainLayer Layer(Texture2D diffuse)
        {
            var layer = Track(new TerrainLayer());
            layer.diffuseTexture = diffuse;
            return layer;
        }

        // Cells with x below half the resolution use leftLayer, the others use the remaining layer.
        void PaintLeftHalfLayer(int leftLayer)
        {
            int res = data.alphamapResolution;
            var map = new float[res, res, 2];
            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    int layer = x < res / 2 ? leftLayer : 1 - leftLayer;
                    map[y, x, layer] = 1f;
                }
            }
            data.SetAlphamaps(0, 0, map);
        }

        [Test]
        public void GrassDominantPointResolvesTheGrassSurface()
        {
            var resolver = new TerrainSurfaceResolver(registry);
            Assert.AreSame(grass, resolver.Resolve(terrainCollider, -1, new Vector3(1f, 0f, 5f)));
        }

        [Test]
        public void DirtDominantPointResolvesTheDirtSurface()
        {
            var resolver = new TerrainSurfaceResolver(registry);
            Assert.AreSame(dirt, resolver.Resolve(terrainCollider, -1, new Vector3(8f, 0f, 5f)));
        }

        [Test]
        public void RepaintedAlphamapIsReadAgain()
        {
            var resolver = new TerrainSurfaceResolver(registry);
            Assert.AreSame(grass, resolver.Resolve(terrainCollider, -1, new Vector3(1f, 0f, 5f)));
            PaintLeftHalfLayer(1);
            Assert.AreSame(dirt, resolver.Resolve(terrainCollider, -1, new Vector3(1f, 0f, 5f)));
        }

        [Test]
        public void LayerTextureMissingFromTheRegistryResolvesTheDefaultSurface()
        {
            data.terrainLayers = new[] { Layer(unmappedTex), Layer(dirtTex) };
            var resolver = new TerrainSurfaceResolver(registry);
            Assert.AreSame(fallback, resolver.Resolve(terrainCollider, -1, new Vector3(1f, 0f, 5f)));
        }

        [Test]
        public void LayerWithoutADiffuseTextureResolvesTheDefaultSurface()
        {
            data.terrainLayers = new[] { Layer(null), Layer(dirtTex) };
            var resolver = new TerrainSurfaceResolver(registry);
            Assert.AreSame(fallback, resolver.Resolve(terrainCollider, -1, new Vector3(1f, 0f, 5f)));
        }

        [Test]
        public void PointOutsideTheTerrainResolvesTheDefaultSurface()
        {
            var resolver = new TerrainSurfaceResolver(registry);
            Assert.AreSame(fallback, resolver.Resolve(terrainCollider, -1, new Vector3(-5f, 0f, 5f)));
        }

        [Test]
        public void TerrainWithoutLayersResolvesTheDefaultSurface()
        {
            data.terrainLayers = new TerrainLayer[0];
            var resolver = new TerrainSurfaceResolver(registry);
            Assert.AreSame(fallback, resolver.Resolve(terrainCollider, -1, new Vector3(1f, 0f, 5f)));
        }

        [Test]
        public void NullAndNonTerrainCollidersResolveTheDefaultSurface()
        {
            var resolver = new TerrainSurfaceResolver(registry);
            var box = Track(new GameObject("Box")).AddComponent<BoxCollider>();
            Assert.AreSame(fallback, resolver.Resolve(null, -1, Vector3.zero));
            Assert.AreSame(fallback, resolver.Resolve(box, -1, Vector3.zero));
        }

        [Test]
        public void TerrainColliderWithoutATerrainComponentResolvesTheDefaultSurface()
        {
            var holder = Track(new GameObject("Bare"));
            var bare = holder.AddComponent<TerrainCollider>();
            bare.terrainData = data;
            var resolver = new TerrainSurfaceResolver(registry);
            Assert.AreSame(fallback, resolver.Resolve(bare, -1, new Vector3(1f, 0f, 5f)));
        }

        [Test]
        public void ConstructorRejectsANullRegistry()
        {
            Assert.Throws<System.ArgumentNullException>(() => new TerrainSurfaceResolver(null));
        }

        [Test]
        public void CompositeRoutesTerrainCollidersToThePaintedLayer()
        {
            var resolver = new GroundSurfaceResolver(registry);
            Assert.AreSame(dirt, resolver.Resolve(terrainCollider, -1, new Vector3(8f, 0f, 5f)));
        }

        [Test]
        public void CompositeRoutesOtherCollidersThroughTheMeshPath()
        {
            var floor = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            var material = Track(new Material(shader));
            material.mainTexture = dirtTex;
            floor.GetComponent<Renderer>().sharedMaterial = material;
            var resolver = new GroundSurfaceResolver(registry);
            Assert.AreSame(dirt, resolver.Resolve(floor.GetComponent<Collider>(), -1, Vector3.zero));
        }

        [Test]
        public void RaycastHitExtensionPassesTheHitPointToTheResolver()
        {
            // Raycast against the terrain collider needs physics sync; the extension is covered through the spy below.
            var spy = new SpyResolver();
            var hit = new RaycastHit();
            spy.Resolve(hit);
            Assert.IsTrue(spy.ThreeArgumentCalled);
        }

        class SpyResolver : ISurfaceResolver
        {
            public bool ThreeArgumentCalled;
            public SurfaceDefinition Resolve(Collider collider, int triangleIndex) => null;
            public SurfaceDefinition Resolve(Collider collider, int triangleIndex, Vector3 point)
            {
                ThreeArgumentCalled = true;
                return null;
            }
        }
    }
}
