using System.Collections.Generic;
using System.Linq;
using Starfall.Cinematics;
using Starfall.Combat;
using Starfall.Devices;
using Starfall.Items;
using Starfall.Level;
using Starfall.Settings;
using TMPro;
using Unity.AI.Navigation;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using static Starfall.EditorTools.RoomBuildUtils;
using static Starfall.EditorTools.SceneBuildUtils;
using static Starfall.EditorTools.StationBuildUtils;

namespace Starfall.EditorTools
{
    /// <summary>
    /// Builds Assets/Starfall/Scenes/Level2.unity, "Escape Shuttle". Menu: Starfall > Build Level 2 Scene.
    /// Layout (top view, +X east, +Z north, 6 m grid):
    /// - Engine bay (hub) x 0..30, z 0..30, 8 m high, with the shuttle's main engine and its 3 faults in the
    ///   middle. Each fault faces the door of the room that holds its tool.
    /// - West door -> corridor x -8..-2 -> ROOM 1 x -28..-10, z 6..24 (infected crew, hammer).
    /// - East door -> corridor x 32..38 -> ROOM 2 x 40..88, z 6..24 (parkour over a pit, wrench).
    /// - South door (x 12..18) -> ROOM 3, a steam vent corridor z -2..-44 (fuel cell).
    /// - South door (x 24..30) -> arrival vestibule where the player starts.
    /// - North door -> the shuttle: boarding corridor z 32..38 -> cockpit x 6..24, z 40..52 with a
    ///   windshield onto the launch bay (z 52..94) and its hangar doors.
    /// Repairing all faults opens the COCKPIT door; entering the cockpit ends the level.
    /// </summary>
    public static class Level2SceneBuilder
    {
        public const string SCENE_PATH = "Assets/Starfall/Scenes/Level2.unity";
        private const string NAVMESH_PATH = "Assets/Starfall/Scenes/Level2_NavMesh.asset";
        private const string END_SCENE = "MainMenu";

        private const float LEVEL_MUSIC_VOLUME = 0.32f;
        private const float PLAYER_HEALTH = 100f;
        private const float PICKUP_HOVER_Y = 0.9f;
        private const float SIGN_Y = 5.0f;               // sign centre above the 4 m doors
        private const float DOOR_SENSOR_DEPTH = 7f;       // auto door trigger reach across the wall

        // Rooms (inner floor rectangles).
        private static readonly RoomRect HUB = new RoomRect(0f, 0f, 5, 5);
        private static readonly RoomRect ROOM1 = new RoomRect(-28f, 6f, 3, 3);
        private static readonly RoomRect ROOM2 = new RoomRect(40f, 6f, 8, 3);
        private static readonly RoomRect COCKPIT = new RoomRect(6f, 40f, 3, 2);
        private static readonly RoomRect LAUNCH_BAY = new RoomRect(-6f, 52f, 7, 7);
        private const int DOOR_CELL = 2;                  // middle cell of the hub walls
        private const int ARRIVAL_CELL = 4;
        private const int ROOM3_SEGMENTS = 7;
        private const float ROOM2_PIT_Y = -8f;

        private static readonly Vector3 ENGINE_POSITION = new Vector3(15f, 0f, 16f);

        private static readonly Color ROOM1_COLOR = new Color(1f, 0.55f, 0.12f);
        private static readonly Color ROOM2_COLOR = new Color(0.2f, 0.85f, 1f);
        private static readonly Color ROOM3_COLOR = new Color(0.35f, 1f, 0.45f);
        private static readonly Color COCKPIT_COLOR = new Color(0.75f, 0.85f, 1f);

        private const string WALL = "Wall_Simple_01_Long";
        private const string WALL_ALT = "Wall_Simple_02_Long";
        private const string WALL_UPPER = "Wall_Up_01_Long";
        private const string WALL_PLAIN = "Wall_Cube_01_Long";

        [MenuItem("Starfall/Build Level 2 Scene")]
        public static void Build()
        {
            Level2AssetBuilder.Build();
            BuildSceneAt(SCENE_PATH, BuildContents);
            UpdateBuildSettings();
        }

        private class Doors
        {
            public Door room1, room2, room3, cockpit, arrival;
        }

        private static void BuildContents()
        {
            SpaceBackdropBuilder.SetupMaterials();   // skybox must exist before render settings use it
            ApplyRenderSettings();
            var env = Group("Environment");

            var doors = BuildEngineBay(Group("EngineBay", env));
            var room1Door = BuildRoom1(Group("Room1", env));
            var room2 = BuildRoom2(Group("Room2", env));
            var room3 = BuildRoom3(Group("Room3", env));
            BuildArrival(Group("Arrival", env));
            var shuttle = Group("Shuttle", env);
            var cockpitTrigger = BuildCockpit(shuttle, out var cockpitLights);
            var hangarDoors = BuildLaunchBay(Group("LaunchBay", env));

            // Bake before the player exists so its CharacterController does not cut a hole in the NavMesh.
            BakeNavMesh(env);

            var hud = InstantiateHud();
            var capsule = BuildPlayer(hud, new Vector3(27f, 0.1f, -5f), 0f, out var camera);
            AddCombatPlayer(capsule, camera, PLAYER_HEALTH, startEquipped: true);
            var spawn = Group("Spawn_EngineBay");
            spawn.SetPositionAndRotation(new Vector3(22f, 0.1f, 4f), Quaternion.Euler(0f, -20f, 0f));
            capsule.AddComponent<PlatformRider>();
            capsule.AddComponent<CameraFeedback>();
            capsule.AddComponent<PlayerImpulse>();
            var respawn = capsule.AddComponent<PlayerRespawn>();
            SetFields(respawn, so => so.FindProperty("startPoint").objectReferenceValue = spawn);
            AddCheckpoint("Checkpoint_EngineBay", env, HUB.Center(2f), new Vector3(29f, 4f, 29f), spawn);

            var tracker = BuildObjectives();
            var engine = BuildEngine(env);
            var faults = BuildFaults(Group("Faults"), engine, tracker);

            var items = Group("Items");
            BuildRoom1Encounter(Group("Room1Encounter"), room1Door, items, tracker);
            var wrench = AddItem(ItemKind.Wrench, items, new Vector3(ROOM2.X1 - 3f, PICKUP_HOVER_Y, ROOM2.Center().z), tracker, "wrench");
            var bridge = BuildRoom2Course(Group("Room2Course"));
            UnityEventTools.AddVoidPersistentListener(wrench.OnPickedUp, bridge.Open);
            UnityEventTools.AddStringPersistentListener(wrench.OnPickedUp, tracker.Announce,
                "MAINTENANCE BRIDGE EXTENDED\n<size=60%>Take the bridge back to the engine bay</size>");
            var fuel = AddItem(ItemKind.FuelCell, items, room3, tracker, "fuel");
            foreach (var vent in BuildRoom3Vents(Group("Room3Vents")))
            {
                UnityEventTools.AddVoidPersistentListener(fuel.OnPickedUp, vent.Shutdown);
            }
            UnityEventTools.AddStringPersistentListener(fuel.OnPickedUp, tracker.Announce,
                "VENT PRESSURE RELEASED\n<size=60%>The way back is clear</size>");

            var manager = new GameObject("LevelManager").AddComponent<LevelManager>();
            SetFields(manager, so =>
            {
                SetObjectArray(so.FindProperty("devices"), faults.Cast<Object>().ToList());
                so.FindProperty("exitDoor").objectReferenceValue = doors.cockpit;
                so.FindProperty("nextSceneName").stringValue = END_SCENE;
                SetObjectArray(so.FindProperty("activateOnComplete"),
                    EngineOnlineObjects(engine).Concat(cockpitLights).Cast<Object>().ToList());
            });
            UnityEventTools.AddStringPersistentListener(manager.OnAllDevicesRepaired, tracker.Activate, "cockpit");
            UnityEventTools.AddStringPersistentListener(manager.OnAllDevicesRepaired, tracker.Announce,
                "<color=#5CFF9D>ENGINE ONLINE</color>\n<size=60%>The COCKPIT door is open</size>");
            var cinematic = BuildLaunchCinematic(Group("LaunchCinematic"), hud, hangarDoors, camera);
            UnityEventTools.AddVoidPersistentListener(cockpitTrigger.OnEntered, cinematic.Play);
            UnityEventTools.AddStringPersistentListener(cockpitTrigger.OnEntered, tracker.Complete, "cockpit");

            BuildPostProcessing();
            MenuSceneBuilder.CreateMusic(LEVEL_MUSIC_VOLUME);
            new GameObject("SfxVolume").AddComponent<SfxVolumeApplier>();
            UiBuildUtils.CreateFader();

            SpaceBackdropBuilder.Build(null, new Vector3(15f, 4f, LAUNCH_BAY.Z1), Vector3.forward);
        }

        // ---------- Engine bay ----------

        private static Doors BuildEngineBay(Transform parent)
        {
            var openings = new[]
            {
                (Side.West, DOOR_CELL), (Side.East, DOOR_CELL), (Side.South, DOOR_CELL), (Side.North, DOOR_CELL),
                (Side.South, ARRIVAL_CELL),
            };
            var glass = new HashSet<(int, int)> { (1, 1), (2, 1), (3, 1), (1, 2), (2, 2), (3, 2), (1, 3), (2, 3), (3, 3) };
            BuildRoom("Shell", parent, HUB, 0f, new[] { WALL, WALL_UPPER }, openings, glassRoofCells: glass);

            var doors = new Doors
            {
                room1 = HubDoor("Door_Room1", parent, Side.West, DOOR_CELL, "ROOM 1", ROOM1_COLOR),
                room2 = HubDoor("Door_Room2", parent, Side.East, DOOR_CELL, "ROOM 2", ROOM2_COLOR),
                room3 = HubDoor("Door_Room3", parent, Side.South, DOOR_CELL, "ROOM 3", ROOM3_COLOR),
                cockpit = HubDoor("Door_Cockpit", parent, Side.North, DOOR_CELL, "COCKPIT", COCKPIT_COLOR, auto: false),
                arrival = HubDoor("Door_Arrival", parent, Side.South, ARRIVAL_CELL, "HANGAR LIFT", new Color(0.5f, 0.55f, 0.6f),
                    signWidth: 2.6f, fontSize: 80f),
            };

            // Lighting: dim emergency red on the walls, cool work lights on the engine from above.
            EmergencyLight(parent, new Vector3(0f, 3.1f, 4f), 0f, 12f);
            EmergencyLight(parent, new Vector3(0f, 3.1f, 26f), 0f, 12f);
            EmergencyLight(parent, new Vector3(30f, 3.1f, 4f), 180f, 12f);
            EmergencyLight(parent, new Vector3(30f, 3.1f, 26f), 180f, 12f);
            foreach (var (x, z, shadows) in new[] { (9f, 10f, true), (21f, 10f, false), (9f, 22f, false), (21f, 22f, true) })
            {
                var spot = CreatePointLight("WorkLight", parent, new Vector3(x, 7.4f, z), new Color(0.75f, 0.85f, 1f), 30f, 16f);
                spot.type = LightType.Spot;
                spot.spotAngle = 70f;
                spot.innerSpotAngle = 35f;
                spot.transform.rotation = Quaternion.LookRotation(ENGINE_POSITION + Vector3.up * 1.5f - spot.transform.position);
                spot.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            }

            PlaceCrate(parent, new Vector3(3f, 0f, 3f), 20f);
            PlaceCrate(parent, new Vector3(4.6f, 0f, 2.2f), 80f);
            PlaceCrate(parent, new Vector3(26.5f, 0f, 27f), 10f);
            PlaceCrate(parent, new Vector3(26.6f, 0.75f, 27.1f), 55f);
            PlaceCrate(parent, new Vector3(3.5f, 0f, 27f), 35f);
            return doors;
        }

