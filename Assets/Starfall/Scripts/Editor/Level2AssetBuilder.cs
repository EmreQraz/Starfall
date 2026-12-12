using System.Collections.Generic;
using System.Linq;
using Starfall.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using static Starfall.EditorTools.SceneBuildUtils;

namespace Starfall.EditorTools
{
    /// <summary>
    /// Materials and model import settings for the Blender-made Level 2 art (ArtSource/StarfallLevel2.blend):
    /// the shuttle engine in the engine bay and the jointed infected crew (Infected prefab).
    /// Menu: Starfall > Build Level 2 Assets (also run by the Level 2 builder).
    /// </summary>
    public static class Level2AssetBuilder
    {
        public const string ART_ROOT = "Assets/Starfall/Art/Level2";
        public const string MODELS = ART_ROOT + "/Models/";
        public const string INFECTED_PREFAB_PATH = "Assets/Starfall/Prefabs/Combat/Infected.prefab";
        private const float INFECTED_HEIGHT = 1.8f;
        private const float INFECTED_RADIUS = 0.35f;
        private const string MATERIALS = ART_ROOT + "/Materials/";
        private const string LIT_SHADER = "Universal Render Pipeline/Lit";

        public static readonly Color ENGINE_CYAN = new Color(0.2f, 0.85f, 1f);
        public static readonly Color FAULT_RED = new Color(1f, 0.15f, 0.08f);
        public static readonly Color FUEL_GREEN = new Color(0.35f, 1f, 0.45f);
        public static readonly Color INFECTION_GREEN = new Color(0.45f, 1f, 0.2f);

