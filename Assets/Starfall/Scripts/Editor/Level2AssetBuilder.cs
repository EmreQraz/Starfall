using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static Starfall.EditorTools.SceneBuildUtils;

namespace Starfall.EditorTools
{
    /// <summary>
    /// Materials and model import settings for the Blender-made Level 2 art (ArtSource/StarfallLevel2.blend):
    /// the shuttle engine in the engine bay. Menu: Starfall > Build Level 2 Assets (also run by the Level 2 builder).
    /// </summary>
    public static class Level2AssetBuilder
    {
        public const string ART_ROOT = "Assets/Starfall/Art/Level2";
        public const string MODELS = ART_ROOT + "/Models/";
        private const string MATERIALS = ART_ROOT + "/Materials/";
        private const string LIT_SHADER = "Universal Render Pipeline/Lit";

        public static readonly Color ENGINE_CYAN = new Color(0.2f, 0.85f, 1f);
        public static readonly Color FAULT_RED = new Color(1f, 0.15f, 0.08f);
        public static readonly Color FUEL_GREEN = new Color(0.35f, 1f, 0.45f);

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
            RemapModelMaterials(MODELS + "SM_ShuttleEngine.fbx", engine);
            AssetDatabase.SaveAssets();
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