        /// <summary>A hub door with its sign above; room doors open by themselves when the player comes close.</summary>
        private static Door HubDoor(string name, Transform parent, Side side, int cell, string label, Color color,
            bool auto = true, float signWidth = 3.6f, float fontSize = 120f)
        {
            var door = BuildDoor(name, parent, HUB, side, cell);
            var inward = RoomRect.Inward(side);
            BuildSign($"Sign_{name}", parent, label, HUB.CellCenter(side, cell, SIGN_Y) + inward * 0.06f, inward, color,
                width: signWidth, fontSize: fontSize);
            if (auto) AddAutoDoor(door, HUB.CellCenter(side, cell, 2f), side);
            return door;
        }

        private static AutoDoor AddAutoDoor(Door door, Vector3 center, Side side)
        {
            var go = new GameObject("AutoDoorSensor", typeof(BoxCollider));
            go.transform.SetParent(door.transform, true);
            go.transform.position = center;
            var box = go.GetComponent<BoxCollider>();
            box.isTrigger = true;
            bool alongZ = side == Side.West || side == Side.East;
            box.size = alongZ ? new Vector3(DOOR_SENSOR_DEPTH, 4f, SEGMENT) : new Vector3(SEGMENT, 4f, DOOR_SENSOR_DEPTH);
            var auto = go.AddComponent<AutoDoor>();
            SetFields(auto, so => so.FindProperty("door").objectReferenceValue = door);
            return auto;
        }

        private static GameObject BuildEngine(Transform parent)
        {
            var engine = (GameObject)PrefabUtility.InstantiatePrefab(Level2AssetBuilder.LoadModel("SM_ShuttleEngine"), parent);
            engine.name = "ShuttleEngine";
            engine.transform.position = ENGINE_POSITION;
            engine.transform.Find("Engine_Body").gameObject.AddComponent<MeshCollider>();
            foreach (var part in new[] { "Housing_Fixed", "Coupling_Fixed", "FuelCell_Installed" })
            {
                engine.transform.Find(part).gameObject.SetActive(false);
            }
            foreach (var go in EngineOnlineObjects(engine)) go.SetActive(false);
            return engine;
        }

        private static List<GameObject> EngineOnlineObjects(GameObject engine)
        {
            var list = new List<GameObject>
            {
                engine.transform.Find("Nozzle_Glow").gameObject,
                engine.transform.Find("Engine_Lights").gameObject,
            };
            var glowRoot = engine.transform.Find("OnlineGlow");
            if (glowRoot == null)
            {
                glowRoot = Group("OnlineGlow", engine.transform);
                var nozzle = CreatePointLight("NozzleLight", glowRoot, ENGINE_POSITION + new Vector3(0f, 2.6f, -5.5f),
                    Level2AssetBuilder.ENGINE_CYAN, 6f, 9f);
                nozzle.shadows = LightShadows.None;
                var top = CreatePointLight("EngineLight", glowRoot, ENGINE_POSITION + new Vector3(0f, 5.5f, 0f),
                    Level2AssetBuilder.ENGINE_CYAN, 3f, 10f);
                top.shadows = LightShadows.None;
            }
            list.Add(glowRoot.gameObject);
            return list;
        }

        private static List<RepairableDevice> BuildFaults(Transform parent, GameObject engine, ObjectiveTracker tracker)
        {
            var e = ENGINE_POSITION;
            var housing = BuildFault(parent, engine, "Fault1_EngineHousing", "engine housing", "Repair", "Finish repair",
                center: e + new Vector3(-2.35f, 1.75f, 1.0f), size: new Vector3(0.9f, 1.9f, 2.6f), outward: Vector3.left,
                questions: new[] { "L2_D1_Q1_ForLoop", "L2_D1_Q2_ArrayIndex" }, item: ItemKind.Hammer,
                hint: "Search ROOM 1, west of the engine.", broken: "Housing_Broken", fixedPart: "Housing_Fixed");
            var coupling = BuildFault(parent, engine, "Fault2_FuelCoupling", "fuel coupling", "Repair", "Finish repair",
                center: e + new Vector3(2.5f, 1.35f, 0.9f), size: new Vector3(0.9f, 1.3f, 2.2f), outward: Vector3.right,
                questions: new[] { "L2_D2_Q1_Parameters", "L2_D2_Q2_ReturnValue" }, item: ItemKind.Wrench,
                hint: "Search ROOM 2, east of the engine.", broken: "Coupling_Broken", fixedPart: "Coupling_Fixed");
            var port = BuildFault(parent, engine, "Fault3_FuelPort", "fuel cell", "Install", "Install fuel cell",
                center: e + new Vector3(0f, 0.85f, -7.6f), size: new Vector3(1.4f, 1.7f, 1.2f), outward: Vector3.back,
                questions: new[] { "L2_D3_Q1_Or", "L2_D3_Q2_Break" }, item: ItemKind.FuelCell,
                hint: "Search ROOM 3, south of the engine.", broken: null, fixedPart: "FuelCell_Installed");

            UnityEventTools.AddStringPersistentListener(housing.OnRepaired, tracker.Complete, "fault1");
            UnityEventTools.AddStringPersistentListener(coupling.OnRepaired, tracker.Complete, "fault2");
            UnityEventTools.AddStringPersistentListener(port.OnRepaired, tracker.Complete, "fault3");
            return new List<RepairableDevice> { housing, coupling, port };
        }

        private static RepairableDevice BuildFault(Transform parent, GameObject engine, string name, string deviceName,
            string verb, string finishLabel, Vector3 center, Vector3 size, Vector3 outward, string[] questions,
            ItemKind item, string hint, string broken, string fixedPart)
        {
            var go = new GameObject(name, typeof(BoxCollider));
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.GetComponent<BoxCollider>().size = size;

            var sparkPoint = center + outward * (Mathf.Abs(Vector3.Dot(size, outward)) * 0.5f) + Vector3.up * 0.3f;
            var malfunction = MalfunctionBuilder.Add(go.transform, sparkPoint, outward,
                center + outward * 0.7f + Vector3.up * (size.y * 0.5f + 0.75f), addFaultLight: true);

            var toDeactivate = new List<Object> { malfunction };
            if (broken != null) toDeactivate.Add(engine.transform.Find(broken).gameObject);
            var repairedGlow = CreatePointLight("RepairedGlow", go.transform, sparkPoint + outward * 0.5f, REPAIRED_GREEN, 1.2f, 3.5f);
            repairedGlow.shadows = LightShadows.None;
            repairedGlow.gameObject.SetActive(false);

            var device = go.AddComponent<RepairableDevice>();
            SetFields(device, so =>
            {
                so.FindProperty("deviceName").stringValue = deviceName;
                so.FindProperty("actionVerb").stringValue = verb;
                so.FindProperty("finishLabel").stringValue = finishLabel;
                SetObjectArray(so.FindProperty("questions"), questions.Select(q => (Object)Question(q)).ToList());
                so.FindProperty("requiredItem").objectReferenceValue = ItemAssetBuilder.Item(item);
                so.FindProperty("missingItemHint").stringValue = hint;
                SetObjectArray(so.FindProperty("activateOnRepair"),
                    new Object[] { engine.transform.Find(fixedPart).gameObject, repairedGlow.gameObject });
                SetObjectArray(so.FindProperty("deactivateOnRepair"), toDeactivate);
            });
            return device;
        }

        // ---------- Objectives and items ----------

        private static ObjectiveTracker BuildObjectives()
        {
            var tracker = new GameObject("ObjectiveTracker").AddComponent<ObjectiveTracker>();
            var objectives = new (string id, string text, bool active, string[] then)[]
            {
                ("hammer", "Find a hammer in ROOM 1", true, new[] { "fault1" }),
                ("wrench", "Find a wrench in ROOM 2", true, new[] { "fault2" }),
                ("fuel", "Find a fuel cell in ROOM 3", true, new[] { "fault3" }),
                ("fault1", "Repair the engine housing (hammer)", false, new string[0]),
                ("fault2", "Repair the fuel coupling (wrench)", false, new string[0]),
                ("fault3", "Install the fuel cell", false, new string[0]),
                ("cockpit", "Board the shuttle: COCKPIT door", false, new string[0]),
            };
            SetFields(tracker, so =>
            {
                var list = so.FindProperty("objectives");
                list.arraySize = objectives.Length;
                for (int i = 0; i < objectives.Length; i++)
                {
                    var o = objectives[i];
                    var element = list.GetArrayElementAtIndex(i);
                    element.FindPropertyRelative("id").stringValue = o.id;
                    element.FindPropertyRelative("text").stringValue = o.text;
                    element.FindPropertyRelative("activeAtStart").boolValue = o.active;
                    var next = element.FindPropertyRelative("then");
                    next.arraySize = o.then.Length;
                    for (int j = 0; j < o.then.Length; j++) next.GetArrayElementAtIndex(j).stringValue = o.then[j];
                }
                so.FindProperty("startBanner").stringValue =
                    "ENGINE BAY\n<size=60%>Fix the shuttle's 3 engine faults to escape the station</size>";
            });
            return tracker;
        }

        private static ItemPickup AddItem(ItemKind kind, Transform parent, Vector3 position, ObjectiveTracker tracker, string objective,
            Quaternion? rotation = null, bool droppable = false)
        {
            var pickup = ItemAssetBuilder.CreatePickup(kind, parent, position, rotation ?? Quaternion.identity, droppable);
            UnityEventTools.AddStringPersistentListener(pickup.OnPickedUp, tracker.Complete, objective);
            return pickup;
        }

