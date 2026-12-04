using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace VipSim.Tests
{
    /// <summary>
    /// Timing and geometry of the effects that must not depend on the display: the
    /// scintillation rate, the floater overlay's aspect ratio, and the nystagmus waveform's
    /// default timing. The effects live in Assembly-CSharp, which a test assembly cannot
    /// reference, so they are reached by reflection.
    /// </summary>
    public class EffectFidelityTests
    {
        private static Type Effect(string name)
        {
            var t = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("VisSim." + name)).FirstOrDefault(x => x != null);
            Assert.IsNotNull(t, "VisSim." + name + " is not loaded");
            return t;
        }

        private static float Seed(float t, float hz) =>
            (float)Effect("BaseEffect").GetMethod("SteppedSeed", BindingFlags.Public | BindingFlags.Static)
                .Invoke(null, new object[] { t, hz });

        private static float AuraHz() =>
            (float)Effect("BaseEffect").GetField("AuraScintillationHz", BindingFlags.Public | BindingFlags.Static)
                .GetRawConstantValue();

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        [TestCase(240)]
        public void ScintillationRateIsIndependentOfTheFrameRate(int fps)
        {
            // Seeds drawn over the same 10 s at every frame of a given rate.
            float hz = AuraHz();
            int distinct = Enumerable.Range(0, 10 * fps).Select(i => Seed(i / (float)fps, hz)).Distinct().Count();
            Assert.That(distinct, Is.EqualTo(Mathf.CeilToInt(10 * hz)).Within(1),
                $"at {fps} fps the noise changed {distinct} times in 10 s, not {10 * hz}");
        }

        [Test]
        public void ConsecutiveSeedsDecorrelateTheNoise()
        {
            // The shader hashes sin(dot(uv + seed, (12.99, 78.23))). A seed step under ~0.1
            // would leave neighbouring fields correlated.
            for (int k = 0; k < 2000; k++)
            {
                float a = Seed((k + 0.5f) / 10f, 10f), b = Seed((k + 1.5f) / 10f, 10f);
                Assert.That(Mathf.Abs(b - a), Is.GreaterThan(0.5f), $"step {k}");
                Assert.That(a, Is.InRange(0f, 97f));
            }
        }

        [TestCase(1920, 1080, 1820)]
        [TestCase(1080, 1080, 1024)]
        [TestCase(1080, 1920, 576)]
        [TestCase(0, 0, 1024)]
        public void FloaterOverlayHasTheFramesAspectRatio(int w, int h, int expected)
        {
            var m = Effect("myFloaters").GetMethod("OverlayWidthFor", BindingFlags.Public | BindingFlags.Static);
            Assert.AreEqual(expected, (int)m.Invoke(null, new object[] { w, h }));
        }

        // Cyclic nystagmus waveform of C & B: 0.12 s foveation, 0.13 s rise, exponent 1.75. The
        // fields hold slider positions that run as 1 - x, 1 - x and 4 - x.
        private static void AssertRunsAtCitedValues(float foveat, float rise, float exp, string where)
        {
            Assert.AreEqual(0.12f, 1f - foveat, 1e-4f, where + ": foveation period");
            Assert.AreEqual(0.13f, 1f - rise, 1e-4f, where + ": rise period");
            Assert.AreEqual(1.75f, 4f - exp, 1e-4f, where + ": rise exponent");
        }

        [Test]
        public void NystagmusDefaultsRunAtTheCitedTiming()
        {
            // Inactive, so neither Awake nor OnEnable runs; only the field initialisers.
            var go = new GameObject("nystagmus-defaults") { hideFlags = HideFlags.HideAndDontSave };
            go.SetActive(false);
            try
            {
                var c = go.AddComponent(Effect("myNystagmus"));
                float F(string f) => (float)c.GetType().GetField(f).GetValue(c);
                AssertRunsAtCitedValues(F("foveat_d"), F("rise_d"), F("rise_exp"), "script defaults");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SceneNystagmusRunsAtTheCitedTiming()
        {
            string guid = AssetDatabase.FindAssets("myNystagmus t:MonoScript")
                .FirstOrDefault(g => Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g)) == "myNystagmus");
            Assert.IsNotNull(guid, "myNystagmus.cs not found");

            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            Assert.That(scenes, Is.Not.Empty, "no scenes in the build");
            var block = new Regex("guid: " + guid + @"[\s\S]*?foveat_d: ([-0-9.e]+)\s+rise_d: ([-0-9.e]+)\s+rise_exp: ([-0-9.e]+)");
            int found = 0;
            foreach (var scene in scenes)
            {
                foreach (Match m in block.Matches(File.ReadAllText(scene)))
                {
                    float P(int i) => float.Parse(m.Groups[i].Value, System.Globalization.CultureInfo.InvariantCulture);
                    AssertRunsAtCitedValues(P(1), P(2), P(3), scene);
                    found++;
                }
            }
            Assert.That(found, Is.GreaterThan(0), "no myNystagmus component in the build scenes");
        }
    }
}