        [MenuItem("Starfall/Build Level 2 Assets")]
        public static void Build()
        {
            System.IO.Directory.CreateDirectory(MATERIALS);
            var engine = new Dictionary<string, Material>
            {
                ["M_EngineHull"] = Lit("M_EngineHull", new Color(0.58f, 0.6f, 0.64f), 0.5f, 0.35f),
                ["M_EngineDark"] = Lit("M_EngineDark", new Color(0.08f, 0.09f, 0.11f), 0.6f, 0.8f),
                ["M_EngineAccent"] = Lit("M_EngineAccent", new Color(1f, 0.42f, 0.05f), 0.45f, 0.3f),
                ["M_EngineGlow"] = Emissive(Lit("M_EngineGlow", ENGINE_CYAN, 0.6f, 0f), ENGINE_CYAN * 5f),
                ["M_EngineFault"] = Emissive(Lit("M_EngineFault", FAULT_RED, 0.5f, 0f), FAULT_RED * 5f),
                ["M_EngineFuel"] = Emissive(Lit("M_EngineFuel", FUEL_GREEN, 0.7f, 0f), FUEL_GREEN * 4f),
            };
            // Save first: reimporting the models reloads the remapped materials from disk, which would
            // drop unsaved edits such as the _EMISSION keyword.
            AssetDatabase.SaveAssets();
            var infected = new Dictionary<string, Material>
            {
                ["M_InfectedSkin"] = Lit("M_InfectedSkin", new Color(0.36f, 0.4f, 0.33f), 0.35f, 0f),
                ["M_InfectedSuit"] = Lit("M_InfectedSuit", new Color(0.08f, 0.1f, 0.15f), 0.3f, 0.1f),
                ["M_InfectedStripe"] = Lit("M_InfectedStripe", new Color(0.95f, 0.4f, 0.06f), 0.35f, 0f),
                ["M_InfectedGrowth"] = Lit("M_InfectedGrowth", new Color(0.1f, 0.17f, 0.07f), 0.75f, 0f),
                ["M_InfectedGlow"] = Emissive(Lit("M_InfectedGlow", INFECTION_GREEN, 0.5f, 0f), INFECTION_GREEN * 5f),
                ["M_InfectedGear"] = Lit("M_InfectedGear", new Color(0.18f, 0.19f, 0.21f), 0.55f, 0.6f),
            };
            var shuttle = new Dictionary<string, Material>
            {
                ["M_ShuttleHull"] = Lit("M_ShuttleHull", new Color(0.74f, 0.76f, 0.79f), 0.55f, 0.3f),
                ["M_ShuttleDark"] = Lit("M_ShuttleDark", new Color(0.07f, 0.08f, 0.1f), 0.55f, 0.6f),
                ["M_ShuttleStripe"] = Lit("M_ShuttleStripe", new Color(1f, 0.42f, 0.05f), 0.45f, 0.2f),
                ["M_ShuttleGlass"] = Lit("M_ShuttleGlass", new Color(0.04f, 0.1f, 0.17f), 0.95f, 0.3f),
                ["M_ShuttleGlow"] = Emissive(Lit("M_ShuttleGlow", ENGINE_CYAN, 0.5f, 0f), ENGINE_CYAN * 6f),
            };
            var cockpit = new Dictionary<string, Material>
            {
                ["M_CockpitPanel"] = Lit("M_CockpitPanel", new Color(0.09f, 0.1f, 0.12f), 0.5f, 0.5f),
                ["M_CockpitTrim"] = Lit("M_CockpitTrim", new Color(0.42f, 0.44f, 0.47f), 0.55f, 0.6f),
                ["M_CockpitSeat"] = Lit("M_CockpitSeat", new Color(0.17f, 0.12f, 0.09f), 0.2f, 0f),
                ["M_CockpitScreen"] = Emissive(Lit("M_CockpitScreen", ENGINE_CYAN, 0.8f, 0f), ENGINE_CYAN * 1.6f),
                ["M_CockpitButtons"] = Emissive(Lit("M_CockpitButtons", new Color(1f, 0.6f, 0.15f), 0.6f, 0f), new Color(1f, 0.6f, 0.15f) * 2f),
            };
            var earth = new Dictionary<string, Material>
            {
                ["M_Earth"] = Textured(Lit("M_Earth", Color.white, 0.25f, 0f), "T_Earth"),
                ["M_EarthClouds"] = Transparent(Textured(Lit("M_EarthClouds", new Color(1f, 1f, 1f, 0.9f), 0.1f, 0f), "T_EarthClouds")),
            };
            AssetDatabase.SaveAssets();
            RemapModelMaterials(MODELS + "SM_ShuttleEngine.fbx", engine);
            RemapModelMaterials(MODELS + "SM_Shuttle.fbx", shuttle);
            RemapModelMaterials(MODELS + "SM_CockpitProps.fbx", cockpit);
            RemapModelMaterials(MODELS + "SM_Earth.fbx", earth);
            BuildCinematicAudio();
            RemapModelMaterials(MODELS + "SM_Infected.fbx", infected);
            BuildInfectedPrefab();
            AssetDatabase.SaveAssets();
        }

        // ---------- Infected crew ----------

