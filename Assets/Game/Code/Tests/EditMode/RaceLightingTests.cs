using F1Game.Rendering;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace F1Game.Tests
{
    public class RaceLightingTests
    {
        [TestCase(0f)]
        [TestCase(.18f)]
        [TestCase(-.14f)]
        public void RoadMirrorFixesSurfaceAndReversesHeight(float slope)
        {
            var origin = new Vector3(52, 13, -73);
            var n = new Vector3(0, 1, slope).normalized;
            var m = RaceOptics.Reflection(n, origin);
            var p = origin + 3 * Vector3.right;
            Assert.That(Vector3.Distance(p, m.MultiplyPoint3x4(p)), Is.LessThan(.0001f));
            var eye = p + 2 * n;
            var image = m.MultiplyPoint3x4(eye);
            Assert.That(Vector3.Distance(p - 2 * n, image), Is.LessThan(.0001f));
            Assert.That(Vector3.Distance(eye, m.MultiplyPoint3x4(image)), Is.LessThan(.0001f));
        }

        [Test]
        public void RendererContainsOneWorkingLightingFeature()
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(
                "Assets/Game/Settings/Rendering/URP-Renderer.asset");
            Assert.That(renderer, Is.Not.Null);
            var features = renderer.rendererFeatures.FindAll(f => f is RaceLightingFeature);
            Assert.That(features.Count, Is.EqualTo(1));
            var effect = (RaceLightingFeature)features[0];
            Assert.That(effect.isActive, Is.True);
            Assert.That(effect.lightingShader, Is.Not.Null);
            Assert.That(ShaderUtil.ShaderHasError(effect.lightingShader), Is.False);
            Assert.That(effect.lightingShader.passCount, Is.EqualTo(3));
        }

        [Test]
        public void RailIsAnInstancableSixMetreModule()
        {
            var prefab = Resources.Load<GameObject>("RaceRail");
            Assert.That(prefab, Is.Not.Null);
            var mesh = prefab.GetComponentInChildren<MeshFilter>(true).sharedMesh;
            Assert.That(mesh.subMeshCount, Is.EqualTo(1));
            Assert.That(mesh.bounds.size.x, Is.InRange(5.9f, 6.2f));
            Assert.That(mesh.bounds.size.y, Is.InRange(.85f, 1f));
            Assert.That(prefab.GetComponentInChildren<Collider>(true), Is.Null);
        }
    }
}
