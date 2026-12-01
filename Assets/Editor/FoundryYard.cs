using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Shooter.EditorTools
{
    internal static class FoundryYard
    {
        internal static void Dress(Transform arena)
        {
            AlignWallPanels(arena);
            var palette = new Dictionary<string, Material>();
            foreach (MeshRenderer renderer in arena.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled)
                    continue;

                // Imported finish names identify the submesh. Its mounting object
                // distinguishes the same FBX used for freight, walls and docks.
                Transform mount = renderer.transform;
                while (mount.parent != arena)
                    mount = mount.parent;

                Material[] slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    string finish = Finish(slots[i].name, mount.name);
                    if (finish == null)
                        continue;
                    if (!palette.TryGetValue(finish, out Material replacement))
                    {
                        replacement = AssetDatabase.LoadAssetAtPath<Material>($"{FoundryAssets.Materials}/{finish}.mat");
                        if (replacement == null)
                            throw new System.InvalidOperationException($"Missing yard finish {finish}.");
                        palette.Add(finish, replacement);
                    }
                    slots[i] = replacement;
                }
                renderer.sharedMaterials = slots;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }

            Equipment(arena, "AirReceiver", new Vector3(-6.45f, 0, 10.6f), 90,
                new Vector3(2.78f, 1.5f, 1.2f));
            Equipment(arena, "AirReceiver", new Vector3(19.8f, 0, 7.5f), -90,
                new Vector3(2.78f, 1.5f, 1.2f));
            Equipment(arena, "StockRack", new Vector3(-8.1f, 0, -11.1f), 0,
                new Vector3(3.12f, 1.07f, 1.62f));
            Equipment(arena, "StockRack", new Vector3(10.65f, 0, -15.0f), 90,
                new Vector3(3.12f, 1.07f, 1.62f));
            Equipment(arena, "Switchgear", new Vector3(-6f, 0, 20.35f), 180,
                new Vector3(2.42f, 2.02f, .99f));
            Equipment(arena, "Switchgear", new Vector3(11.5f, 0, -20.35f), 0,
                new Vector3(2.42f, 2.02f, .99f));
            PlacePressureVessels(arena);
        }

        internal static void AlignWallPanels(Transform arena)
        {
            foreach (string side in new[] { "North", "South", "East", "West" })
            {
                Transform visual = arena.Find($"Wall {side}/Foundry Visual");
                // Face the cladding across the thickness of each wall before the
                // parent stretches the unit mesh to the arena dimensions.
                if (side == "East" || side == "West")
                    visual.localRotation = Quaternion.Euler(0, 90, 0) * visual.localRotation;

                foreach (MeshRenderer part in visual.GetComponentsInChildren<MeshRenderer>())
                {
                    // The perimeter has dedicated light rails. Scaling the small
                    // kit markers across a 44 m wall stretches them into wedges.
                    if (part.name.StartsWith("Signal"))
                    {
                        part.enabled = false;
                        continue;
                    }
                    if (!part.name.StartsWith("Armor"))
                        continue;

                    // The imported front sheets were almost coplanar with the backing.
                    // Their local Y axis is the depth axis of the Blender model.
                    Transform sheet = part.transform;
                    Vector3 position = sheet.localPosition;
                    position.y += Mathf.Sign(position.y) * 0.035f;
                    sheet.localPosition = position;
                }
            }
        }

        internal static void PlacePressureVessels(Transform arena)
        {
            Vector3 vesselSize = new Vector3(0.794f, 1.274f, 0.794f);
            Equipment(arena, "K07_PressureVessel", new Vector3(-5.65f, 0, -9.7f), -15, vesselSize);
            Equipment(arena, "K07_PressureVessel", new Vector3(6.6f, 0, 10.2f), 38, vesselSize);
            Equipment(arena, "K07_PressureVessel", new Vector3(6.4f, 0, 11.2f), 12, vesselSize);
        }

        private static string Finish(string source, string mount) => source switch
        {
            "FoundryFloor" => mount == "Ground" ? "Yard Slab" : "Tread Plate",
            "FoundryFloorAlt" => mount == "Ground" ? "Replacement Slab" : "Tread Plate",
            "FoundryFrame" or "Wall" => "Blackened Iron",
            "FoundryCeramic" when mount.StartsWith("Platform") || mount == "Transfer Bridge" => "Tread Plate",
            "FoundryCeramic" when mount == "Container" || mount.StartsWith("L Wall") => "Mill Enamel",
            "FoundryCeramic" => "Kiln Ivory",
            "Stone" when mount == "Wall Plate" => "Wall Cladding",
            "Stone" => "Fireclay",
            "DarkMetal" when mount == "Furnace Shell" => "Blackened Iron",
            "DarkMetal" => "Rolled Steel",
            "Cover" or "CoverAlt" => "Mill Enamel",
            "CatwalkSafetyPaint" or "FoundryWarning" => "Safety Ochre",
            "Hazard" when mount.Contains("Chevron") => "Safety Ochre",
            "Hazard" => "Furnace Glass",
            "Accent" when mount == "Barrel Ring" || mount == "Floor Guide" => "Safety Ochre",
            "Accent" or "FoundrySignal" or "CatwalkMarkerGlow" => "Pilot Glass",
            _ => null
        };

        private static void Equipment(Transform parent, string model, Vector3 position, float yaw, Vector3 bounds)
        {
            var mount = new GameObject(model);
            mount.transform.SetParent(parent, false);
            mount.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(FoundryAssets.LoadProp(model), mount.transform);
            FoundryAssets.Skin(visual);
            foreach (MeshRenderer renderer in visual.GetComponentsInChildren<MeshRenderer>())
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            BoxCollider cover = mount.AddComponent<BoxCollider>();
            cover.center = Vector3.up * (bounds.y / 2f);
            cover.size = bounds;
        }
    }
}
