using System.IO;
using UnityEditor;
using UnityEngine;

namespace WorldFoundation.Editor
{
    public static class TerrainLayerSetup
    {
        [MenuItem("World Foundation/Generate Realistic Terrain Layers")]
        public static void GenerateLayers()
        {
            string baseFolder = "Assets/_Project/Art/TerrainTextures";
            string outputFolder = "Assets/_Project/Art/TerrainLayers";

            if (!Directory.Exists(outputFolder))
            {
                Directory.CreateDirectory(outputFolder);
                AssetDatabase.Refresh();
            }

            var configs = new[]
            {
                new { Folder = "Grass001", Name = "Layer_LushGrass", TileSize = 4f, NormalScale = 1.0f },
                new { Folder = "Ground037", Name = "Layer_WildMeadow", TileSize = 6f, NormalScale = 1.0f },
                new { Folder = "Ground109", Name = "Layer_FertileSoil", TileSize = 4f, NormalScale = 1.2f },
                new { Folder = "Rock064", Name = "Layer_MountainRock", TileSize = 8f, NormalScale = 1.5f },
                new { Folder = "Gravel043", Name = "Layer_GravelPath", TileSize = 4f, NormalScale = 1.2f },
                new { Folder = "Ground054", Name = "Layer_RiverSand", TileSize = 5f, NormalScale = 0.8f },
            };

            foreach (var cfg in configs)
            {
                string dir = Path.Combine(baseFolder, cfg.Folder).Replace('\\', '/');
                if (!Directory.Exists(dir)) continue;

                string colorPath = null;
                string normalPath = null;

                foreach (string file in Directory.GetFiles(dir))
                {
                    string f = file.Replace('\\', '/');
                    if (f.EndsWith(".meta")) continue;
                    if (f.Contains("Color")) colorPath = f;
                    else if (f.Contains("NormalGL") || f.Contains("Normal")) normalPath = f;
                }

                if (colorPath == null) continue;

                // Configure Normal Map texture importer
                if (normalPath != null)
                {
                    TextureImporter normImporter = AssetImporter.GetAtPath(normalPath) as TextureImporter;
                    if (normImporter != null && normImporter.textureType != TextureImporterType.NormalMap)
                    {
                        normImporter.textureType = TextureImporterType.NormalMap;
                        normImporter.SaveAndReimport();
                    }
                }

                Texture2D colorTex = AssetDatabase.LoadAssetAtPath<Texture2D>(colorPath);
                Texture2D normalTex = normalPath != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath) : null;

                string layerAssetPath = $"{outputFolder}/{cfg.Name}.terrainlayer";
                TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerAssetPath);
                bool isNew = (layer == null);

                if (isNew)
                {
                    layer = new TerrainLayer();
                }

                layer.diffuseTexture = colorTex;
                layer.normalMapTexture = normalTex;
                layer.tileSize = new Vector2(cfg.TileSize, cfg.TileSize);
                layer.normalScale = cfg.NormalScale;
                layer.smoothness = 0.1f;

                if (isNew)
                {
                    AssetDatabase.CreateAsset(layer, layerAssetPath);
                }
                else
                {
                    EditorUtility.SetDirty(layer);
                }

                Debug.Log($"[TerrainLayerSetup] Configured {cfg.Name} at {layerAssetPath}");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[TerrainLayerSetup] All realistic Terrain Layers generated successfully!");
        }
    }
}
