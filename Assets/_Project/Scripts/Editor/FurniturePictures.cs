using System.IO;
using System.Linq;
using SurvivalLife.Camp;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Survival Life → Models → Furniture Pictures: снимает сверху комнаты Дома и мебель для окна мебели
    /// (<see cref="SurvivalLife.UI.InteriorWindow"/>) и подключает картинки к комплекту комнат. Повторять, когда меняются модели.
    /// </summary>
    public static class FurniturePictures
    {
        private const string Folder = "Assets/_Project/Art/UI/Furniture/";
        private const float Cell = 1.4f; // клетка комнаты в метрах (LivingRooms.cell)
        private const int PixelsPerCell = 192;

        public static Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(Folder + name + ".png");

        [MenuItem("Survival Life/Models/Furniture Pictures")]
        public static void Build()
        {
            string kitPath = AssetDatabase.FindAssets("t:RoomKit").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
            if (kitPath == null)
            {
                Debug.LogWarning("[Survival Life] Нет комплекта комнат (Dress Base Rooms)");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }
            Directory.CreateDirectory(Folder);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var kit = AssetDatabase.LoadAssetAtPath<RoomKit>(kitPath); // после новой сцены: она выгружает то, что загружали до неё
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.6f, 0.58f);
            RenderSettings.fog = false;
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.85f);
            sun.intensity = 1.5f;
            sun.transform.rotation = Quaternion.Euler(62f, -35f, 0f);
            sun.shadows = LightShadows.Soft;

            // Шейдеры — сразу, не в фоне; и первый снимок после новой сцены выходит засвеченным, поэтому первая комната снимается дважды
            bool async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            foreach (RoomKit.Shell shell in kit.ShellsInEditor.Take(1).Concat(kit.ShellsInEditor))
            {
                Vector2 room = new Vector2(shell.grid.x, shell.grid.y) * Cell;
                Shoot(shell.prefab, new Vector3(room.x * 0.5f, 0f, room.y * 0.5f), room + Vector2.one * (2f * RoomKit.PlanMargin), 1.25f);
            }
            foreach (RoomKit.Piece piece in kit.PiecesInEditor)
            {
                FurnitureData data = AssetDatabase.FindAssets("t:FurnitureData").Select(AssetDatabase.GUIDToAssetPath)
                    .Select(AssetDatabase.LoadAssetAtPath<FurnitureData>).First(f => f.id == piece.id);
                foreach (GameObject variant in piece.variants)
                {
                    Shoot(variant, Vector3.zero, new Vector2(data.width, data.height) * Cell, 30f);
                }
            }
            ShaderUtil.allowAsyncCompilation = async;
            kit = AssetDatabase.LoadAssetAtPath<RoomKit>(kitPath);
            kit.ShellsInEditor.ForEach(s => s.plan = Load(s.prefab.name));
            kit.PiecesInEditor.ForEach(p => p.pictures = p.variants.Select(v => Load(v.name)).ToArray());
            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Картинки мебели и комнат сняты: " + Folder);
        }

        // Прозрачность — из двух снимков, на чёрном и на белом: материалы игры альфу не пишут. top — срез сверху: выше него не видно
        private static void Shoot(GameObject prefab, Vector3 centre, Vector2 area, float top)
        {
            var model = (GameObject)Object.Instantiate(prefab);
            var eye = new GameObject("Eye").AddComponent<Camera>();
            eye.transform.SetPositionAndRotation(centre + Vector3.up * top, Quaternion.Euler(90f, 0f, 0f));
            eye.orthographic = true;
            eye.orthographicSize = area.y * 0.5f;
            eye.nearClipPlane = 0.01f;
            eye.farClipPlane = top + 3f;
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            int w = Mathf.RoundToInt(area.x / Cell * PixelsPerCell), h = Mathf.RoundToInt(area.y / Cell * PixelsPerCell);
            model.SetActive(false); // пустой кадр: фон рендер игры тоже подкрашивает
            Color[] emptyDark = Render(eye, w, h, Color.black), emptyLight = Render(eye, w, h, Color.white);
            model.SetActive(true);
            Color[] dark = Render(eye, w, h, Color.black), light = Render(eye, w, h, Color.white);
            for (int i = 0; i < dark.Length; i++)
            {
                float all = Mathf.Max(0.05f, Sum(emptyLight[i]) - Sum(emptyDark[i]));
                float alpha = Mathf.Clamp01(1f - (Sum(light[i]) - Sum(dark[i])) / all);
                Color own = dark[i] - emptyDark[i] * (1f - alpha);
                dark[i] = alpha > 0.03f ? new Color(own.r / alpha, own.g / alpha, own.b / alpha, alpha) : Color.clear;
            }
            var picture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            picture.SetPixels(dark);
            string path = Folder + prefab.name + ".png";
            File.WriteAllBytes(path, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            Object.DestroyImmediate(model);
            Object.DestroyImmediate(eye.gameObject);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = true; // на телефоне комната мельче картинки
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
        }

        private static float Sum(Color c) => c.r + c.g + c.b;

        private static Color[] Render(Camera eye, int w, int h, Color back)
        {
            const int Supersample = 2;
            var big = new RenderTexture(w * Supersample, h * Supersample, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture small = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            eye.backgroundColor = back;
            eye.targetTexture = big;
            eye.Render();
            Graphics.Blit(big, small);
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = small;
            var shot = new Texture2D(w, h, TextureFormat.RGBA32, false);
            shot.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            shot.Apply();
            RenderTexture.active = before;
            Color[] pixels = shot.GetPixels();
            eye.targetTexture = null;
            Object.DestroyImmediate(shot);
            Object.DestroyImmediate(big);
            RenderTexture.ReleaseTemporary(small);
            return pixels;
        }
    }
}