        /// <summary>
        /// Same structure as the Alien prefab (NavMeshAgent, Health, AlienEnemy behaviour) with the infected
        /// model and InfectedAnimator; the numbers come from Level2Tuning.
        /// </summary>
        private static void BuildInfectedPrefab()
        {
            var root = new GameObject("Infected");
            try
            {
                var agent = root.AddComponent<NavMeshAgent>();
                agent.speed = Level2Tuning.INFECTED_SPEED.y;
                agent.acceleration = 8f;
                agent.angularSpeed = 300f;
                agent.radius = INFECTED_RADIUS;
                agent.height = INFECTED_HEIGHT;
                agent.stoppingDistance = 1.5f;   // the reaching arms cover the rest
                agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;

                var capsule = root.AddComponent<CapsuleCollider>();
                capsule.center = new Vector3(0f, INFECTED_HEIGHT / 2f, 0f);
                capsule.height = INFECTED_HEIGHT;
                capsule.radius = INFECTED_RADIUS;

                var health = root.AddComponent<Health>();
                SetFields(health, so => so.FindProperty("maxHealth").floatValue = Level2Tuning.INFECTED_HEALTH);

                var model = (GameObject)PrefabUtility.InstantiatePrefab(LoadModel("SM_Infected"), root.transform);
                model.transform.localPosition = Vector3.zero;
                PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                CombatAssetBuilder.BuildJointHierarchy(model.transform);
                var animator = root.AddComponent<InfectedAnimator>();
                SetFields(animator, so =>
                {
                    foreach (var (field, joint) in new[]
                             {
                                 ("pelvis", "Pelvis"), ("torso", "Torso"), ("head", "Head"), ("jaw", "Jaw"),
                                 ("upperArmL", "UpperArm_L"), ("foreArmL", "ForeArm_L"),
                                 ("upperArmR", "UpperArm_R"), ("foreArmR", "ForeArm_R"),
                                 ("thighL", "Thigh_L"), ("shinL", "Shin_L"), ("thighR", "Thigh_R"), ("shinR", "Shin_R"),
                             })
                    {
                        so.FindProperty(field).objectReferenceValue = CombatAssetBuilder.FindJoint(model.transform, joint);
                    }
                    so.FindProperty("walkSpeed").floatValue = Level2Tuning.INFECTED_SPEED.y;
                });

                var burst = MalfunctionBuilder.CreateParticleSystem("DeathBurst", root.transform,
                    MalfunctionBuilder.AdditiveMaterial("M_InfectedSpores", new Color(2.5f, 3f, 2f, 1f)));
                burst.transform.localPosition = new Vector3(0f, 1.2f, 0f);
                CombatAssetBuilder.ConfigureBurst(burst, INFECTION_GREEN, speed: new Vector2(0.5f, 2f),
                    size: new Vector2(0.04f, 0.1f), gravity: 0.2f);

                var audio = CombatAssetBuilder.CreateAudioSource(root, spatial: true);
                var enemy = root.AddComponent<AlienEnemy>();
                SetFields(enemy, so =>
                {
                    so.FindProperty("animator").objectReferenceValue = animator;
                    so.FindProperty("deathBurst").objectReferenceValue = burst;
                    so.FindProperty("audioSource").objectReferenceValue = audio;
                    so.FindProperty("voice").enumValueIndex = (int)EnemyVoice.Infected;
                    so.FindProperty("attackDamage").floatValue = Level2Tuning.INFECTED_DAMAGE;
                    so.FindProperty("attackRange").floatValue = Level2Tuning.INFECTED_ATTACK_RANGE;
                    so.FindProperty("attackCooldown").floatValue = Level2Tuning.INFECTED_ATTACK_COOLDOWN;
                    so.FindProperty("staggerTime").floatValue = Level2Tuning.INFECTED_STAGGER;
                    so.FindProperty("corpseTime").floatValue = Level2Tuning.INFECTED_CORPSE_TIME;
                    so.FindProperty("speedRange").vector2Value = Level2Tuning.INFECTED_SPEED;
                    so.FindProperty("weaveAmplitude").floatValue = 0.35f;     // a slight drunken sway, no alien zig-zag
                    so.FindProperty("weaveFrequency").floatValue = 0.35f;
                    so.FindProperty("dashMultiplier").floatValue = Level2Tuning.INFECTED_LURCH;
                    so.FindProperty("dashTime").floatValue = 0.7f;
                    so.FindProperty("dashInterval").vector2Value = new Vector2(3.5f, 6.5f);
                });

                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(INFECTED_PREFAB_PATH));
                PrefabUtility.SaveAsPrefabAsset(root, INFECTED_PREFAB_PATH, out bool success);
                if (!success) throw new System.InvalidOperationException($"Failed to save {INFECTED_PREFAB_PATH}");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        public static AlienEnemy LoadInfectedPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(INFECTED_PREFAB_PATH);
            if (prefab == null) throw new System.IO.FileNotFoundException($"Infected prefab missing: {INFECTED_PREFAB_PATH}. Run Build Level 2 Assets.");
            return prefab.GetComponent<AlienEnemy>();
        }

        public static GameObject LoadModel(string name)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(MODELS + name + ".fbx");
            if (model == null) throw new System.IO.FileNotFoundException($"Model missing: {MODELS}{name}.fbx");
            return model;
        }

        public static Material Lit(string name, Color color, float smoothness, float metallic)
        {
            string path = MATERIALS + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                System.IO.Directory.CreateDirectory(MATERIALS);
                material = new Material(Shader.Find(LIT_SHADER));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            return ValidateLitMaterial(material);
        }

