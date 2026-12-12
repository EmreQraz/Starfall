using System.Collections.Generic;
using System.Linq;
using Starfall.Combat;
using Starfall.Devices;
using Starfall.Interaction;
using Starfall.Items;
using Starfall.Questions;
using Starfall.Settings;
using Starfall.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static Starfall.EditorTools.SceneBuildUtils;

namespace Starfall.EditorTools
{
    /// <summary>
    /// Station pieces shared by the gameplay scene builders (Level 1, Transit): kit doors, crates,
    /// emergency lights, the player rig, render settings and post-processing.
    /// </summary>
    public static class StationBuildUtils
    {
        public const float SEGMENT = 6f;            // kit wall / floor module size
        public const string HUD_PATH = "Assets/Starfall/Prefabs/UI/StarfallHUD.prefab";

        private const string QUESTIONS = "Assets/Starfall/Data/Questions/";
        private const string POST_FX_PATH = "Assets/Starfall/Settings/Level1_PostFX.asset";
        private const string PLAYER_PREFAB = "NestedParent_Unpack";
        private const float DOOR_WIDTH_SCALE = 0.6f; // kit door is 10 m wide; 0.6 fits one 6 m wall segment
        private const float KIT_DOOR_WIDTH = 10f;
        private const float VIEW_MODEL_NEAR_CLIP = 0.05f;

        public static readonly Color EMERGENCY_RED = new Color(1f, 0.12f, 0.08f);
        public static readonly Color PANEL_CYAN = new Color(0.2f, 0.85f, 1f);
        public static readonly Color REPAIRED_GREEN = new Color(0.3f, 1f, 0.5f);

        public static GameObject InstantiateHud() =>
            (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(HUD_PATH));

        public static void EmergencyLight(Transform parent, Vector3 position, float yRotation, float range)
        {
            var fixture = Place("Light_SideLight_01", parent, position, yRotation, name: "EmergencyLight");
            var light = fixture.GetComponentInChildren<Light>(true);
            light.color = EMERGENCY_RED;
            light.intensity = 2.5f;
            light.range = range;
        }

        public static void PlaceCrate(Transform parent, Vector3 position, float yRotation)
        {
            var crate = Place("Crate_01", parent, position, yRotation);
            SetActive(LightObjects(crate), false);
            AddBoundsCollider(crate);
        }

        /// <summary>
        /// Kit sliding door (two half arches + two leaves), scaled to fill a 6 m opening that runs from
        /// openingTopZ - 6 to openingTopZ in a wall whose inner face is at x = wallX.
        /// </summary>
        public static Door BuildDoor(string name, Transform parent, float wallX, float openingTopZ) =>
            BuildDoor(name, parent, new Vector3(wallX, 0f, openingTopZ), 0f);

        /// <summary>
        /// Door in a wall of a 6 m grid room (see BuildRoom) opening the given wall cell. The frame sits in
        /// the wall's thickness, on the outer side of its inner face.
        /// </summary>
        public static Door BuildDoor(string name, Transform parent, RoomRect room, Side side, int cell, float floorY = 0f)
        {
            var (start, _) = room.CellSpan(side, cell);
            float inner = room.InnerFace(side);
            switch (side)
            {
                case Side.East: return BuildDoor(name, parent, new Vector3(inner, floorY, start + SEGMENT), 0f);
                case Side.West: return BuildDoor(name, parent, new Vector3(inner, floorY, start), 180f);
                case Side.North: return BuildDoor(name, parent, new Vector3(start, floorY, inner), 270f);
                default: return BuildDoor(name, parent, new Vector3(start + SEGMENT, floorY, inner), 90f);
            }
        }

        /// <summary>
        /// The kit door built as for an east wall (pivot = inner face, north end of the opening) and then
        /// turned by yaw around the pivot: 0 east wall, 180 west, 270 north, 90 south.
        /// </summary>
        public static Door BuildDoor(string name, Transform parent, Vector3 pivot, float yaw)
        {
            float width = KIT_DOOR_WIDTH * DOOR_WIDTH_SCALE;
            var root = Group(name, parent);
            root.position = pivot;
            var scale = new Vector3(DOOR_WIDTH_SCALE, 1f, 1f);

            Place("DoorWay_01_Large", root, root.position, 270f, scale, "Frame_A");
            Place("DoorWay_01_Large", root, root.position + new Vector3(1f, 0f, -width), 90f, scale, "Frame_B");
            var left = Place("Door_Left_01", root, root.position + new Vector3(1f, 0f, 0f), 270f, scale, "Leaf_Left");
            var right = Place("Door_Right_01", root, root.position + new Vector3(1f, 0f, -width), 270f, scale, "Leaf_Right");

            var door = root.gameObject.AddComponent<Door>();
            float slide = width * 0.5f;
            SetFields(door, so =>
            {
                var leaves = so.FindProperty("leaves");
                leaves.arraySize = 2;
                leaves.GetArrayElementAtIndex(0).FindPropertyRelative("transform").objectReferenceValue = left.transform;
                leaves.GetArrayElementAtIndex(0).FindPropertyRelative("openOffset").vector3Value = new Vector3(0f, 0f, slide);
                leaves.GetArrayElementAtIndex(1).FindPropertyRelative("transform").objectReferenceValue = right.transform;
                leaves.GetArrayElementAtIndex(1).FindPropertyRelative("openOffset").vector3Value = new Vector3(0f, 0f, -slide);
            });
            root.rotation = Quaternion.Euler(0f, yaw, 0f);
            RoomBuildUtils.TameLights(root.gameObject);
            return door;
        }

