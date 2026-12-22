using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace VipSim.Tests
{
    /// <summary>
    /// A saved profile has to bring back every parameter the settings panel offers. The two kept
    /// separate lists of parameters, and eleven were lost on every save without a word.
    ///
    /// Reflection throughout: these classes are in Assembly-CSharp, which an assembly definition
    /// cannot reference.
    /// </summary>
    public class ProfileRoundTripTests
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic |
                                         BindingFlags.Static | BindingFlags.Instance;

        private static Type Game(string name) => Type.GetType(name + ", Assembly-CSharp", true);

        private readonly List<GameObject> _made = new List<GameObject>();

        [TearDown]
        public void Clean()
        {
            foreach (var go in _made) Object.DestroyImmediate(go);
            _made.Clear();
        }

        /// <summary>A manager with one of each effect, as the scene wires it.</summary>
        private Component Manager(out List<Behaviour> effects)
        {
            var go = new GameObject("rig", typeof(Camera));
            go.SetActive(false);
            _made.Add(go);
            var manager = go.AddComponent(Game("SettingsManager"));
            effects = new List<Behaviour>();
            foreach (var f in manager.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!typeof(MonoBehaviour).IsAssignableFrom(f.FieldType) ||
                    typeof(UnityEngine.EventSystems.UIBehaviour).IsAssignableFrom(f.FieldType)) continue;
                var effect = (Behaviour)(go.GetComponent(f.FieldType) ?? go.AddComponent(f.FieldType));
                f.SetValue(manager, effect);
                effects.Add(effect);
            }
            return manager;
        }

        private static IEnumerable<FieldInfo> Saved(Behaviour effect) =>
            ((IEnumerable)Game("EffectParameters").GetMethod("Saved").Invoke(null, new object[] { effect.GetType() }))
            .Cast<FieldInfo>();

        private static object Other(object value)
        {
            if (value is bool b) return !b;
            if (value is float f) return f + 0.125f;
            var all = Enum.GetValues(value.GetType());
            return all.GetValue((Array.IndexOf(all, value) + 1) % all.Length);
        }

        [Test]
        public void EveryAdjustableParameterHasALabel()
        {
            Manager(out var effects);
            var missing = effects.SelectMany(e => Saved(e).Select(f => e.GetType().Name + "." + f.Name))
                .Where(n => !VipSim.Review.ReviewCatalog.HasParameterLabel(n.Substring(n.IndexOf('.') + 1)));
            CollectionAssert.IsEmpty(missing, "add these to ReviewCatalog.Parameters");
        }

        [Test]
        public void EveryAdjustableParameterSurvivesSaveAndLoad()
        {
            var saver = Manager(out var saved);
            var loader = Manager(out var loaded);
            Assert.AreEqual(18, saved.Count, "effects wired to the settings manager");
            foreach (var e in saved)
            {
                e.enabled = true;
                foreach (var f in Saved(e)) f.SetValue(e, Other(f.GetValue(e)));
            }

            var json = (JObject)Game("ProfileBinder").GetMethod("Capture").Invoke(null, new object[] { saver, "t", "" });
            Assert.AreEqual(18, ((JArray)json["filters"]).Count);
            var args = new object[] { JObject.Parse(json.ToString()), null };
            var profile = Game("ConditionProfile").GetMethod("Parse").Invoke(null, args);
            Assert.IsNull(args[1]);
            Game("ProfileBinder").GetMethod("Apply").Invoke(null, new[] { loader, profile });

            var lost = new List<string>();
            for (int i = 0; i < saved.Count; i++)
            {
                if (!loaded[i].enabled) lost.Add(saved[i].GetType().Name + " is off");
                foreach (var f in Saved(saved[i]))
                {
                    object a = f.GetValue(saved[i]), b = f.GetValue(loaded[i]);
                    bool same = a is float x ? Mathf.Abs(x - (float)b) <= 1e-4f * Mathf.Max(1f, Mathf.Abs(x)) : a.Equals(b);
                    if (!same) lost.Add($"{saved[i].GetType().Name}.{f.Name}: saved {a}, loaded {b}");
                }
            }
            Assert.IsEmpty(lost, string.Join("\n", lost));
        }

        [Test]
        public void AProfileWithoutEffectsSwitchesEverythingOff()
        {
            var manager = Manager(out var effects);
            foreach (var e in effects) e.enabled = true;
            var args = new object[] { JObject.Parse(@"{""id"":""none"",""filters"":[]}"), null };
            var profile = Game("ConditionProfile").GetMethod("Parse").Invoke(null, args);
            Assert.IsNotNull(profile, (string)args[1]);
            Game("ProfileBinder").GetMethod("Apply").Invoke(null, new[] { manager, profile });
            Assert.IsEmpty(effects.Where(e => e.enabled).Select(e => e.GetType().Name));
        }

        [Test]
        public void SeverityMovesEachEffectFromMildToSevere()
        {
            // Two ranges ended at 1 where the parameter is a percentage or a count of one.
            foreach (var (filter, component, field, severe) in new[]
                     {
                         ("bcg", "myBrightnessContrastGamma", "Contrast", -100f),
                         ("teichopsia", "myTeichopsia", "Strength", 1f),
                         ("floaters", "myFloaters", "intensity", 1f),
                     })
            {
                var manager = Manager(out _);
                var args = new object[] { JObject.Parse($@"{{""filters"":[{{""filter"":""{filter}"",""severity"":1}}]}}"), null };
                var profile = Game("ConditionProfile").GetMethod("Parse").Invoke(null, args);
                Game("ProfileBinder").GetMethod("Apply").Invoke(null, new[] { manager, profile });
                var effect = manager.GetType().GetField(component).GetValue(manager);
                Assert.AreEqual(severe, (float)effect.GetType().GetField(field, Any).GetValue(effect), 1e-4f, filter);
            }
        }

        [TestCase(1u, false)]
        [TestCase(2u, true)]
        [TestCase(3u, false)]
        [TestCase(4u, true)]
        public void PortraitMonitorsAreRecognised(uint rotation, bool sideways)
        {
            Assert.AreEqual(sideways, Game("VisSim.ViewingGeometry").GetMethod("IsSideways").Invoke(null, new object[] { rotation }));
        }
    }
}