        // ---------- Rooms ----------

        /// <summary>
        /// ROOM 1: an 8 m high storage room west of the hub, with its own door that seals behind the player
        /// during the quarantine fight. Returns that door's sensor.
        /// </summary>
        private static AutoDoor BuildRoom1(Transform parent)
        {
            Place("Corridor_Test_01", parent, new Vector3(-8f, 0f, 12f), 0f, name: "Corridor_Room1");
            Place("Light_Corridor_01", parent, new Vector3(-5f, 4f, 15f), 90f);
            BuildRoom("Shell", parent, ROOM1, 0f, new[] { WALL_ALT, WALL_PLAIN }, new[] { (Side.East, 1) });
            EmergencyLight(parent, new Vector3(ROOM1.x0, 3.1f, 15f), 0f, 14f);
            EmergencyLight(parent, new Vector3(ROOM1.X1, 3.1f, 8f), 180f, 10f);
            PlaceCrate(parent, new Vector3(-25f, 0f, 9f), 15f);
            PlaceCrate(parent, new Vector3(-13.5f, 0f, 22f), 70f);
            PlaceCrate(parent, new Vector3(-14f, 0f, 9f), 40f);
            TameLights(parent.gameObject);
            var door = BuildDoor("Door_Room1Inner", parent, ROOM1, Side.East, 1);
            return AddAutoDoor(door, ROOM1.CellCenter(Side.East, 1, 2f), Side.East);
        }

        // ---------- ROOM 1 encounter ----------

        private static readonly Vector3[] ROOM1_SPAWNS =
        {
            new Vector3(-23f, 0f, 11f), new Vector3(-24.5f, 0f, 18.5f), new Vector3(-18.5f, 0f, 21f),
        };
        private static readonly Vector3 ROOM1_BUTTON = new Vector3(-28f, 0f, 12.6f);   // on the west wall's inner face
        private static readonly Vector3 ROOM1_HATCH = new Vector3(-28f, 0f, 16.2f);

        /// <summary>
        /// Walking into ROOM 1 seals its door and infected crew climb out of floor hatches (WaveSpawner).
        /// Clearing them unlocks the HATCH RELEASE button; pressing it opens the supply hatch, which throws
        /// out the hammer, and lifts the lockdown. Dying during the fight resets it (RoomEncounter).
        /// </summary>
        private static void BuildRoom1Encounter(Transform parent, AutoDoor room1Door, Transform items, ObjectiveTracker tracker)
        {
            var dark = Level2AssetBuilder.Lit("M_PanelDark", new Color(0.07f, 0.075f, 0.085f), 0.45f, 0.6f);
            var stripe = Level2AssetBuilder.Lit("M_PanelStripe", ROOM1_COLOR, 0.4f, 0.2f);
            var spawnGlow = Level2AssetBuilder.Emissive(
                Level2AssetBuilder.Lit("M_HatchGlow", Level2AssetBuilder.INFECTION_GREEN, 0.5f, 0f), Level2AssetBuilder.INFECTION_GREEN * 2.5f);
            var spores = MalfunctionBuilder.AdditiveMaterial("M_InfectedSpores", new Color(2.5f, 3f, 2f, 1f));

            // Floor hatches the infected climb out of.
            var points = new List<Transform>();
            for (int i = 0; i < ROOM1_SPAWNS.Length; i++)
            {
                var point = Group($"SpawnHatch_{i + 1}", parent);
                point.SetPositionAndRotation(ROOM1_SPAWNS[i], Quaternion.LookRotation(ROOM1.Center() - ROOM1_SPAWNS[i]));
                Block(PrimitiveType.Cube, point, new Vector3(0f, 0.012f, 0f), new Vector3(1.4f, 0.02f, 1.4f), dark);
                for (int s = -1; s <= 1; s++)
                {
                    Block(PrimitiveType.Cube, point, new Vector3(s * 0.38f, 0.024f, 0f), new Vector3(0.08f, 0.01f, 1.1f), spawnGlow);
                }
                var light = CreatePointLight("HatchGlow", point, point.position + Vector3.up * 0.4f, Level2AssetBuilder.INFECTION_GREEN, 0.5f, 2.5f);
                light.shadows = LightShadows.None;
                var burst = MalfunctionBuilder.CreateParticleSystem("SporeBurst", point, spores);
                burst.transform.localPosition = Vector3.up * 0.1f;
                CombatAssetBuilder.ConfigureBurst(burst, Level2AssetBuilder.INFECTION_GREEN, speed: new Vector2(1f, 3f),
                    size: new Vector2(0.05f, 0.14f), gravity: 0.4f);
                AddSfx(point.gameObject, SfxEmitter.Sound.HatchOpen, 0.8f);
                points.Add(point);
            }

            var spawner = new GameObject("Room1Spawner").AddComponent<WaveSpawner>();
            spawner.transform.SetParent(parent, false);
            SetFields(spawner, so =>
            {
                so.FindProperty("alienPrefab").objectReferenceValue = Level2AssetBuilder.LoadInfectedPrefab();
                SetObjectArray(so.FindProperty("spawnPoints"), points.Cast<Object>().ToList());
                var waves = so.FindProperty("waveSizes");
                waves.arraySize = Level2Tuning.ROOM1_WAVES.Length;
                for (int i = 0; i < Level2Tuning.ROOM1_WAVES.Length; i++) waves.GetArrayElementAtIndex(i).intValue = Level2Tuning.ROOM1_WAVES[i];
                so.FindProperty("firstWaveDelay").floatValue = Level2Tuning.ROOM1_FIRST_DELAY;
                so.FindProperty("spawnInterval").floatValue = Level2Tuning.ROOM1_SPAWN_INTERVAL;
                so.FindProperty("healOnWaveCleared").floatValue = Level2Tuning.ROOM1_HEAL_ON_CLEAR;
                so.FindProperty("clearedMessage").stringValue = "Press the HATCH RELEASE button";
            });

            // Red rotating-style lockdown lights, on only during the fight.
            var lockdown = Group("LockdownLights", parent);
            foreach (var position in new[] { new Vector3(-19f, 6.5f, 9f), new Vector3(-19f, 6.5f, 21f) })
            {
                var light = CreatePointLight("LockdownLight", lockdown, position, new Color(1f, 0.08f, 0.05f), 6f, 16f);
                light.shadows = LightShadows.None;
                var flicker = light.gameObject.AddComponent<FlickeringLight>();
                SetFields(flicker, so =>
                {
                    so.FindProperty("flickerSpeed").floatValue = 3f;
                    so.FindProperty("minIntensity").floatValue = 0.05f;
                    so.FindProperty("blackoutChancePerSecond").floatValue = 0f;
                });
            }
            lockdown.gameObject.SetActive(false);

            var button = BuildWallButton(parent, ROOM1_BUTTON);
            var (hatchDoor, hammerSpot) = BuildSupplyHatch(parent, ROOM1_HATCH, dark, stripe);
            var hammer = AddItem(ItemKind.Hammer, items, hammerSpot.position, tracker, "hammer", hammerSpot.rotation, droppable: true);
            var hatchSfx = AddSfx(hatchDoor.gameObject, SfxEmitter.Sound.HatchOpen, 1f);
            UnityEventTools.AddVoidPersistentListener(hatchDoor.OnOpened, hammer.Drop);

            var trigger = new GameObject("Room1EncounterTrigger", typeof(BoxCollider));
            trigger.transform.SetParent(parent, false);
            trigger.transform.position = new Vector3(-20f, 2f, 15f);
            var box = trigger.GetComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(14f, 4f, 16f);   // x -27..-13: the player is well inside before the door seals
            var alarm = AddSfx(trigger, SfxEmitter.Sound.Alarm, 0.7f, spatial: false);
            var encounter = trigger.AddComponent<RoomEncounter>();
            SetFields(encounter, so =>
            {
                so.FindProperty("spawner").objectReferenceValue = spawner;
                so.FindProperty("sealedDoor").objectReferenceValue = room1Door;
                so.FindProperty("alarm").objectReferenceValue = alarm;
                SetObjectArray(so.FindProperty("lockdownObjects"), new Object[] { lockdown.gameObject });
            });

            UnityEventTools.AddVoidPersistentListener(encounter.OnCleared, button.Enable);
            UnityEventTools.AddVoidPersistentListener(button.OnPressed, hatchDoor.Open);
            UnityEventTools.AddVoidPersistentListener(button.OnPressed, hatchSfx.Play);
            UnityEventTools.AddVoidPersistentListener(button.OnPressed, encounter.Finish);
        }

        /// <summary>A wall-mounted push button with a status lamp and a sign, facing east (into ROOM 1).</summary>
        private static PressButton BuildWallButton(Transform parent, Vector3 wallPoint)
        {
            var root = Group("HatchReleaseButton", parent);
            root.SetPositionAndRotation(wallPoint, Quaternion.Euler(0f, 90f, 0f));
            var dark = Level2AssetBuilder.Lit("M_PanelDark", new Color(0.07f, 0.075f, 0.085f), 0.45f, 0.6f);
            var stripe = Level2AssetBuilder.Lit("M_PanelStripe", ROOM1_COLOR, 0.4f, 0.2f);
            var capMat = Level2AssetBuilder.Lit("M_ButtonCap", new Color(0.85f, 0.1f, 0.06f), 0.6f, 0.1f);
            var lampMat = Level2AssetBuilder.Emissive(Level2AssetBuilder.Lit("M_ButtonLamp", Color.white, 0.6f, 0f), Color.white);

            Block(PrimitiveType.Cube, root, new Vector3(0f, 1.35f, 0.05f), new Vector3(0.6f, 0.8f, 0.1f), dark);
            Block(PrimitiveType.Cube, root, new Vector3(0f, 1.77f, 0.05f), new Vector3(0.62f, 0.05f, 0.11f), stripe);
            Block(PrimitiveType.Cube, root, new Vector3(0f, 0.93f, 0.05f), new Vector3(0.62f, 0.05f, 0.11f), stripe);
            Block(PrimitiveType.Cylinder, root, new Vector3(0f, 1.3f, 0.11f), new Vector3(0.3f, 0.02f, 0.3f), dark, new Vector3(90f, 0f, 0f));
            var cap = Block(PrimitiveType.Cylinder, root, new Vector3(0f, 1.3f, 0.14f), new Vector3(0.22f, 0.035f, 0.22f), capMat, new Vector3(90f, 0f, 0f));
            var lamp = Block(PrimitiveType.Sphere, root, new Vector3(0f, 1.62f, 0.11f), Vector3.one * 0.08f, lampMat);
            var light = CreatePointLight("StatusLight", root, root.TransformPoint(new Vector3(0f, 1.62f, 0.35f)), Color.red, 1.5f, 3f);
            light.shadows = LightShadows.None;

            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1.35f, 0.1f);
            box.size = new Vector3(0.65f, 0.85f, 0.2f);
            var audio = root.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.maxDistance = 15f;