        /// <summary>Sets the base map; the texture lives in Art/Level2/Textures (made in Blender).</summary>
        public static Material Textured(Material material, string texture)
        {
            string path = ART_ROOT + "/Textures/" + texture + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new System.IO.FileNotFoundException($"Texture missing: {path}");
            if (importer.wrapModeV != TextureWrapMode.Clamp || importer.maxTextureSize != 2048 || !importer.alphaIsTransparency)
            {
                importer.wrapModeU = TextureWrapMode.Repeat;   // longitude wraps around the sphere, latitude does not
                importer.wrapModeV = TextureWrapMode.Clamp;
                importer.maxTextureSize = 2048;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            return ValidateLitMaterial(material);
        }

        public static Material Transparent(Material material)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            return ValidateLitMaterial(material);
        }

        // ---------- Cinematic audio ----------

        public const string CINEMATIC_AUDIO = "Assets/Starfall/Audio/Cinematic/";

        /// <summary>
        /// Saves the code-generated cinematic sounds as WAV files so the launch Timeline can use them as clips.
        /// Files are rewritten only when the generated audio changed.
        /// </summary>
        private static void BuildCinematicAudio()
        {
            System.IO.Directory.CreateDirectory(CINEMATIC_AUDIO);
            foreach (var clip in new[]
                     {
                         ProceduralSfx.CreateEngineSpool(), ProceduralSfx.CreateHangarRumble(), ProceduralSfx.CreateLaunchRoar(),
                         ProceduralSfx.CreateSpaceRush(), ProceduralSfx.CreateSuccessSting(),
                     })
            {
                string path = CINEMATIC_AUDIO + "SFX_" + clip.name + ".wav";
                var bytes = EncodeWav(clip);
                if (System.IO.File.Exists(path) && System.IO.File.ReadAllBytes(path).SequenceEqual(bytes)) continue;
                System.IO.File.WriteAllBytes(path, bytes);
                AssetDatabase.ImportAsset(path);
            }
        }

        public static AudioClip LoadCinematicClip(string name)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(CINEMATIC_AUDIO + "SFX_" + name + ".wav");
            if (clip == null) throw new System.IO.FileNotFoundException($"Cinematic sound missing: SFX_{name}.wav. Run Build Level 2 Assets.");
            return clip;
        }

        /// <summary>16-bit PCM mono WAV.</summary>
        private static byte[] EncodeWav(AudioClip clip)
        {
            var samples = new float[clip.samples * clip.channels];
            clip.GetData(samples, 0);
            using (var stream = new System.IO.MemoryStream())
            using (var writer = new System.IO.BinaryWriter(stream))
            {
                int dataSize = samples.Length * 2;
                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + dataSize);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)clip.channels);
                writer.Write(clip.frequency);
                writer.Write(clip.frequency * clip.channels * 2);
                writer.Write((short)(clip.channels * 2));
                writer.Write((short)16);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                writer.Write(dataSize);
                foreach (float sample in samples) writer.Write((short)(Mathf.Clamp(sample, -1f, 1f) * short.MaxValue));
                writer.Flush();
                return stream.ToArray();
            }
        }

        public static Material Emissive(Material material, Color emission)
        {
            material.SetColor("_EmissionColor", emission);
            // Not None: URP's validation reads None as "emission is black" and removes _EMISSION.
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return ValidateLitMaterial(material);
        }

        public static void RemapModelMaterials(string path, Dictionary<string, Material> materials)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new System.IO.FileNotFoundException($"Model missing: {path}");
            var current = importer.GetExternalObjectMap();
            bool upToDate = !importer.importCameras && !importer.importLights && !importer.importAnimation
                            && importer.materialImportMode == ModelImporterMaterialImportMode.ImportViaMaterialDescription
                            && materials.All(pair => current.TryGetValue(
                                new AssetImporter.SourceAssetIdentifier(typeof(Material), pair.Key), out var mapped) && mapped == pair.Value);
            // Reimporting marks open scenes that use the model dirty, so only do it when something changed.
            if (upToDate) return;

            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            foreach (var pair in materials)
            {
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), pair.Key), pair.Value);
            }
            importer.SaveAndReimport();
        }
    }
}