        public static QuestionData Question(string name)
        {
            var q = AssetDatabase.LoadAssetAtPath<QuestionData>(QUESTIONS + name + ".asset");
            if (q == null) throw new System.IO.FileNotFoundException($"Question asset missing: {QUESTIONS}{name}.asset");
            return q;
        }

        /// <summary>
        /// A device's question pool: every QuestionData in Data/Questions whose name starts with the prefix
        /// (e.g. "L2_D1_"), sorted by name. New questions named that way join the pool on the next scene build.
        /// </summary>
        public static List<Object> QuestionsWithPrefix(string prefix)
        {
            var pool = AssetDatabase.FindAssets("t:QuestionData", new[] { QUESTIONS.TrimEnd('/') })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => System.IO.Path.GetFileName(path).StartsWith(prefix))
                .OrderBy(path => path)
                .Select(path => (Object)AssetDatabase.LoadAssetAtPath<QuestionData>(path))
                .ToList();
            if (pool.Count == 0) throw new System.IO.FileNotFoundException($"No question assets named {QUESTIONS}{prefix}*");
            return pool;
        }

        /// <summary>
        /// Starter Assets first person rig with the Starfall interaction components, wired to the HUD.
        /// Returns the PlayerCapsule (tagged "Player"); its camera is Camera.main once the scene runs.
        /// </summary>
        public static GameObject BuildPlayer(GameObject hud, Vector3 position, float yRotation, out Camera camera)
        {
            var player = (GameObject)PrefabUtility.InstantiatePrefab(LoadPrefab(PLAYER_PREFAB));
            PrefabUtility.UnpackPrefabInstance(player, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            player.name = "Player";

            var capsule = player.transform.Find("PlayerCapsule").gameObject;
            capsule.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yRotation, 0f));

            camera = player.transform.Find("MainCamera").GetComponent<Camera>();
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            // The Cinemachine 3 version of the Starter Assets prefab loses the follow target.
            var cameraRoot = capsule.transform.Find("PlayerCameraRoot");
            var followCamera = player.transform.Find("PlayerFollowCamera").GetComponent("CinemachineCamera");
            SetFields(followCamera, so => so.FindProperty("Target.TrackingTarget").objectReferenceValue = cameraRoot);

            capsule.AddComponent<MouseSensitivityApplier>();
            capsule.AddComponent<PlayerInventory>();
            var playerLock = capsule.AddComponent<PlayerControlLock>();
            var interactor = capsule.AddComponent<PlayerInteractor>();
            var viewOrigin = camera.transform;
            SetFields(interactor, so =>
            {
                so.FindProperty("viewOrigin").objectReferenceValue = viewOrigin;
                so.FindProperty("promptUI").objectReferenceValue = hud.GetComponentInChildren<InteractionPromptUI>(true);
            });
            SetFields(hud.GetComponentInChildren<QuestionPanel>(true),
                so => so.FindProperty("playerLock").objectReferenceValue = playerLock);
            return capsule;
        }

        /// <summary>
        /// Health, hurt sound, death handling and the first person blaster for a combat scene. With
        /// startEquipped the blaster is in hand from the first frame (scenes after Transit).
        /// </summary>
        public static Weapon AddCombatPlayer(GameObject capsule, Camera camera, float maxHealth, bool startEquipped)
        {
            var health = capsule.AddComponent<Health>();
            SetFields(health, so => so.FindProperty("maxHealth").floatValue = maxHealth);

            var hurtSource = capsule.AddComponent<AudioSource>();
            hurtSource.playOnAwake = false;
            hurtSource.spatialBlend = 0f;
            hurtSource.volume = 0.8f;
            var death = capsule.AddComponent<PlayerDeath>();
            SetFields(death, so => so.FindProperty("hurtSource").objectReferenceValue = hurtSource);

            // The view model sits closer than the default 0.2 m near plane; Cinemachine owns the lens.
            var followCamera = capsule.transform.parent.Find("PlayerFollowCamera").GetComponent("CinemachineCamera");
            SetFields(followCamera, so => so.FindProperty("Lens.NearClipPlane").floatValue = VIEW_MODEL_NEAR_CLIP);

            var weapon = CombatAssetBuilder.CreateWeapon(camera);
            if (startEquipped)
            {
                SetFields(weapon, so => so.FindProperty("startEquipped").boolValue = true);
                weapon.gameObject.SetActive(true);
            }
            SetFields(capsule.GetComponent<PlayerControlLock>(),
                so => SetObjectArray(so.FindProperty("alsoDisable"), new Object[] { weapon }));
            return weapon;
        }

        public static void ApplyRenderSettings()
        {
            RenderSettings.skybox = SpaceBackdropBuilder.SkyboxMaterial;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.035f, 0.04f, 0.055f);
            RenderSettings.reflectionIntensity = 0.25f;
            RenderSettings.fog = false;
        }

        public static void BuildPostProcessing()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(POST_FX_PATH);
            if (profile == null)
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(POST_FX_PATH));
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, POST_FX_PATH);

                var bloom = profile.Add<Bloom>(true);
                bloom.threshold.Override(0.9f);
                bloom.intensity.Override(0.9f);
                bloom.scatter.Override(0.65f);
                profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
                var vignette = profile.Add<Vignette>(true);
                vignette.intensity.Override(0.3f);
                vignette.smoothness.Override(0.5f);
                foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
                AssetDatabase.SaveAssets();
            }

            var volume = new GameObject("GlobalVolume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }
    }
}
