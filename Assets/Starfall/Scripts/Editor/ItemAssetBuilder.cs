using Starfall.Items;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Starfall.EditorTools.SceneBuildUtils;

namespace Starfall.EditorTools
{
    public enum ItemKind
    {
        Hammer,
        Wrench,
        FuelCell
    }

    /// <summary>
    /// Creates the Level 2 item assets (Data/Items) and builds world pickups for them. The pickup visuals
    /// are simple primitive models for now; swap CreateVisual for real models when they exist.
    /// </summary>
    public static class ItemAssetBuilder
    {
        private const string ITEMS_PATH = "Assets/Starfall/Data/Items/";
        private const string MATERIALS_PATH = "Assets/Starfall/Art/Items/Materials/";
        private const string LIT_SHADER = "Universal Render Pipeline/Lit";
        private const float COLLIDER_PADDING = 0.15f;   // a bigger target is easier to aim at
        private const float VISUAL_SCALE = 1.5f;        // larger than life so it reads in the dark rooms
        private const float GLOW_INTENSITY = 1.2f;
        private const float GLOW_RANGE = 2.6f;
        private const float ACCENT_EMISSION = 1.6f;

        private static readonly Color HAMMER_COLOR = new Color(1f, 0.62f, 0.1f);
        private static readonly Color WRENCH_COLOR = new Color(0.2f, 0.85f, 1f);
        private static readonly Color FUEL_COLOR = new Color(0.35f, 1f, 0.45f);

        /// <summary>Creates or updates the item assets and returns the requested one.</summary>
        public static ItemData Item(ItemKind kind)
        {
            switch (kind)
            {
                case ItemKind.Hammer:
                    return EnsureItem("Item_Hammer", "Hammer", "Use it on the damaged engine part.", HAMMER_COLOR);
                case ItemKind.Wrench:
                    return EnsureItem("Item_Wrench", "Wrench", "Use it on the loose engine fitting.", WRENCH_COLOR);
                default:
                    return EnsureItem("Item_FuelCell", "Fuel Cell", "Plug it into the empty engine socket.", FUEL_COLOR);
            }
        }

        private static ItemData EnsureItem(string assetName, string displayName, string hint, Color color)
        {
            string path = ITEMS_PATH + assetName + ".asset";
            var item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
            if (item == null)
            {
                System.IO.Directory.CreateDirectory(ITEMS_PATH);
                item = ScriptableObject.CreateInstance<ItemData>();
                AssetDatabase.CreateAsset(item, path);
            }
            SetFields(item, so =>
            {
                so.FindProperty("displayName").stringValue = displayName;
                so.FindProperty("pickupHint").stringValue = hint;
                so.FindProperty("color").colorValue = color;
            });
            EditorUtility.SetDirty(item);
            AssetDatabase.SaveAssets();
            return item;
        }

        /// <summary>
        /// A hovering pickup for the item. With droppable it starts hidden with a kinematic Rigidbody until
        /// ItemPickup.Drop() throws it out (local +Z), then it lands and starts hovering.
        /// A non-droppable pickup should be placed at hover height (about 1 m above the floor).
        /// </summary>
        public static ItemPickup CreatePickup(ItemKind kind, Transform parent, Vector3 position, Quaternion rotation,
            bool droppable)
        {
            var item = Item(kind);
            var root = new GameObject($"{item.DisplayName.Replace(" ", "")}Pickup");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, rotation);

            CreateVisual(kind, root.transform);
            var box = AddBoundsCollider(root);
            box.size += Vector3.one * COLLIDER_PADDING;

            var glow = CreatePointLight("Glow", root.transform, position, item.Color, GLOW_INTENSITY, GLOW_RANGE);
            glow.transform.localPosition = Vector3.up * 0.45f;   // above the item, so the floor is not blown out
            glow.shadows = LightShadows.None;

            var audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.minDistance = 1.5f;
            audio.maxDistance = 20f;

            if (droppable)
            {
                var body = root.AddComponent<Rigidbody>();
                body.mass = 1.5f;
                body.isKinematic = true;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }

