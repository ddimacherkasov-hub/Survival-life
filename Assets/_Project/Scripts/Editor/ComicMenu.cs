using System;
using System.Collections.Generic;
using System.IO;
using SurvivalLife.Core;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Комиксы: Art/Comics/&lt;имя&gt;/layout.json и картинки → Resources/Comics/&lt;имя&gt;.asset. Имя — intro или id локации.
    /// Место надписей и рисунков — в layout.json, сами надписи — ключи comic.* в Loc. Кнопка и скорость в готовом ассете не трогаются.
    /// </summary>
    public static class ComicMenu
    {
        private const string Source = "Assets/_Project/Art/Comics";
        private const string Target = "Assets/_Project/Resources/Comics";

        [Serializable] private class Layout { public List<Screen> screens; }
        [Serializable] private class Screen { public float w, h; public List<Panel> panels; }
        [Serializable] private class Panel { public string image; public float x, y, w, h; public bool flash, shake; public List<Letters> texts; public List<Patch> patches; }
        [Serializable] private class Letters { public string key, kind, language; public float size, angle, x, y, w, h; public bool left, light; }
        [Serializable] private class Patch { public string image, language; public float x, y, w, h; }

        [MenuItem("Survival Life/Comics/Build Comics")]
        public static void BuildComics()
        {
            Directory.CreateDirectory(Target);
            foreach (string folder in AssetDatabase.GetSubFolders(Source))
            {
                Build(folder);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Собрать, если ещё не собраны.</summary>
        public static void EnsureComics()
        {
            foreach (string folder in AssetDatabase.GetSubFolders(Source))
            {
                var comic = AssetDatabase.LoadAssetAtPath<ComicData>(Target + "/" + Path.GetFileName(folder) + ".asset");
                if (comic == null || comic.pages.Count == 0)
                {
                    BuildComics();
                    return;
                }
            }
        }

        private static void Build(string folder)
        {
            string id = Path.GetFileName(folder);
            var layout = JsonUtility.FromJson<Layout>(File.ReadAllText(folder + "/layout.json"));
            var images = new Dictionary<string, Texture2D>();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Import(path);
                images[Path.GetFileNameWithoutExtension(path)] = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }

            string file = Target + "/" + id + ".asset";
            var comic = AssetDatabase.LoadAssetAtPath<ComicData>(file);
            if (comic == null)
            {
                comic = ScriptableObject.CreateInstance<ComicData>();
                AssetDatabase.CreateAsset(comic, file);
                comic.lastButtonKey = id == ComicData.Intro ? "ui.intro.start" : "ui.pause.resume";
            }
            comic.pages.Clear();
            foreach (Screen screen in layout.screens)
            {
                var page = new ComicPage { size = new Vector2(screen.w, screen.h) };
                foreach (Panel p in screen.panels)
                {
                    var panel = new ComicPanel
                    {
                        image = images[p.image], box = new Rect(p.x, p.y, p.w, p.h), flash = p.flash, shake = p.shake,
                    };
                    foreach (Letters t in p.texts)
                    {
                        panel.texts.Add(new ComicText
                        {
                            key = t.key, kind = Kind(t.kind), language = t.language, size = t.size, angle = t.angle, left = t.left,
                            light = t.light, box = new Rect(t.x, t.y, t.w, t.h),
                        });
                    }
                    foreach (Patch c in p.patches)
                    {
                        panel.patches.Add(new ComicPatch { language = c.language, image = images[c.image], box = new Rect(c.x, c.y, c.w, c.h) });
                    }
                    page.panels.Add(panel);
                }
                comic.pages.Add(page);
            }
            EditorUtility.SetDirty(comic);
            Debug.Log($"[Survival Life] Комикс «{id}»: экранов {comic.pages.Count}, картинок {images.Count}.");
        }

        private static ComicTextKind Kind(string kind) => kind switch
        {
            "cap" => ComicTextKind.Caption,
            "shout" => ComicTextKind.Shout,
            "think" => ComicTextKind.Think,
            "note" => ComicTextKind.Note,
            _ => ComicTextKind.Say,
        };

        /// <summary>Картинки показываются почти один к одному: без мипов, сжатие без видимых квадратов.</summary>
        private static void Import(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
            if (!importer.mipmapEnabled && importer.npotScale == TextureImporterNPOTScale.None && android.overridden)
            {
                return;
            }
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.isReadable = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.alphaIsTransparency = path.EndsWith(".png");
            importer.maxTextureSize = 2048;
            Platform(importer, "Standalone", TextureImporterFormat.BC7);
            Platform(importer, "Android", TextureImporterFormat.ASTC_6x6);
            Platform(importer, "iPhone", TextureImporterFormat.ASTC_6x6);
            importer.SaveAndReimport();
        }

        private static void Platform(TextureImporter importer, string name, TextureImporterFormat format)
        {
            TextureImporterPlatformSettings settings = importer.GetPlatformTextureSettings(name);
            settings.overridden = true;
            settings.maxTextureSize = 2048;
            settings.format = format;
            importer.SetPlatformTextureSettings(settings);
        }
    }
}
