using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

namespace VipSim.Tests
{
    /// <summary>
    /// "Avoiding the pink screen of doom."
    ///
    /// Each effect blits with the shader in its serialized BaseEffect.Shader field and
    /// falls back to Shader.Find(...) when the field is empty. A build keeps only the
    /// shaders a build scene references (that field counts) and those in Always Included
    /// Shaders, so an effect with an empty field and a shader in neither compiles fine in
    /// the editor and then renders magenta in the shipped build. That failure mode is
    /// called out by name in a source comment in myFieldLoss.cs, which means it has bitten
    /// this project before.
    ///
    /// These tests are data-driven: they discover the shaders on disk and the effects in
    /// the build scenes rather than hardcoding a list, so a newly added symptom is covered
    /// automatically.
    /// </summary>
    [TestFixture]
    [Category("Shader Integrity")]
    public class ShaderIntegrityTests
    {
        private static readonly Regex ShaderNameRegex =
            new Regex("^\\s*Shader\\s+\"(?<name>[^\"]+)\"", RegexOptions.Multiline);

        /// <summary>Every shader name declared under Assets/VisualEffects/Shaders.</summary>
        private static IEnumerable<string> DeclaredShaderNames()
        {
            var dir = Path.Combine(Application.dataPath, "VisualEffects", "Shaders");
            if (!Directory.Exists(dir)) yield break;

            foreach (var file in Directory.GetFiles(dir, "*.shader", SearchOption.AllDirectories).OrderBy(f => f))
            {
                var m = ShaderNameRegex.Match(File.ReadAllText(file));
                if (m.Success) yield return m.Groups["name"].Value;
            }
        }

        private static string[] ShaderNameCases => DeclaredShaderNames().ToArray();

        [Test]
        public void ShadersWereDiscovered()
        {
            Assert.That(ShaderNameCases, Is.Not.Empty,
                "No .shader files found under Assets/VisualEffects/Shaders - has the layout changed?");
        }

        [Test]
        public void EveryDeclaredShaderResolves([ValueSource(nameof(ShaderNameCases))] string shaderName)
        {
            var shader = Shader.Find(shaderName);
            Assert.That(shader, Is.Not.Null,
                $"Shader.Find(\"{shaderName}\") returned null. The effect that blits with it " +
                "would fall back to the magenta error shader at runtime.");
        }

        [Test]
        public void EveryDeclaredShaderIsSupportedOnThisMachine(
            [ValueSource(nameof(ShaderNameCases))] string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) Assert.Ignore($"{shaderName} not found; covered by EveryDeclaredShaderResolves");

            Assert.That(shader.isSupported, Is.True,
                $"'{shaderName}' failed to compile for the current graphics API. " +
                "BaseEffect.Start() disables the effect when this happens, so the symptom " +
                "would silently do nothing.");
        }

        private static HashSet<string> AlwaysIncludedShaderNames()
        {
            var graphicsSettings = AssetDatabase
                .LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")
                .FirstOrDefault(a => a != null && a.GetType().Name == "GraphicsSettings");
            Assert.That(graphicsSettings, Is.Not.Null, "could not load GraphicsSettings.asset");

            var so = new SerializedObject(graphicsSettings);
            var arr = so.FindProperty("m_AlwaysIncludedShaders");
            Assert.That(arr, Is.Not.Null.And.Property("isArray").True,
                "m_AlwaysIncludedShaders not found - Unity may have renamed this field");

            var included = new HashSet<string>();
            for (int i = 0; i < arr.arraySize; i++)
            {
                var s = arr.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                if (s != null) included.Add(s.name);
            }
            return included;
        }

        // The name an effect passes to Shader.Find, from an instance on an inactive object so
        // that neither Awake nor OnEnable runs.
        private static string FallbackShaderName(Type type, MethodInfo getShaderName)
        {
            var go = new GameObject("shader-name") { hideFlags = HideFlags.HideAndDontSave };
            go.SetActive(false);
            try
            {
                return (string)getShaderName.Invoke(go.AddComponent(type), null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void EveryEffectInTheBuildHasItsShader()
        {
            var always = AlwaysIncludedShaderNames();
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            Assert.That(scenes, Is.Not.Empty, "no scenes in the build");

            var script = new Regex(@"m_Script: \{fileID: 11500000, guid: (?<g>[0-9a-f]{32})");
            var field = new Regex(@"\n  Shader: \{fileID: (?<id>-?\d+)(, guid: (?<g>[0-9a-f]{32}))?");
            var problems = new List<string>();
            int effects = 0;
            foreach (var scene in scenes)
            {
                // One YAML document per serialized object.
                foreach (var doc in Regex.Split(File.ReadAllText(scene), @"\r?\n--- !u!"))
                {
                    Match m = script.Match(doc), s = field.Match(doc);
                    if (!m.Success || !s.Success) continue;
                    var type = AssetDatabase.LoadAssetAtPath<MonoScript>(
                        AssetDatabase.GUIDToAssetPath(m.Groups["g"].Value))?.GetClass();
                    var getShaderName = type?.GetMethod("GetShaderName",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (getShaderName == null) continue;
                    effects++;

                    if (s.Groups["g"].Success)
                    {
                        // A reference keeps the shader in the build, if the asset exists.
                        if (AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(s.Groups["g"].Value)) == null)
                            problems.Add($"{type.Name} in {scene}: its Shader field points at a missing asset");
                        continue;
                    }

                    // Empty field: the effect calls Shader.Find, which finds only what the build kept.
                    string name = FallbackShaderName(type, getShaderName);
                    if (!always.Contains(name))
                        problems.Add($"{type.Name} in {scene}: empty Shader field, and {name} is not in Always Included Shaders");
                }
            }

            Assert.That(effects, Is.GreaterThan(0), "no effect components found in the build scenes");
            Assert.That(problems, Is.Empty,
                "These effects would render magenta in the build. Assign the shader to the " +
                "component's Shader field or add it to Project Settings > Graphics > Always " +
                "Included Shaders:\n  " + string.Join("\n  ", problems));
        }
    }
}