            var button = root.gameObject.AddComponent<PressButton>();
            SetFields(button, so =>
            {
                so.FindProperty("label").stringValue = "Press HATCH RELEASE";
                so.FindProperty("lockedPrompt").stringValue = "Locked: lockdown active";
                so.FindProperty("lockedBanner").stringValue = "LOCKDOWN ACTIVE\n<size=60%>Eliminate the infected crew first</size>";
                so.FindProperty("cap").objectReferenceValue = cap;
                so.FindProperty("pressOffset").vector3Value = new Vector3(0f, 0f, -0.045f);
                so.FindProperty("statusLight").objectReferenceValue = light;
                so.FindProperty("statusRenderer").objectReferenceValue = lamp.GetComponent<Renderer>();
                so.FindProperty("audioSource").objectReferenceValue = audio;
            });
            BuildSign("Sign_HatchRelease", parent, "HATCH RELEASE", root.TransformPoint(new Vector3(0f, 2.1f, 0.03f)), root.forward,
                ROOM1_COLOR, width: 2.0f, height: 0.4f, fontSize: 56f);
            return button;
        }

        /// <summary>
        /// A wall supply hatch (open box with a sliding front panel) facing east. Returns its door and the spot
        /// inside where the droppable hammer waits; the hammer's local +Z (throw direction) points into the room.
        /// </summary>
        private static (Door door, Transform itemSpot) BuildSupplyHatch(Transform parent, Vector3 wallPoint, Material dark, Material stripe)
        {
            var root = Group("SupplyHatch", parent);
            root.SetPositionAndRotation(wallPoint, Quaternion.Euler(0f, 90f, 0f));
            const float W = 1.0f, H = 0.8f, D = 0.45f, Y = 1.55f;
            Block(PrimitiveType.Cube, root, new Vector3(0f, Y, 0.02f), new Vector3(W, H, 0.04f), dark);                     // back
            Block(PrimitiveType.Cube, root, new Vector3(0f, Y + H / 2f, D / 2f), new Vector3(W, 0.05f, D), dark);          // top
            Block(PrimitiveType.Cube, root, new Vector3(0f, Y - H / 2f, D / 2f), new Vector3(W, 0.05f, D), dark);          // bottom
            Block(PrimitiveType.Cube, root, new Vector3(-W / 2f, Y, D / 2f), new Vector3(0.05f, H, D), dark);             // sides
            Block(PrimitiveType.Cube, root, new Vector3(W / 2f, Y, D / 2f), new Vector3(0.05f, H, D), dark);
            Block(PrimitiveType.Cube, root, new Vector3(0f, Y + H / 2f + 0.05f, D), new Vector3(W + 0.06f, 0.06f, 0.06f), stripe);
            var panel = Block(PrimitiveType.Cube, root, new Vector3(0f, Y, D), new Vector3(W - 0.08f, H - 0.06f, 0.04f), stripe);
            var interior = CreatePointLight("InteriorLight", root, root.TransformPoint(new Vector3(0f, Y + 0.25f, 0.2f)), new Color(1f, 0.85f, 0.6f), 0.8f, 1.5f);
            interior.shadows = LightShadows.None;

            var door = root.gameObject.AddComponent<Door>();
            SetFields(door, so =>
            {
                var leaves = so.FindProperty("leaves");
                leaves.arraySize = 1;
                leaves.GetArrayElementAtIndex(0).FindPropertyRelative("transform").objectReferenceValue = panel;
                leaves.GetArrayElementAtIndex(0).FindPropertyRelative("openOffset").vector3Value = new Vector3(0f, -(H - 0.02f), 0f);   // slides down, clear of the sign
                so.FindProperty("duration").floatValue = 0.55f;
            });
            BuildSign("Sign_SupplyHatch", parent, "SUPPLY HATCH", root.TransformPoint(new Vector3(0f, Y + H / 2f + 0.35f, 0.03f)), root.forward,
                ROOM1_COLOR, width: 2.0f, height: 0.4f, fontSize: 56f);

            var spot = Group("ItemSpot", root);
            spot.localPosition = new Vector3(0f, Y - 0.1f, D * 0.5f);
            spot.localRotation = Quaternion.identity;
            return (door, spot);
        }