            var pickup = root.AddComponent<ItemPickup>();
            SetFields(pickup, so =>
            {
                so.FindProperty("item").objectReferenceValue = item;
                so.FindProperty("hoverAfterLanding").boolValue = droppable;
                so.FindProperty("visual").objectReferenceValue = root.transform.GetChild(0);
                so.FindProperty("glow").objectReferenceValue = glow;
                so.FindProperty("audioSource").objectReferenceValue = audio;
            });
            if (droppable) root.SetActive(false);
            return pickup;
        }

        // ---------- Placeholder visuals ----------

        private static void CreateVisual(ItemKind kind, Transform parent)
        {
            var visual = Group("Visual", parent);
            visual.localScale = Vector3.one * VISUAL_SCALE;
            var metal = Material("M_ItemMetal", new Color(0.55f, 0.58f, 0.62f), metallic: 0.9f, smoothness: 0.6f);
            switch (kind)
            {
                case ItemKind.Hammer:
                {
                    var grip = Material("M_ItemHammerGrip", HAMMER_COLOR * 0.8f, 0f, 0.35f,
                        emission: HAMMER_COLOR * ACCENT_EMISSION);
                    Part(PrimitiveType.Cylinder, visual, new Vector3(0f, 0f, 0f), new Vector3(0.05f, 0.2f, 0.05f), grip);
                    Part(PrimitiveType.Cube, visual, new Vector3(0f, 0.2f, 0f), new Vector3(0.22f, 0.08f, 0.08f), metal);
                    visual.localEulerAngles = new Vector3(0f, 0f, 20f);
                    break;
                }
                case ItemKind.Wrench:
                {
                    var accent = Material("M_ItemWrenchGrip", WRENCH_COLOR * 0.7f, 0.2f, 0.4f,
                        emission: WRENCH_COLOR * ACCENT_EMISSION);
                    Part(PrimitiveType.Cube, visual, Vector3.zero, new Vector3(0.045f, 0.34f, 0.02f), metal);
                    Part(PrimitiveType.Cube, visual, new Vector3(0f, -0.05f, 0f), new Vector3(0.055f, 0.16f, 0.028f), accent);
                    Part(PrimitiveType.Cube, visual, new Vector3(-0.03f, 0.19f, 0f), new Vector3(0.03f, 0.07f, 0.024f), metal);
                    Part(PrimitiveType.Cube, visual, new Vector3(0.03f, 0.19f, 0f), new Vector3(0.03f, 0.07f, 0.024f), metal);
                    Part(PrimitiveType.Cylinder, visual, new Vector3(0f, -0.19f, 0f), new Vector3(0.08f, 0.012f, 0.08f), metal,
                        new Vector3(90f, 0f, 0f));
                    visual.localEulerAngles = new Vector3(0f, 0f, -25f);
                    break;
                }
                default:
                {
                    var glowing = Material("M_ItemFuelGlow", FUEL_COLOR, 0f, 0.8f, emission: FUEL_COLOR * 2.5f);
                    Part(PrimitiveType.Cylinder, visual, Vector3.zero, new Vector3(0.13f, 0.16f, 0.13f), metal);
                    Part(PrimitiveType.Cylinder, visual, Vector3.zero, new Vector3(0.145f, 0.07f, 0.145f), glowing);
                    Part(PrimitiveType.Cylinder, visual, new Vector3(0f, 0.17f, 0f), new Vector3(0.06f, 0.02f, 0.06f), metal);
                    break;
                }
            }
        }

        private static void Part(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material,
            Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());   // the pickup root has one collider
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            if (euler.HasValue) go.transform.localEulerAngles = euler.Value;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static Material Material(string name, Color color, float metallic, float smoothness, Color? emission = null)
        {
            string path = MATERIALS_PATH + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var shader = Shader.Find(LIT_SHADER);
                if (shader == null) throw new System.InvalidOperationException($"Shader '{LIT_SHADER}' not found.");
                System.IO.Directory.CreateDirectory(MATERIALS_PATH);
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                material.SetColor("_EmissionColor", emission.Value);
                // Not None: URP's validation reads None as "emission is black" and removes _EMISSION.
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            ValidateLitMaterial(material);
            AssetDatabase.SaveAssets();
            return material;
        }
    }
}
