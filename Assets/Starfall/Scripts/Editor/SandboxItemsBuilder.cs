using Starfall.Devices;
using Starfall.Level;
using Starfall.Settings;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using static Starfall.EditorTools.SceneBuildUtils;
using static Starfall.EditorTools.StationBuildUtils;

namespace Starfall.EditorTools
{
    /// <summary>
    /// Builds Assets/Starfall/Scenes/Sandbox/Sandbox_Items.unity, a test room for the item systems. It is not
    /// in Build Settings. Menu: Starfall > Build Sandbox Items Scene.
    /// The player starts armed in a kit room. A wrench hovers in the middle; the console on the west wall
    /// needs it ("Requires Wrench") and one question; repairing it throws a fuel cell out that lands and
    /// hovers. Three objectives track the steps.
    /// </summary>
    public static class SandboxItemsBuilder
    {
        public const string SCENE_PATH = "Assets/Starfall/Scenes/Sandbox/Sandbox_Items.unity";
        private const float CONSOLE_DEPTH = 1.5f;     // Wall_Console_01_Half thickness
        private const float PICKUP_HOVER_Y = 0.9f;

        [MenuItem("Starfall/Build Sandbox Items Scene")]
        public static void Build()
        {
            StarfallHudBuilder.UpdateGuidanceHud();
            BuildSceneAt(SCENE_PATH, BuildContents);
        }

        private static void BuildContents()
        {
            SpaceBackdropBuilder.SetupMaterials();
            ApplyRenderSettings();
            var env = Group("Environment");

            var room = Place("Simple_Room_01", env, Vector3.zero, 0f);
            var westWall = FindChildAt(room, "Wall_Simple_05_Long", new Vector3(0f, 0f, 6f));
            westWall.SetActive(false);
            Place("Wall_Simple_01_Long", env, westWall.transform.position, westWall.transform.eulerAngles.y, name: "ConsoleWall");
            var consolePosition = westWall.transform.position + westWall.transform.right * CONSOLE_DEPTH + Vector3.forward * 1.5f;
            var console = Place("Wall_Console_01_Half", env, consolePosition, westWall.transform.eulerAngles.y,
                name: "TestConsole");

            var hud = InstantiateHud();
            var capsule = BuildPlayer(hud, new Vector3(12f, 0.1f, 9f), 270f, out var camera);
            AddCombatPlayer(capsule, camera, 100f, startEquipped: true);

            var tracker = new GameObject("ObjectiveTracker").AddComponent<ObjectiveTracker>();
            SetFields(tracker, so =>
            {
                var list = so.FindProperty("objectives");
                list.arraySize = 3;
                SetObjective(list.GetArrayElementAtIndex(0), "wrench", "Find the wrench", true);
                SetObjective(list.GetArrayElementAtIndex(1), "repair", "Repair the test console", true, "fuel");
                SetObjective(list.GetArrayElementAtIndex(2), "fuel", "Collect the fuel cell", false);
                so.FindProperty("startBanner").stringValue = "SANDBOX: ITEMS\n<size=60%>Test pickups, required items and objectives</size>";
            });

            var items = Group("Items");
            var wrench = ItemAssetBuilder.CreatePickup(ItemKind.Wrench, items, new Vector3(7f, PICKUP_HOVER_Y, 12f),
                Quaternion.identity, droppable: false);
            UnityEventTools.AddStringPersistentListener(wrench.OnPickedUp, tracker.Complete, "wrench");

            // The fuel cell waits inside the console and is thrown into the room (+X) on repair.
            var consoleFront = console.transform.position + new Vector3(0.05f, 2f, 1.6f);
            var fuel = ItemAssetBuilder.CreatePickup(ItemKind.FuelCell, items, consoleFront + new Vector3(0.45f, -0.6f, 0f),
                Quaternion.Euler(0f, 90f, 0f), droppable: true);
            UnityEventTools.AddStringPersistentListener(fuel.OnPickedUp, tracker.Complete, "fuel");

            AddBoundsCollider(console);
            var malfunction = MalfunctionBuilder.Add(console.transform, consoleFront + new Vector3(0f, 0.2f, 0f),
                Vector3.right, consoleFront + new Vector3(0.1f, 1.25f, 0f), addFaultLight: true);
            var device = console.AddComponent<RepairableDevice>();
            SetFields(device, so =>
            {
                so.FindProperty("deviceName").stringValue = "test console";
                SetObjectArray(so.FindProperty("questionPool"), new Object[] { Question("L1_D1_Q1_IfElse") });
                so.FindProperty("requiredItem").objectReferenceValue = wrench.Item;
                so.FindProperty("missingItemHint").stringValue = "A wrench is hovering somewhere in this room.";
                SetObjectArray(so.FindProperty("deactivateOnRepair"), new Object[] { malfunction });
            });
            UnityEventTools.AddPersistentListener(device.OnRepaired, fuel.Drop);
            UnityEventTools.AddStringPersistentListener(device.OnRepaired, tracker.Complete, "repair");

            BuildPostProcessing();
            new GameObject("SfxVolume").AddComponent<SfxVolumeApplier>();
            UiBuildUtils.CreateFader();
        }

        private static void SetObjective(SerializedProperty element, string id, string text, bool activeAtStart,
            params string[] then)
        {
            element.FindPropertyRelative("id").stringValue = id;
            element.FindPropertyRelative("text").stringValue = text;
            element.FindPropertyRelative("activeAtStart").boolValue = activeAtStart;
            var next = element.FindPropertyRelative("then");
            next.arraySize = then.Length;
            for (int i = 0; i < then.Length; i++) next.GetArrayElementAtIndex(i).stringValue = then[i];
        }
    }
}
