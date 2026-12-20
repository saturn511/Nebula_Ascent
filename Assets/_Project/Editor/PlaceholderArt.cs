using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SpaceAdventure.EditorTools
{
    /// <summary>
    /// Generates all placeholder pixel-art sprites as PNG files (no external art needed).
    /// Each sprite is a small text grid where every character maps to one palette colour.
    /// </summary>
    public static class PlaceholderArt
    {
        public const int PixelsPerUnit = 16;
        public const string ArtFolder = "Assets/_Project/Art/Generated";

        private static Dictionary<char, Color32> palette;

        private static void BuildPalette()
        {
            palette = new Dictionary<char, Color32>();
            palette['w'] = new Color32(242, 246, 255, 255); // white
            palette['l'] = new Color32(184, 200, 226, 255); // light steel
            palette['s'] = new Color32(110, 128, 168, 255); // steel
            palette['e'] = new Color32(58, 72, 108, 255);   // dark steel
            palette['d'] = new Color32(30, 40, 70, 255);    // dark navy
            palette['c'] = new Color32(70, 224, 255, 255);  // cyan
            palette['b'] = new Color32(60, 120, 255, 255);  // blue
            palette['o'] = new Color32(255, 156, 60, 255);  // orange
            palette['y'] = new Color32(255, 224, 100, 255); // yellow
            palette['r'] = new Color32(255, 80, 96, 255);   // red
            palette['p'] = new Color32(160, 95, 235, 255);  // purple
            palette['m'] = new Color32(255, 95, 210, 255);  // magenta
            palette['g'] = new Color32(80, 240, 140, 255);  // green
            palette['a'] = new Color32(138, 143, 156, 255); // asteroid grey
            palette['t'] = new Color32(92, 98, 112, 255);   // asteroid shadow
            palette['n'] = new Color32(255, 150, 200, 255); // pink
            palette['v'] = new Color32(110, 80, 220, 255);  // violet
            palette['k'] = new Color32(10, 14, 28, 255);    // near black
        }

        public static void WriteAll()
        {
            BuildPalette();
            Directory.CreateDirectory(ArtFolder);

            // ---- Player ship / pilot (4 animator states) ----
            WritePng("player_idle_1", new[]
            {
                "................",
                "......wwww......",
                ".....wwwwww.....",
                ".....wccccw.....",
                ".....wcdcdw.....",
                ".....wccccw.....",
                "......wwww......",
                ".....dwwwwd.....",
                "....ddwoowdd....",
                "....dwwwwwwd....",
                "....dwwwwwwd....",
                ".....dwwwwd.....",
                "......dd.dd.....",
                ".....ddd.ddd....",
                "....ddd...ddd..."
            });
            WritePng("player_idle_2", new[]
            {
                "................",
                "......wwww......",
                ".....wwwwww.....",
                ".....wccccw.....",
                ".....wcckcw.....",
                ".....wccccw.....",
                "......wwww......",
                ".....dwwwwd.....",
                "....ddwoowdd....",
                "....dwwwwwwd....",
                "....dwwwwwwd....",
                ".....dwwwwd.....",
                "......dd.dd.....",
                ".....ddd.ddd....",
                "....dd.....dd..."
            });
            WritePng("player_thrust_1", new[]
            {
                "................",
                "......wwww......",
                ".....wwwwww.....",
                ".....wccccw.....",
                ".....wcdcdw.....",
                ".....wccccw.....",
                "......wwww......",
                ".....dwwwwd.....",
                "....ddwoowdd....",
                "....dwwwwwwd....",
                "....dwwwwwwd....",
                ".....dwwwwd.....",
                "......dd.dd.....",
                ".....ddd.ddd....",
                ".....doooood....",
                "......oyyo......",
                ".......yy......."
            });
            WritePng("player_thrust_2", new[]
            {
                "................",
                "......wwww......",
                ".....wwwwww.....",
                ".....wccccw.....",
                ".....wcdcdw.....",
                ".....wccccw.....",
                "......wwww......",
                ".....dwwwwd.....",
                "....ddwoowdd....",
                "....dwwwwwwd....",
                "....dwwwwwwd....",
                ".....dwwwwd.....",
                "......dd.dd.....",
                ".....ddd.ddd....",
                ".....doooood....",
                "......yoooy.....",
                ".......oo......."
            });
            WritePng("player_fall_1", new[]
            {
                "................",
                "......wwww......",
                ".....wwwwww.....",
                "..w..wccccw..w..",
                ".ww..wcdcdw..ww.",
                ".ww..wccccw..ww.",
                "..w...wwww...w..",
                ".....dwwwwd.....",
                "....ddwoowdd....",
                "....dwwwwwwd....",
                "....dwwwwwwd....",
                ".....dwwwwd.....",
                "......dd.dd.....",
                "......dd.dd.....",
                ".....ddd.ddd...."
            });
            WritePng("player_fall_2", new[]
            {
                "................",
                "......wwww......",
                ".....wwwwww.....",
                "..w..wccccw..w..",
                "..ww.wcdcdw.ww..",
                "...w.wccccw.w...",
                ".....dwwwwd.....",
                "....ddwoowdd....",
                "....dwwwwwwd....",
                "....dwwwwwwd....",
                ".....dwwwwd.....",
                "......dd.dd.....",
                "......dd.dd.....",
                ".....ddd.ddd....",
                "....ddd...ddd..."
            });
            WritePng("player_hurt", new[]
            {
                "................",
                "......rrrr......",
                ".....rrrrrr.....",
                ".....ryyyyr.....",
                ".....rykykr.....",
                ".....ryyyyr.....",
                "......rrrr......",
                ".....drrrrd.....",
                "....ddrwwrdd....",
                "....drrrrrrd....",
                "....drrrrrrd....",
                ".....drrrrd.....",
                "......dd.dd.....",
                ".....ddd.ddd....",
                "....ddd...ddd..."
            });

            // ---- Environment / pickups ----
            WritePng("platform", new[]
            {
                "cccccccccccccccc",
                "llllllllllllllll",
                "ssssssssssssssss",
                "sesssseesssssess",
                "sseesssssseessee",
                "sssssseeesssssss",
                "eeesssssssssseee",
                "eeeeeeeeeeeeeeee"
            });
            WritePng("coin", new[]
            {
                "..yyyy..",
                ".yoyyoy.",
                "yoywwyoy",
                "yywwwwyy",
                "yywwwwyy",
                "yoywwyoy",
                ".yoyyoy.",
                "..yyyy.."
            });
            WritePng("beacon", new[]
            {
                ".....cc.....",
                "....cyyc....",
                "...cywwyc...",
                "..cywwwwyc..",
                ".cywwyywwyc.",
                ".cywwyywwyc.",
                "..cywwwwyc..",
                "...cywwyc...",
                "....cyyc....",
                ".....cc.....",
                ".....ss.....",
                ".....ss.....",
                ".....ss.....",
                ".....ss.....",
                "....esse....",
                "...eeeeee..."
            });
            WritePng("star", new[]
            {
                ".w.",
                "www",
                ".w."
            });
            WritePng("explosion", new[]
            {
                "......yyyy......",
                ".....yyyyyy.....",
                "....yyooooyy....",
                "...yyooooooyy...",
                "..yyooowwoooyy..",
                ".yyooowwwwwooyy.",
                "yyyoowwwwwwwoyyy",
                "yyyoowwwwwwwoyyy",
                "yyyoowwwwwwwoyyy",
                ".yyooowwwwwooyy.",
                "..yyooowwoooyy..",
                "...yyooooooyy...",
                "....yyooooyy....",
                ".....yyyyyy.....",
                "......yyyy......"
            });

            // ---- Hazards ----
            WritePng("asteroid", new[]
            {
                "................",
                ".....aaaaaa.....",
                "...aaaaaaaaaa...",
                "..aaaaataaaaaa..",
                "..aaaattaaaaaa..",
                ".aaaaattaaaaata.",
                ".aaaaaaaaaaatta.",
                ".aaataaaaaaaaaa.",
                ".aattaaaataaaaa.",
                "..aaaaaattaaaa..",
                "..aaaaaattaaa...",
                "...aaaaaaaaa....",
                ".....aaaaaa....."
            });
            WritePng("mine", new[]
            {
                "......rr......",
                "..r...rr...r..",
                "..rr..rr..rr..",
                "...rr.oo.rr...",
                "....rooooor...",
                "...oooyyooo...",
                "..rooyyyyoor..",
                "..rooywwyoor..",
                "...oooyyooo...",
                "....rooooor...",
                "...rr.oo.rr...",
                "..rr..rr..rr..",
                "..r...rr...r..",
                "......rr......"
            });
            WritePng("drone", new[]
            {
                "................",
                "..pp........pp..",
                "...ppp.pp.ppp...",
                ".pppppppppppppp.",
                "pppppkkkkkkppppp",
                "..ppkkrrrrkkpp..",
                "..ppkkryyrkkpp..",
                "..ppkkrrrrkkpp..",
                "...ppkkkkkkpp...",
                ".....pp..pp....."
            });
            WritePng("turret", new[]
            {
                "....ssssss....",
                "...ssllllss...",
                "..ssllllllss..",
                "..slrrrrrrls..",
                "..slrryyrrls..",
                "..ssllllllss..",
                "...ssssssss...",
                "....ssssss....",
                "...eesssssee..",
                "..eesssssssee.",
                "..essssssssse.",
                "..essssssssse.",
                "..eeeeeeeeeee.",
                ".............."
            });
            WritePng("bullet", new[]
            {
                "..rr..",
                ".ryyr.",
                "rywwyr",
                "rywwyr",
                ".ryyr.",
                "..rr.."
            });

            // ---- Jetpack designs (light body pixels are tinted per JetpackData.tintColor) ----
            WritePng("jetpack_scout", new[]
            {
                "..wwww....",
                ".wwllww...",
                ".wllllw...",
                ".wllllw...",
                ".wlccclw..",
                ".wllllw...",
                ".wllllw...",
                ".wwllww...",
                "..wwww....",
                "..s..s....",
                "..o..o....",
                ".oo..oo..."
            });
            WritePng("jetpack_comet", new[]
            {
                "..wwww......",
                ".wwllww.....",
                "wwwlllww....",
                "wwllccllww..",
                "wwllllllwww.",
                ".wwllllllww.",
                "..wwllllwww.",
                "...wwwwww...",
                "...s...s....",
                "..soo..os...",
                "..oo...oo...",
                "..o.....o..."
            });
            WritePng("jetpack_void", new[]
            {
                ".....ww.....",
                "....wllw....",
                "...wlccwl...",
                "..wlccccwl..",
                ".wlccwwccwl.",
                ".wlccwwccwl.",
                "..wlccccwl..",
                "...wlccwl...",
                "....wllw....",
                ".....ww.....",
                "....p..p....",
                "...pp..pp..."
            });
        }

        private static void WritePng(string name, string[] rows)
        {
            int height = rows.Length;
            int width = 0;
            for (int i = 0; i < height; i++)
                if (rows[i].Length > width) width = rows[i].Length;

            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            Color32 transparent = new Color32(0, 0, 0, 0);
            for (int y = 0; y < height; y++)
            {
                string row = rows[height - 1 - y]; // Texture2D row 0 is the bottom row
                for (int x = 0; x < width; x++)
                {
                    char symbol = x < row.Length ? row[x] : '.';
                    Color32 color;
                    if (symbol == '.' || !palette.TryGetValue(symbol, out color)) color = transparent;
                    texture.SetPixel(x, y, color);
                }
            }
            texture.Apply();
            File.WriteAllBytes(ArtFolder + "/" + name + ".png", texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
        }

        /// <summary>Refreshes the AssetDatabase and sets pixel-art import settings on every generated PNG.</summary>
        public static void ConfigureImporters()
        {
            AssetDatabase.Refresh();
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { ArtFolder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = PixelsPerUnit;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = 128;

                TextureImporterSettings settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteAlignment = (int)SpriteAlignment.Center;
                settings.spritePixelsPerUnit = PixelsPerUnit;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }
        }

        public static Dictionary<string, Sprite> LoadSprites()
        {
            Dictionary<string, Sprite> result = new Dictionary<string, Sprite>();
            string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { ArtFolder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite != null) result[sprite.name] = sprite;
            }
            return result;
        }
    }
}