        /// <summary>A decorative primitive without a collider (walls and floor already block the player).</summary>
        private static Transform Block(PrimitiveType type, Transform parent, Vector3 localPosition, Vector3 localScale, Material material,
            Vector3? localEuler = null)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = type.ToString();
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(localEuler ?? Vector3.zero);
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
        }

        private static SfxEmitter AddSfx(GameObject go, SfxEmitter.Sound sound, float volume, bool spatial = true)
        {
            var audio = go.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = spatial ? 1f : 0f;
            audio.minDistance = 2f;
            audio.maxDistance = 25f;
            var emitter = go.AddComponent<SfxEmitter>();
            SetFields(emitter, so =>
            {
                so.FindProperty("sound").enumValueIndex = (int)sound;
                so.FindProperty("volume").floatValue = volume;
            });
            return emitter;
        }

        /// <summary>ROOM 2: long and high, a pit between the entry ledge (west) and the far ledge (east).</summary>
        private static RoomRect BuildRoom2(Transform parent)
        {
            Place("Corridor_Test_01", parent, new Vector3(32f, 0f, 12f), 0f, name: "Corridor_Room2");
            Place("Light_Corridor_01", parent, new Vector3(35f, 4f, 15f), 90f);

            var shell = Group("Shell", parent);
            BuildFloor(shell, ROOM2, 0f, skip: (ix, iz) => ix != 0 && ix != ROOM2.cellsX - 1);
            BuildFloor(shell, ROOM2, ROOM2_PIT_Y);
            BuildWalls(shell, ROOM2, ROOM2_PIT_Y, WALL_PLAIN);
            BuildWalls(shell, ROOM2, ROOM2_PIT_Y + TIER_HEIGHT, WALL_PLAIN);
            BuildWalls(shell, ROOM2, 0f, WALL, new HashSet<(Side, int)> { (Side.West, 1) });
            BuildWalls(shell, ROOM2, TIER_HEIGHT, WALL_UPPER);
            BuildRoof(shell, ROOM2, 2f * TIER_HEIGHT);
            TameLights(shell.gameObject);

            // Red glow far down in the pit; falling in returns the player to the last checkpoint.
            for (int i = 0; i < 3; i++)
            {
                var glow = CreatePointLight("PitGlow", parent, new Vector3(52f + i * 12f, ROOM2_PIT_Y + 1f, 15f), EMERGENCY_RED, 4f, 14f);
                glow.shadows = LightShadows.None;
            }
            var fall = new GameObject("FallTrigger", typeof(BoxCollider));
            fall.transform.SetParent(parent, false);
            fall.transform.position = new Vector3(ROOM2.Center().x, ROOM2_PIT_Y + 3f, ROOM2.Center().z);
            var box = fall.GetComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(ROOM2.cellsX * SEGMENT, 2f, ROOM2.cellsZ * SEGMENT);
            fall.AddComponent<FallTrigger>();

            var entry = Group("Spawn_Room2Entry", parent);
            entry.SetPositionAndRotation(new Vector3(ROOM2.x0 + 2.5f, 0.1f, 15f), Quaternion.Euler(0f, 90f, 0f));
            AddCheckpoint("Checkpoint_Room2Entry", parent, new Vector3(ROOM2.x0 + 3f, 2f, 15f), new Vector3(5f, 4f, 17f), entry);
            EmergencyLight(parent, new Vector3(ROOM2.x0, 3.1f, 9f), 0f, 10f);
            return ROOM2;
        }

        // ---------- ROOM 2 parkour ----------

        /// <summary>
        /// Platforms across the ROOM 2 pit, easy to hard: short level gaps, then steps up, a rest platform with a
        /// checkpoint, a platform shuttling along the course, a small step and one sliding sideways in front of
        /// the far ledge. Gaps are 1.5-2.5 m (walking jump 3.2 m, sprint jump 4.8 m); every platform is on the
        /// Default layer so FirstPersonController grounds on it. Returns the maintenance bridge (a Door that
        /// raises it out of the pit), opened when the wrench is taken so the way back is safe.
        /// </summary>
        private static Door BuildRoom2Course(Transform parent)
        {
            var metal = Level2AssetBuilder.Lit("M_PlatformMetal", new Color(0.16f, 0.17f, 0.19f), 0.45f, 0.7f);
            var edge = Level2AssetBuilder.Emissive(Level2AssetBuilder.Lit("M_PlatformEdge", ROOM2_COLOR, 0.5f, 0f), ROOM2_COLOR * 2.2f);
            var hazard = Level2AssetBuilder.Lit("M_PanelStripe", ROOM1_COLOR, 0.4f, 0.2f);

            // (centre x, centre z, top y, size x, size z)
            var platforms = new (float x, float z, float top, float sx, float sz)[]
            {
                (48.75f, 15f, 0f, 2.5f, 3f),     // gap 1.5, level
                (53.25f, 15.5f, 0.4f, 2.5f, 2.5f), // gap 2.0, up 0.4
                (57.5f, 14.5f, 0.9f, 2f, 2f),   // gap 2.0, up 0.5
                (63f, 15f, 0.9f, 4f, 6f),       // gap 2.5, level: rest platform with a checkpoint
                (75f, 13f, 0.9f, 2f, 2f),       // reached from the shuttling platform (gap 1.5)
            };
            for (int i = 0; i < platforms.Length; i++)
            {
                var (x, z, top, sx, sz) = platforms[i];
                var p = BuildPlatform($"Platform_{i + 1}", parent, new Vector3(x, top, z), new Vector2(sx, sz), metal, edge, hazard);
                Block(PrimitiveType.Cube, p, new Vector3(0f, (ROOM2_PIT_Y - top) / 2f - 0.5f, 0f),
                    new Vector3(0.7f, top - ROOM2_PIT_Y - 1f, 0.7f), metal);                       // support column into the pit
            }

            // Moving platforms: one shuttles along the course, the last one slides sideways in front of the ledge.
            var shuttle = BuildPlatform("MovingPlatform_1", parent, new Vector3(67.75f, 0.9f, 15f), new Vector2(2.5f, 2.5f), metal, edge, hazard);
            AddMover(shuttle, new Vector3(67.75f, 0.9f, 15f), new Vector3(71.25f, 0.9f, 15f),
                Level2Tuning.SHUTTLE_PLATFORM_TRAVEL, Level2Tuning.SHUTTLE_PLATFORM_PAUSE, 0f);
            var slider = BuildPlatform("MovingPlatform_2", parent, new Vector3(78.75f, 0f, 13f), new Vector2(2.5f, 2.5f), metal, edge, hazard);
            AddMover(slider, new Vector3(78.75f, 0f, 13f), new Vector3(78.75f, 0f, 19f),
                Level2Tuning.SLIDER_PLATFORM_TRAVEL, Level2Tuning.SLIDER_PLATFORM_PAUSE, Level2Tuning.SLIDER_PLATFORM_PHASE);

            foreach (var (x, z) in new[] { (51f, 15f), (60f, 15f), (69.5f, 15f), (78f, 15f) })
            {
                var light = CreatePointLight("CourseLight", parent, new Vector3(x, 5.5f, z), new Color(0.65f, 0.85f, 1f), 3.5f, 9f);
                light.shadows = LightShadows.None;
            }

            var rest = Group("Spawn_Room2Rest", parent);
            rest.SetPositionAndRotation(new Vector3(62.5f, 1f, 15f), Quaternion.Euler(0f, 90f, 0f));
            AddCheckpoint("Checkpoint_Room2Rest", parent, new Vector3(63f, 2.4f, 15f), new Vector3(4f, 3f, 6f), rest);
            var far = Group("Spawn_Room2Far", parent);
            far.SetPositionAndRotation(new Vector3(84f, 0.1f, 15f), Quaternion.Euler(0f, 270f, 0f));
            AddCheckpoint("Checkpoint_Room2Far", parent, new Vector3(85f, 2f, 15f), new Vector3(6f, 4f, 17f), far);

            BuildSign("Sign_Room2Hint", parent, "HOLD SHIFT TO SPRINT", new Vector3(ROOM2.x0 + 3f, 2.8f, ROOM2.Z1 - 0.05f),
                Vector3.back, ROOM2_COLOR, width: 3.2f, height: 0.5f, fontSize: 70f);

            // Maintenance bridge along the north wall, hidden in the pit until the wrench is taken.
            const float BRIDGE_Z = 22f, BRIDGE_DROP = 6f;
            float bridgeStart = ROOM2.x0 + SEGMENT, bridgeEnd = ROOM2.X1 - SEGMENT;
            var bridgeRoot = Group("MaintenanceBridge", parent);
            bridgeRoot.position = new Vector3((bridgeStart + bridgeEnd) / 2f, 0f, BRIDGE_Z);
            var deck = BuildPlatform("Deck", bridgeRoot, bridgeRoot.position, new Vector2(bridgeEnd - bridgeStart, 2.2f), metal, edge, hazard);
            deck.position += Vector3.down * BRIDGE_DROP;
            var bridge = bridgeRoot.gameObject.AddComponent<Door>();
            var bridgeSfx = AddSfx(bridgeRoot.gameObject, SfxEmitter.Sound.HatchOpen, 1f, spatial: false);
            SetFields(bridge, so =>
            {
                var leaves = so.FindProperty("leaves");
                leaves.arraySize = 1;
                leaves.GetArrayElementAtIndex(0).FindPropertyRelative("transform").objectReferenceValue = deck;
                leaves.GetArrayElementAtIndex(0).FindPropertyRelative("openOffset").vector3Value = Vector3.up * BRIDGE_DROP;
                so.FindProperty("duration").floatValue = 3f;
                so.FindProperty("sound").objectReferenceValue = null;
            });
            UnityEventTools.AddVoidPersistentListener(bridge.OnOpened, bridgeSfx.Play);
            return bridge;
        }

        /// <summary>A metal platform whose top is at position.y, with glowing edges and hazard-striped ends.</summary>
        private static Transform BuildPlatform(string name, Transform parent, Vector3 position, Vector2 size, Material metal, Material edge,
            Material hazard)
        {
            const float THICKNESS = 0.5f;
            var root = Group(name, parent);
            root.position = position;
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);       // keeps its BoxCollider: this is the floor
            body.name = "Body";
            body.transform.SetParent(root, false);
            body.transform.localPosition = new Vector3(0f, -THICKNESS / 2f, 0f);
            body.transform.localScale = new Vector3(size.x, THICKNESS, size.y);
            body.GetComponent<Renderer>().sharedMaterial = metal;
            foreach (float side in new[] { -1f, 1f })
            {
                Block(PrimitiveType.Cube, root, new Vector3(0f, -0.04f, side * (size.y / 2f + 0.015f)), new Vector3(size.x, 0.06f, 0.04f), edge);
                Block(PrimitiveType.Cube, root, new Vector3(side * (size.x / 2f + 0.015f), -0.04f, 0f), new Vector3(0.04f, 0.06f, size.y), edge);
                Block(PrimitiveType.Cube, root, new Vector3(side * (size.x / 2f - 0.12f), 0.004f, 0f), new Vector3(0.18f, 0.01f, size.y - 0.1f), hazard);
            }
            return root;
        }

        private static void AddMover(Transform platform, Vector3 a, Vector3 b, float travel, float pause, float phase)
        {
            var mover = platform.gameObject.AddComponent<MovingPlatform>();
            mover.Configure(a, b, travel, pause);
            SetFields(mover, so => so.FindProperty("startPhase").floatValue = phase);
            var glow = CreatePointLight("UnderGlow", platform, platform.position + Vector3.down * 0.8f, ROOM2_COLOR, 2f, 4f);
            glow.shadows = LightShadows.None;
        }

        // ---------- ROOM 3 steam vents ----------

        private const float ROOM3_WEST = 11.2f;    // inner faces of the corridor walls (measured)
        private const float ROOM3_EAST = 18.8f;
        private static readonly Vector3 BACK_TO_ENTRY = Vector3.forward;   // the corridor runs south from the hub

        /// <summary>
        /// Five rows of steam vents down the ROOM 3 corridor, easy to hard: one floor vent you can walk around,
        /// a wall jet to time, three floor vents taking turns, two wall jets in turn and a full-width curtain.
        /// Every vent warns 0.5 s before it fires. Checkpoints at the entry and halfway.
        /// </summary>
        private static List<SteamVent> BuildRoom3Vents(Transform parent)
        {
            var vents = new List<SteamVent>();
            var grateMat = Level2AssetBuilder.Emissive(Level2AssetBuilder.Lit("M_VentGlow", new Color(0.2f, 0.1f, 0.05f), 0.5f, 0.3f),
                new Color(1f, 0.45f, 0.1f) * 0.15f);
            var frameMat = Level2AssetBuilder.Lit("M_PanelDark", new Color(0.07f, 0.075f, 0.085f), 0.45f, 0.6f);

            // Row 1: a single floor vent in the middle; walk around it.
            vents.Add(FloorVent(parent, new Vector3(15f, 0f, -10f), Level2Tuning.VENT_ROW1_IDLE, 0f, grateMat, frameMat));
            // Row 2: a jet across the corridor from the west wall.
            vents.Add(WallVent(parent, new Vector3(ROOM3_WEST, 0f, -16f), Vector3.right, Level2Tuning.VENT_ROW2_IDLE, 0f, grateMat, frameMat));
            // Row 3: three floor vents covering the width, firing in turn.
            for (int i = 0; i < 3; i++)
            {
                vents.Add(FloorVent(parent, new Vector3(12.65f + i * 2.35f, 0f, -22f), Level2Tuning.VENT_ROW3_IDLE, i / 3f, grateMat, frameMat));
            }
            // Row 4: two wall jets from opposite walls, alternating.
            vents.Add(WallVent(parent, new Vector3(ROOM3_WEST, 0f, -27.3f), Vector3.right, Level2Tuning.VENT_ROW4_IDLE, 0f, grateMat, frameMat));
            vents.Add(WallVent(parent, new Vector3(ROOM3_EAST, 0f, -29f), Vector3.left, Level2Tuning.VENT_ROW4_IDLE, 0.5f, grateMat, frameMat));
            // Row 5: a curtain of floor vents firing together; wait for the gap.
            for (int i = 0; i < 3; i++)
            {
                vents.Add(FloorVent(parent, new Vector3(12.65f + i * 2.35f, 0f, -35f), Level2Tuning.VENT_ROW5_IDLE, 0.5f, grateMat, frameMat,
                    burst: Level2Tuning.VENT_ROW5_BURST));
            }

            var entry = Group("Spawn_Room3Entry", parent);
            entry.SetPositionAndRotation(new Vector3(15f, 0.1f, -4.5f), Quaternion.Euler(0f, 180f, 0f));
            AddCheckpoint("Checkpoint_Room3Entry", parent, new Vector3(15f, 2f, -5f), new Vector3(7.6f, 4f, 3f), entry);
            var mid = Group("Spawn_Room3Mid", parent);
            mid.SetPositionAndRotation(new Vector3(15f, 0.1f, -24.6f), Quaternion.Euler(0f, 180f, 0f));
            AddCheckpoint("Checkpoint_Room3Mid", parent, new Vector3(15f, 2f, -24.6f), new Vector3(7.6f, 4f, 1.6f), mid);

            BuildSign("Sign_Room3Hint", parent, "STEAM VENTS: CROSS WHEN DARK", new Vector3(15f, 3.3f, -6.5f), Vector3.forward,
                ROOM3_COLOR, width: 4.2f, height: 0.55f, fontSize: 70f);
            return vents;
        }

        private static SteamVent FloorVent(Transform parent, Vector3 position, float idle, float phase, Material grateMat, Material frameMat,
            float burst = Level2Tuning.STEAM_BURST)
        {
            var root = Group("FloorVent", parent);
            root.position = position;
            Block(PrimitiveType.Cube, root, new Vector3(0f, 0.012f, 0f), new Vector3(1.6f, 0.02f, 1.6f), frameMat);
            var grate = Block(PrimitiveType.Cube, root, new Vector3(0f, 0.024f, 0f), new Vector3(1.3f, 0.01f, 1.3f), grateMat);
            for (int i = -2; i <= 2; i++)
            {
                Block(PrimitiveType.Cube, root, new Vector3(i * 0.26f, 0.032f, 0f), new Vector3(0.06f, 0.01f, 1.3f), frameMat);   // grate bars
            }
            var vent = AddVent(root, Vector3.up, new Vector3(0f, 1.6f, 0f), new Vector3(2.4f, 3.2f, 1.8f), grate,
                BACK_TO_ENTRY * Level2Tuning.FLOOR_VENT_PUSH + Vector3.up * 3f, idle, phase, burst, jetSpeed: new Vector2(7f, 10f), jetRadius: 0.55f);
            return vent;
        }

        private static SteamVent WallVent(Transform parent, Vector3 wallPoint, Vector3 direction, float idle, float phase, Material grateMat,
            Material frameMat)
        {
            var root = Group("WallVent", parent);
            root.SetPositionAndRotation(wallPoint + Vector3.up * 1f, Quaternion.LookRotation(direction));
            Block(PrimitiveType.Cube, root, new Vector3(0f, 0f, 0.05f), new Vector3(1.5f, 1.2f, 0.1f), frameMat);
            var grate = Block(PrimitiveType.Cube, root, new Vector3(0f, 0f, 0.11f), new Vector3(1.2f, 0.9f, 0.02f), grateMat);
            for (int i = -2; i <= 2; i++)
            {
                Block(PrimitiveType.Cube, root, new Vector3(0f, i * 0.18f, 0.13f), new Vector3(1.2f, 0.05f, 0.02f), frameMat);
            }
            float width = ROOM3_EAST - ROOM3_WEST;
            var vent = AddVent(root, Vector3.forward, new Vector3(0f, 0f, width / 2f), new Vector3(1.5f, 1.6f, width), grate,
                direction * Level2Tuning.WALL_JET_PUSH + BACK_TO_ENTRY * 3f + Vector3.up * 1.5f, idle, phase, Level2Tuning.STEAM_BURST, jetSpeed: new Vector2(11f, 14f), jetRadius: 0.4f);
            return vent;
        }

        /// <summary>Burst volume, steam and wisp particles, warning light and sound on a vent root.</summary>
        private static SteamVent AddVent(Transform root, Vector3 localJet, Vector3 volumeCenter, Vector3 volumeSize, Transform grate,
            Vector3 knockback, float idle, float phase, float burst, Vector2 jetSpeed, float jetRadius)
        {
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = volumeCenter;
            box.size = volumeSize;

            var smoke = MalfunctionBuilder.SmokeMaterial();
            var steam = MalfunctionBuilder.CreateParticleSystem("Steam", root, smoke);
            steam.transform.localPosition = localJet * 0.1f;
            steam.transform.localRotation = Quaternion.LookRotation(localJet);
            var main = steam.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(jetSpeed.x, jetSpeed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(1f, 1f, 1f, 0.8f);
            main.maxParticles = 600;
            main.gravityModifier = -0.05f;
            var emission = steam.emission;
            emission.rateOverTime = 240f;
            var shape = steam.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 7f;
            shape.radius = jetRadius;
            var size = steam.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 3.2f));
            var fade = steam.colorOverLifetime;
            fade.enabled = true;
            fade.color = MalfunctionBuilder.FadeOut(Color.white, Color.white);
            var drag = steam.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 2.5f;
            drag.dampen = 0.12f;

            var wisps = MalfunctionBuilder.CreateParticleSystem("Wisps", root, smoke);
            wisps.transform.localPosition = localJet * 0.1f;
            wisps.transform.localRotation = Quaternion.LookRotation(localJet);
            var wm = wisps.main;
            wm.playOnAwake = false;
            wm.loop = true;
            wm.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1f);
            wm.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            wm.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
            wm.startColor = new Color(0.9f, 0.9f, 0.95f, 0.35f);
            wm.maxParticles = 60;
            var we = wisps.emission;
            we.rateOverTime = 30f;
            var ws = wisps.shape;
            ws.shapeType = ParticleSystemShapeType.Cone;
            ws.angle = 20f;
            ws.radius = jetRadius;
            var wf = wisps.colorOverLifetime;
            wf.enabled = true;
            wf.color = MalfunctionBuilder.FadeOut(Color.white, Color.white);

            var light = CreatePointLight("WarningLight", root, root.TransformPoint(localJet * 0.5f), new Color(1f, 0.45f, 0.1f), 0f, 4.5f);
            light.shadows = LightShadows.None;
            var audio = root.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.minDistance = 2f;
            audio.maxDistance = 22f;

            var vent = root.gameObject.AddComponent<SteamVent>();
            SetFields(vent, so =>
            {
                so.FindProperty("idleTime").floatValue = idle;
                so.FindProperty("warningTime").floatValue = Level2Tuning.STEAM_WARNING;
                so.FindProperty("burstTime").floatValue = burst;
                so.FindProperty("phase").floatValue = phase;
                so.FindProperty("damage").floatValue = Level2Tuning.STEAM_DAMAGE;
                so.FindProperty("knockback").vector3Value = knockback;
                so.FindProperty("steam").objectReferenceValue = steam;
                so.FindProperty("wisps").objectReferenceValue = wisps;
                so.FindProperty("warningLight").objectReferenceValue = light;
                so.FindProperty("grate").objectReferenceValue = grate.GetComponent<Renderer>();
                so.FindProperty("audioSource").objectReferenceValue = audio;
            });
            return vent;
        }

        /// <summary>ROOM 3: a long corridor running south from the hub. Returns the fuel cell position.</summary>
        private static Vector3 BuildRoom3(Transform parent)
        {
            for (int i = 0; i < ROOM3_SEGMENTS; i++)
            {
                float zEnd = -2f - i * SEGMENT;
                // At yaw 90 the corridor spans x 0..6 and z -6..0 from its pivot.
                var segment = Place("Corridor_Test_01", parent, new Vector3(12f, 0f, zEnd), 90f, name: $"Corridor_{i + 1}");
                TameLights(segment);
                Place("Light_Corridor_01", parent, new Vector3(15f, 4f, zEnd - 3f), 0f);
            }
            float endZ = -2f - ROOM3_SEGMENTS * SEGMENT;
            Place(WALL, parent, new Vector3(18f, 0f, endZ), 270f, name: "EndWall");
            TameLights(parent.gameObject);
            return new Vector3(15f, PICKUP_HOVER_Y, endZ + 3f);
        }

        private static void BuildArrival(Transform parent)
        {
            Place("Corridor_Test_01", parent, new Vector3(24f, 0f, -2f), 90f, name: "ArrivalVestibule");
            Place(WALL, parent, new Vector3(30f, 0f, -8f), 270f, name: "EndWall");
            TameLights(parent.gameObject);
        }

        // ---------- Shuttle ----------

        /// <summary>Boarding corridor and cockpit; returns the trigger that ends the level and the cockpit lights.</summary>
        private static PlayerTrigger BuildCockpit(Transform parent, out List<GameObject> lights)
        {
            // At yaw 270 the corridor spans x -6..0 and z 0..6 from its pivot.
            Place("Corridor_Test_02", parent, new Vector3(18f, 0f, 32f), 270f, name: "BoardingCorridor");
            var openings = new[] { (Side.South, 1), (Side.North, 0), (Side.North, 1), (Side.North, 2) };
            BuildRoom("Cockpit", parent, COCKPIT, 0f, new[] { WALL }, openings);

            var glass = AssetDatabase.LoadAssetAtPath<Material>(Level2AssetBuilder.ART_ROOT + "/Materials/M_Windshield.mat")
                        ?? CreateGlassMaterial();
            var shield = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shield.name = "Windshield";
            shield.transform.SetParent(parent, false);
            shield.transform.position = new Vector3(COCKPIT.Center().x, 2.3f, COCKPIT.Z1 + 0.05f);
            shield.transform.localScale = new Vector3(COCKPIT.cellsX * SEGMENT, 4.6f, 0.08f);
            shield.GetComponent<Renderer>().sharedMaterial = glass;
            BuildCockpitProps(parent);

            lights = new List<GameObject>();
            for (int i = 0; i < 3; i++)
            {
                var l = CreatePointLight("CockpitLight", parent, new Vector3(9f + i * 6f, 3.6f, 46f), new Color(0.6f, 0.8f, 1f), 2.5f, 8f);
                l.shadows = LightShadows.None;
                l.gameObject.SetActive(false);
                lights.Add(l.gameObject);
            }
            TameLights(parent.gameObject);

            var triggerGo = new GameObject("CockpitTrigger", typeof(BoxCollider));
            triggerGo.transform.SetParent(parent, false);
            triggerGo.transform.position = new Vector3(COCKPIT.Center().x, 1.5f, COCKPIT.z0 + 4f);
            var box = triggerGo.GetComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(COCKPIT.cellsX * SEGMENT, 3f, 3f);
            return triggerGo.AddComponent<PlayerTrigger>();
        }

        private static readonly Vector3 PILOT_SEAT = new Vector3(13.6f, 0f, 48.6f);

        /// <summary>Pilot and co-pilot seats, the curved flight console under the windshield and two side consoles.</summary>
        private static void BuildCockpitProps(Transform parent)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(Level2AssetBuilder.LoadModel("SM_CockpitProps"), parent);
            model.name = "CockpitProps";
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var props = model.transform;
            Transform Part(string name) => props.Find(name) ?? throw new System.InvalidOperationException($"SM_CockpitProps has no '{name}'.");
            Part("Console_Main").position = new Vector3(COCKPIT.Center().x, 0f, 50.5f);
            Part("PilotSeat").position = PILOT_SEAT;
            Part("CopilotSeat").position = new Vector3(COCKPIT.Center().x * 2f - PILOT_SEAT.x, 0f, PILOT_SEAT.z);
            Object.DestroyImmediate(Part("Yoke").gameObject);
            var side = Part("Console_Side");
            side.SetPositionAndRotation(new Vector3(COCKPIT.x0 + 3f, 0f, 47.5f), Quaternion.Euler(0f, 180f, 0f));   // screens face the centre
            var other = Object.Instantiate(side.gameObject, props).transform;
            other.name = "Console_Side_R";
            other.SetPositionAndRotation(new Vector3(COCKPIT.X1 - 3f, 0f, 47.5f), Quaternion.identity);
            foreach (var r in props.GetComponentsInChildren<Renderer>()) r.gameObject.AddComponent<MeshCollider>();
            var glow = CreatePointLight("ConsoleGlow", parent, new Vector3(COCKPIT.Center().x, 1.6f, 50.2f), new Color(0.3f, 0.75f, 1f), 1.2f, 5f);
            glow.shadows = LightShadows.None;
        }

        private static Material CreateGlassMaterial()
        {
            var material = Level2AssetBuilder.Lit("M_Windshield", new Color(0.55f, 0.75f, 0.9f, 0.12f), 0.95f, 0f);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            return ValidateLitMaterial(material);
        }

        /// <summary>The hall in front of the cockpit windshield, closed by the hangar doors at its far end.</summary>
        private static Door BuildLaunchBay(Transform parent)
        {
            var shell = Group("Shell", parent);
            const float BAY_FLOOR = -4f;
            BuildFloor(shell, LAUNCH_BAY, BAY_FLOOR);
            var noSouth = new HashSet<(Side, int)>(Enumerable.Range(0, LAUNCH_BAY.cellsX).Select(c => (Side.South, c)));
            var doorCells = new HashSet<(Side, int)>(noSouth.Concat(new[] { (Side.North, 2), (Side.North, 3), (Side.North, 4) }));
            for (int tier = 0; tier < 4; tier++)
            {
                BuildWalls(shell, LAUNCH_BAY, BAY_FLOOR + tier * TIER_HEIGHT, tier == 0 ? WALL : WALL_PLAIN,
                    tier < 3 ? doorCells : noSouth, corners: false);
            }
            BuildRoof(shell, LAUNCH_BAY, BAY_FLOOR + 4f * TIER_HEIGHT);
            TameLights(shell.gameObject);

            // Hangar doors: two kit door leaves scaled up to fill the 18 x 12 m opening.
            var doorRoot = Group("HangarDoors", parent);
            float doorZ = LAUNCH_BAY.Z1 + 0.5f;
            var scale = new Vector3(9.6f / 4.75f, 12f / 3.94f, 2f);
            var left = Place("Door_Left_01", doorRoot, new Vector3(15f, BAY_FLOOR, doorZ - 0.5f), 0f, scale, "Leaf_Left");
            var right = Place("Door_Right_01", doorRoot, new Vector3(15f, BAY_FLOOR, doorZ - 0.5f), 0f, scale, "Leaf_Right");
            var door = doorRoot.gameObject.AddComponent<Door>();
            SetFields(door, so =>
            {
                so.FindProperty("duration").floatValue = 4f;
                var leaves = so.FindProperty("leaves");
                leaves.arraySize = 2;
                leaves.GetArrayElementAtIndex(0).FindPropertyRelative("transform").objectReferenceValue = left.transform;
                leaves.GetArrayElementAtIndex(0).FindPropertyRelative("openOffset").vector3Value = new Vector3(-10f, 0f, 0f);
                leaves.GetArrayElementAtIndex(1).FindPropertyRelative("transform").objectReferenceValue = right.transform;
                leaves.GetArrayElementAtIndex(1).FindPropertyRelative("openOffset").vector3Value = new Vector3(10f, 0f, 0f);
            });
            for (int i = 0; i < 4; i++)
            {
                var hazard = CreatePointLight("HazardLight", parent, new Vector3(4f + i * 7.3f, 6f, LAUNCH_BAY.Z1 - 2f), EMERGENCY_RED, 3f, 10f);
                hazard.shadows = LightShadows.None;
                hazard.gameObject.AddComponent<FlickeringLight>();
            }
            return door;
        }

        // ---------- Launch cinematic ----------

        private const string TIMELINE_PATH = "Assets/Starfall/Cinematics/LaunchCinematic.playable";
        private const string SHAKE_NOISE = "Packages/com.unity.cinemachine/Presets/Noise/6D Shake.asset";
        private const string HANDHELD_NOISE = "Packages/com.unity.cinemachine/Presets/Noise/Handheld_normal_mild.asset";
        private const float BAY_FLOOR_Y = -4f;
        private static readonly Vector3 SHUTTLE_REST = new Vector3(15f, BAY_FLOOR_Y, 62f);
        private static readonly Vector3 SHUTTLE_DESTINATION = new Vector3(2600f, -1500f, 3000f);   // away from the ringed backdrop planet
        private const float EARTH_RADIUS = 1400f;

        /// <summary>
        /// The ending: cinematic cameras, the shuttle that flies out, the destination planet, the overlay UI and
        /// the Timeline (camera shots + sound) driven by LaunchCinematic. Shots: glide to the pilot seat (0-5.4 s,
        /// blending from the player camera), shaking pilot view while the doors open (4.4-7), exterior launch
        /// (7-10.5), chase into space towards the planet (10.5-18).
        /// </summary>
        private static LaunchCinematic BuildLaunchCinematic(Transform parent, GameObject hud, Door hangarDoors, Camera mainCamera)
        {
            // Shuttle and its effects (hidden until lift-off).
            var shuttle = Group("LaunchShuttle", parent);
            shuttle.position = SHUTTLE_REST;
            var model = (GameObject)PrefabUtility.InstantiatePrefab(Level2AssetBuilder.LoadModel("SM_Shuttle"), shuttle);
            model.transform.localPosition = Vector3.zero;
            foreach (var r in model.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var flames = BuildEngineFlames(shuttle);
            var streaks = BuildStarStreaks(shuttle);

            var sunGo = new GameObject("CinematicSun", typeof(Light));
            sunGo.transform.SetParent(parent, false);
            sunGo.transform.rotation = Quaternion.LookRotation(new Vector3(-0.6f, -0.5f, -1f));   // from the front: lights the hull facing the exterior camera
            var sun = sunGo.GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.88f);
            sun.intensity = 1.6f;
            sun.shadows = LightShadows.None;
            sun.cullingMask = 1;   // Default layer: the shuttle and the station hull, not the interiors' other layers

            BuildEarth(parent);

            // Cinemachine cameras (inactive until the cinematic starts, so they never steal the player view).
            var rig = Group("CinematicCameras", parent);
            var eye = PILOT_SEAT + new Vector3(0f, 1.75f, 0.25f);   // above the headrest, so the glide does not pass through it
            var pilot = CinematicCamera("Cam_PilotSeat", rig, eye, Quaternion.Euler(7f, 0f, 0f), 62f, 200f);
            var pilotShake = CinematicCamera("Cam_PilotShake", rig, eye, Quaternion.Euler(7f, 0f, 0f), 62f, 200f);
            AddNoise(pilotShake, SHAKE_NOISE, 0.35f, 0.8f);
            var exterior = CinematicCamera("Cam_HangarExterior", rig, new Vector3(26f, 2.5f, 110f), Quaternion.LookRotation(Vector3.back), 42f, 15000f);
            exterior.Target.TrackingTarget = shuttle;
            var aim = exterior.gameObject.AddComponent<CinemachineRotationComposer>();
            aim.TargetOffset = new Vector3(0f, 2f, 0f);
            aim.Damping = new Vector2(0.25f, 0.25f);
            AddNoise(exterior, HANDHELD_NOISE, 1f, 1f);
            var chase = CinematicCamera("Cam_Chase", rig, SHUTTLE_REST + new Vector3(0f, 5f, -16f), Quaternion.identity, 60f, 15000f);
            chase.Target.TrackingTarget = shuttle;
            var follow = chase.gameObject.AddComponent<CinemachineFollow>();
            follow.FollowOffset = new Vector3(2.5f, 4.2f, -15f);
            follow.TrackerSettings.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.LockToTargetWithWorldUp;
            follow.TrackerSettings.PositionDamping = new Vector3(0.4f, 0.4f, 0.15f);
            var lookAt = chase.gameObject.AddComponent<CinemachineRotationComposer>();
            lookAt.TargetOffset = new Vector3(0f, 4f, 0f);   // shuttle in the lower half, the planet above it
            lookAt.Damping = new Vector2(0.3f, 0.3f);
            AddNoise(chase, SHAKE_NOISE, 0.12f, 0.6f);

            // Director + Timeline.
            var directorGo = new GameObject("Director", typeof(PlayableDirector), typeof(AudioSource));
            directorGo.transform.SetParent(parent, false);
            var director = directorGo.GetComponent<PlayableDirector>();
            var audio = directorGo.GetComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;
            var timeline = CreateTimeline(director, mainCamera.GetComponent<CinemachineBrain>(), audio, pilot, pilotShake, exterior, chase);
            director.playableAsset = timeline;
            director.playOnAwake = false;
            director.extrapolationMode = DirectorWrapMode.Hold;

            var overlay = BuildCinematicOverlay(parent);
            var cinematic = parent.gameObject.AddComponent<LaunchCinematic>();
            SetFields(cinematic, so =>
            {
                so.FindProperty("director").objectReferenceValue = director;
                so.FindProperty("overlay").objectReferenceValue = overlay;
                so.FindProperty("cameraRig").objectReferenceValue = rig.gameObject;
                so.FindProperty("hangarDoors").objectReferenceValue = hangarDoors;
                so.FindProperty("shuttle").objectReferenceValue = shuttle;
                so.FindProperty("engineFlames").objectReferenceValue = flames;
                so.FindProperty("starStreaks").objectReferenceValue = streaks;
                so.FindProperty("exteriorLight").objectReferenceValue = sunGo;
                so.FindProperty("hud").objectReferenceValue = hud;
                so.FindProperty("endScene").stringValue = END_SCENE;
                so.FindProperty("restPosition").vector3Value = SHUTTLE_REST;
                so.FindProperty("destination").vector3Value = SHUTTLE_DESTINATION;
            });
            rig.gameObject.SetActive(false);
            return cinematic;
        }

        private static CinemachineCamera CinematicCamera(string name, Transform parent, Vector3 position, Quaternion rotation, float fov, float far)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            var cam = go.AddComponent<CinemachineCamera>();
            var lens = LensSettings.Default;
            lens.FieldOfView = fov;
            lens.NearClipPlane = 0.1f;
            lens.FarClipPlane = far;
            cam.Lens = lens;
            // Below the player camera: only the Timeline puts these live, so the first shot blends from the player view.
            cam.Priority = new PrioritySettings { Enabled = true, Value = -100 };
            return cam;
        }

        private static void AddNoise(CinemachineCamera cam, string profilePath, float amplitude, float frequency)
        {
            var profile = AssetDatabase.LoadAssetAtPath<NoiseSettings>(profilePath);
            if (profile == null) throw new System.IO.FileNotFoundException($"Cinemachine noise profile missing: {profilePath}");
            var noise = cam.gameObject.AddComponent<CinemachineBasicMultiChannelPerlin>();
            noise.NoiseProfile = profile;
            noise.AmplitudeGain = amplitude;
            noise.FrequencyGain = frequency;
        }

        private static TimelineAsset CreateTimeline(PlayableDirector director, CinemachineBrain brain, AudioSource audio,
            CinemachineCamera pilot, CinemachineCamera pilotShake, CinemachineCamera exterior, CinemachineCamera chase)
        {
            if (brain == null) throw new System.InvalidOperationException("The main camera has no CinemachineBrain.");
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(TIMELINE_PATH));
            AssetDatabase.DeleteAsset(TIMELINE_PATH);
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            AssetDatabase.CreateAsset(timeline, TIMELINE_PATH);

            var cameras = timeline.CreateTrack<CinemachineTrack>(null, "Cameras");
            director.SetGenericBinding(cameras, brain);
            AddShot(cameras, director, pilot, 0f, 5.4f, easeIn: 2.6f);   // ease-in blends from the player's own camera
            AddShot(cameras, director, pilotShake, 4.4f, 2.6f);           // overlap = 1 s blend into the shaking view
            AddShot(cameras, director, exterior, 7f, 3.5f);
            AddShot(cameras, director, chase, 10.5f, 7.5f);

            foreach (var (track, clip, start, volume) in new[]
                     {
                         ("Engine", "EngineSpool", 2.6f, 0.8f), ("Doors", "HangarRumble", 3.5f, 0.9f), ("Launch", "LaunchRoar", 7f, 1f),
                         ("Space", "SpaceRush", 10.3f, 0.8f), ("Sting", "SuccessSting", 13.5f, 0.9f),
                     })
            {
                var audioTrack = timeline.CreateTrack<AudioTrack>(null, "SFX " + track);
                director.SetGenericBinding(audioTrack, audio);
                var timelineClip = audioTrack.CreateClip(Level2AssetBuilder.LoadCinematicClip(clip));
                timelineClip.start = start;
                var clipSettings = new SerializedObject(timelineClip.asset);
                var volumeProperty = clipSettings.FindProperty("m_ClipProperties.volume");
                if (volumeProperty == null) throw new System.InvalidOperationException("AudioPlayableAsset volume field not found.");
                volumeProperty.floatValue = volume;
                clipSettings.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(timeline);
            AssetDatabase.SaveAssets();
            return timeline;
        }

        private static void AddShot(CinemachineTrack track, PlayableDirector director, CinemachineCamera cam, float start, float duration,
            float easeIn = 0f)
        {
            var clip = track.CreateClip<CinemachineShot>();
            clip.displayName = cam.name;
            clip.start = start;
            clip.duration = duration;
            clip.easeInDuration = easeIn;
            var shot = (CinemachineShot)clip.asset;
            shot.VirtualCamera.exposedName = "Shot_" + cam.name;   // stable names keep the Timeline asset diff-free between rebuilds
            director.SetReferenceValue(shot.VirtualCamera.exposedName, cam);
        }

        /// <summary>Exhaust plumes and lights at the three nozzles (Blender layout mapped to Unity axes).</summary>
        private static GameObject BuildEngineFlames(Transform shuttle)
        {
            var root = Group("EngineFlames", shuttle);
            var exhaust = MalfunctionBuilder.AdditiveMaterial("M_EngineExhaust", new Color(1f, 2.4f, 4f, 1f), "Smoke.png");
            foreach (var (nozzle, size) in new[]
                     {
                         (new Vector3(-2.15f, 2.05f, -6.2f), 1f), (new Vector3(2.15f, 2.05f, -6.2f), 1f), (new Vector3(0f, 2.25f, -7.5f), 1.25f),
                     })
            {
                var ps = MalfunctionBuilder.CreateParticleSystem("Exhaust", root, exhaust);
                ps.transform.localPosition = nozzle;
                ps.transform.localRotation = Quaternion.LookRotation(Vector3.back);
                var main = ps.main;
                main.loop = true;
                main.playOnAwake = true;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.3f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(14f, 20f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.8f * size, 1.2f * size);
                main.startColor = new Color(0.6f, 0.9f, 1f, 1f);
                main.maxParticles = 300;
                var emission = ps.emission;
                emission.rateOverTime = 160f;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 4f;
                shape.radius = 0.3f * size;
                var sizeOverLife = ps.sizeOverLifetime;
                sizeOverLife.enabled = true;
                sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.1f));
                var light = CreatePointLight("NozzleLight", root, root.TransformPoint(nozzle + Vector3.back * 1.2f), Level2AssetBuilder.ENGINE_CYAN, 6f, 10f);
                light.shadows = LightShadows.None;
            }
            root.gameObject.SetActive(false);
            return root.gameObject;
        }

        /// <summary>Stars streaking past: stretched particles flying backwards around the shuttle.</summary>
        private static GameObject BuildStarStreaks(Transform shuttle)
        {
            var ps = MalfunctionBuilder.CreateParticleSystem("StarStreaks", shuttle,
                MalfunctionBuilder.AdditiveMaterial("M_StarStreak", new Color(2f, 2.3f, 3f, 1f), "Smoke.png"));
            ps.transform.localPosition = new Vector3(0f, 2f, 140f);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = 0.45f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            main.startColor = new Color(0.85f, 0.92f, 1f, 1f);
            main.maxParticles = 1500;
            var emission = ps.emission;
            emission.rateOverTime = 900f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(110f, 70f, 2f);
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(0f);
            velocity.y = new ParticleSystem.MinMaxCurve(0f);
            velocity.z = new ParticleSystem.MinMaxCurve(-480f);
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.05f;
            renderer.lengthScale = 2f;
            ps.gameObject.SetActive(false);
            return ps.gameObject;
        }

        /// <summary>The destination: an Earth-like planet ahead of the shuttle's route (backdrop layer, lit by the star light).</summary>
        private static void BuildEarth(Transform parent)
        {
            var exit = SHUTTLE_REST + new Vector3(0f, 5.6f, 62f);
            var direction = (SHUTTLE_DESTINATION - exit).normalized;
            var earth = (GameObject)PrefabUtility.InstantiatePrefab(Level2AssetBuilder.LoadModel("SM_Earth"), parent);
            earth.name = "Earth";
            earth.transform.SetPositionAndRotation(exit + direction * 5300f + Vector3.up * 350f, Quaternion.Euler(-15f, 30f, 10f));
            earth.transform.localScale = Vector3.one * EARTH_RADIUS;
            foreach (var r in earth.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            SpaceBackdropBuilder.Spin(earth, 0f, 0.6f, 0f);
            SetLayerRecursive(earth, EnsureLayer(SpaceBackdropBuilder.LAYER_NAME));
        }

        /// <summary>Letterbox bars, skip hint and the MISSION SUCCESS card, drawn under the screen fader.</summary>
        private static CinematicOverlay BuildCinematicOverlay(Transform parent)
        {
            var canvas = UiBuildUtils.CreateCanvas("CinematicOverlay", parent, 900);
            var top = UiBuildUtils.CreateImage("TopBar", canvas.transform, Color.black).rectTransform;
            var bottom = UiBuildUtils.CreateImage("BottomBar", canvas.transform, Color.black).rectTransform;

            var hint = UiBuildUtils.CreateText("SkipHint", canvas.transform, "ESC  SKIP", 26f, new Color(0.8f, 0.85f, 0.9f), TextAlignmentOptions.BottomRight);
            hint.characterSpacing = 6f;
            hint.rectTransform.anchorMin = new Vector2(0.7f, 0.015f);
            hint.rectTransform.anchorMax = new Vector2(0.98f, 0.09f);
            hint.rectTransform.offsetMin = hint.rectTransform.offsetMax = Vector2.zero;
            var hintGroup = hint.gameObject.AddComponent<CanvasGroup>();

            var card = new GameObject("TitleCard", typeof(RectTransform), typeof(CanvasGroup));
            card.transform.SetParent(canvas.transform, false);
            UiBuildUtils.Stretch((RectTransform)card.transform);
            var shade = UiBuildUtils.CreateImage("Shade", card.transform, new Color(0f, 0.01f, 0.03f, 0.45f));
            shade.rectTransform.anchorMin = new Vector2(0f, 0.36f);
            shade.rectTransform.anchorMax = new Vector2(1f, 0.66f);
            shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
            var title = UiBuildUtils.CreateText("Title", card.transform, "MISSION SUCCESS", 120f, new Color(0.75f, 0.95f, 1f), TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.Bold;
            title.characterSpacing = 18f;
            title.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            title.rectTransform.anchorMax = new Vector2(1f, 0.64f);
            title.rectTransform.offsetMin = title.rectTransform.offsetMax = Vector2.zero;
            var line = UiBuildUtils.CreateImage("Rule", card.transform, new Color(0.4f, 0.85f, 1f, 0.8f));
            line.rectTransform.anchorMin = new Vector2(0.36f, 0.493f);
            line.rectTransform.anchorMax = new Vector2(0.64f, 0.496f);
            line.rectTransform.offsetMin = line.rectTransform.offsetMax = Vector2.zero;
            var subtitle = UiBuildUtils.CreateText("Subtitle", card.transform, "Course set for Earth", 46f, new Color(0.85f, 0.9f, 0.95f), TextAlignmentOptions.Center);
            subtitle.characterSpacing = 10f;
            subtitle.rectTransform.anchorMin = new Vector2(0f, 0.39f);
            subtitle.rectTransform.anchorMax = new Vector2(1f, 0.48f);
            subtitle.rectTransform.offsetMin = subtitle.rectTransform.offsetMax = Vector2.zero;
            var cardGroup = card.GetComponent<CanvasGroup>();
            cardGroup.alpha = 0f;
            cardGroup.blocksRaycasts = false;

            var overlay = canvas.gameObject.AddComponent<CinematicOverlay>();
            SetFields(overlay, so =>
            {
                so.FindProperty("topBar").objectReferenceValue = top;
                so.FindProperty("bottomBar").objectReferenceValue = bottom;
                so.FindProperty("skipHint").objectReferenceValue = hintGroup;
                so.FindProperty("titleCard").objectReferenceValue = cardGroup;
                so.FindProperty("titleText").objectReferenceValue = title;
                so.FindProperty("subtitleText").objectReferenceValue = subtitle;
            });
            return overlay;
        }

        // ---------- Helpers ----------

        private static void AddCheckpoint(string name, Transform parent, Vector3 center, Vector3 size, Transform spawn)
        {
            var go = new GameObject(name, typeof(BoxCollider));
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            var box = go.GetComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            var checkpoint = go.AddComponent<Checkpoint>();
            SetFields(checkpoint, so => so.FindProperty("spawnPoint").objectReferenceValue = spawn);
        }

        private static void BakeNavMesh(Transform environment)
        {
            foreach (var door in environment.GetComponentsInChildren<Door>())
            {
                foreach (Transform leaf in door.transform)
                {
                    if (leaf.name.StartsWith("Leaf_")) leaf.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
                }
            }

            var surface = new GameObject("NavMesh").AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();

            AssetDatabase.DeleteAsset(NAVMESH_PATH);
            AssetDatabase.CreateAsset(surface.navMeshData, NAVMESH_PATH);

            var path = new NavMeshPath();
            bool found = NavMesh.SamplePosition(ROOM1.Center(), out var from, 2f, NavMesh.AllAreas)
                         && NavMesh.SamplePosition(ROOM1.Center() + new Vector3(7f, 0f, 0f), out var to, 2f, NavMesh.AllAreas)
                         && NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path)
                         && path.status == NavMeshPathStatus.PathComplete;
            if (!found) throw new System.InvalidOperationException("Level 2 NavMesh: ROOM 1 is not walkable.");
        }
    }
}
