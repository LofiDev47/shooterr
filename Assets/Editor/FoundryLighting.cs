using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shooter.EditorTools
{
    internal static class FoundryLighting
    {
        private const string ReflectionPath = "Assets/Textures/FoundryYardReflection.exr";
        private const string ProbeName = "Foundry Yard Reflection";

        internal static void Apply(Transform arena)
        {
            AddBounce(arena, "Furnace Bounce", new Vector3(-2f, 1.9f, 7.15f),
                new Color(1f, 0.40f, 0.15f), 1250f, 12f);
            AddBounce(arena, "Dock Service Light West", new Vector3(-11f, 3.4f, -3.2f),
                new Color(0.27f, 0.65f, 1f), 650f, 11f);
            AddBounce(arena, "Dock Service Light East", new Vector3(11f, 3.4f, 3.2f),
                new Color(0.27f, 0.65f, 1f), 650f, 11f);

            var probe = new GameObject(ProbeName).AddComponent<ReflectionProbe>();
            probe.transform.SetParent(arena, false);
            probe.transform.localPosition = new Vector3(0f, 2.7f, -3f);
            probe.center = new Vector3(0f, 1.3f, 3f);
            probe.size = new Vector3(46f, 11f, 46f);
            probe.boxProjection = true;
            probe.blendDistance = 1f;
            probe.resolution = 256;
            probe.hdr = true;
            probe.mode = ReflectionProbeMode.Custom;
            probe.renderDynamicObjects = true;
            probe.cullingMask = 1 << 0; // Arena geometry is on Default. The viewmodel is on Ignore Raycast.
            probe.farClipPlane = 75f;
            probe.intensity = 1.1f;
            SetReflection(probe, AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionPath));
        }

        [MenuItem("Shooter/Bake Foundry Reflection")]
        internal static void BakeActiveScene()
        {
            var probe = GameObject.Find(ProbeName)?.GetComponent<ReflectionProbe>();
            if (probe == null || probe.gameObject.scene.path != ShooterSceneBuilder.ScenePath)
            {
                Debug.LogError("Open the Foundry Arena scene to bake its reflection.");
                return;
            }

            // Bake against the sky so the previous capture cannot contribute to its replacement.
            var previous = probe.customBakedTexture;
            SetReflection(probe, null);
            try
            {
                if (!Lightmapping.BakeReflectionProbe(probe, ReflectionPath))
                    throw new System.InvalidOperationException("Unable to bake the Foundry reflection cubemap.");

                Cubemap reflection = AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionPath);
                if (reflection == null)
                    throw new System.InvalidOperationException("The Foundry reflection did not import as a cubemap.");

                SetReflection(probe, reflection);
                EditorSceneManager.MarkSceneDirty(probe.gameObject.scene);
            }
            catch
            {
                SetReflection(probe, previous);
                throw;
            }
        }

        private static void SetReflection(ReflectionProbe probe, Texture reflection)
        {
            probe.customBakedTexture = reflection;
            RenderSettings.customReflectionTexture = reflection;
            RenderSettings.defaultReflectionMode = reflection != null ? DefaultReflectionMode.Custom : DefaultReflectionMode.Skybox;
        }

        private static void AddBounce(Transform arena, string name, Vector3 position,
            Color color, float intensity, float range)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(arena, false);
            light.transform.localPosition = position;
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
        }
    }
}
