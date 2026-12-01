using System.IO;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Shooter.EditorTools
{
    public static class FoundryLightingPreviewOnce
    {
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(ShooterSceneBuilder.ScenePath);
            var arena = GameObject.Find("Arena");
            var probe = arena.GetComponentInChildren<ReflectionProbe>();
            Debug.Log($"[Foundry reflection] {probe.customBakedTexture.name} {probe.customBakedTexture.width}px");
            var camera = Camera.main;
            var target = new RenderTexture(1100, 660, 24) { antiAliasing = 4 };
            camera.targetTexture = target;
            Debug.Log($"[Foundry graphics] {SystemInfo.graphicsDeviceType} {GraphicsSettings.currentRenderPipeline.name}, HDR {camera.allowHDR}");
            camera.fieldOfView = 74f;
            foreach (Canvas canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include))
                canvas.enabled = false;

            Capture(camera, new Vector3(0, 1.72f, -17), new Vector3(-2, 2, 4), "spawn");
            Capture(camera, new Vector3(-3.8f, 1.65f, -12.8f), new Vector3(-6.4f, 1, -9.7f), "steel");
            Capture(camera, new Vector3(-0.2f, 1.72f, 4.5f), new Vector3(-2, 2.8f, 9.5f), "furnace");
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            probe.enabled = false;
            Capture(camera, new Vector3(-3.8f, 1.65f, -12.8f), new Vector3(-6.4f, 1, -9.7f), "steel-probe-off");
            probe.enabled = true;
            foreach (Light light in arena.GetComponentsInChildren<Light>())
                if (light.name == "Furnace Bounce")
                    light.intensity *= 10;
            Capture(camera, new Vector3(-0.2f, 1.72f, 4.5f), new Vector3(-2, 2.8f, 9.5f), "furnace-light-test");

            RenderTexture.active = null;
            camera.targetTexture = null;
            Object.DestroyImmediate(target);
        }

        private static void Capture(Camera camera, Vector3 position, Vector3 look, string name)
        {
            camera.transform.position = position;
            camera.transform.LookAt(look);
            camera.Render();
            camera.Render();
            var image = new Texture2D(1100, 660, TextureFormat.RGB24, false);
            RenderTexture.active = camera.targetTexture;
            image.ReadPixels(new Rect(0, 0, 1100, 660), 0, 0);
            image.Apply();
            File.WriteAllBytes($"/tmp/shooterr-vk-{name}.png", image.EncodeToPNG());
            Object.DestroyImmediate(image);
        }
    }
}
