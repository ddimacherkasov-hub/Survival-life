using System.Collections.Generic;
using System.IO;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using SurvivalLife.Raid;
using SurvivalLife.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Survival Life → Maps → Render Open Raid Scene: снимает открытую сцену рейда сверху и кладёт картинку в
    /// Resources/Maps/&lt;имя сцены&gt;.jpg — её показывает карта рейда (<see cref="RaidMap"/>).
    /// ПОМЕНЯЛИ СЦЕНУ (дома, дороги, заборы) — ПЕРЕСНИМИ ЭТИМ ЖЕ МЕНЮ, иначе карта останется старой.
    /// • Кадр ровно по области RuntimeNavMeshBaker.Area, верх картинки — север (+Z).
    /// • Свет свой: ровный день, солнце с севера (на экране — слева сверху), короткие мягкие тени, без дымки.
    /// • Не снимаются: герой, враги, босс, ящики с лутом, предметы, выходы, тайник, частицы, интерфейс.
    /// • Чтобы было видно, где пройти: пятна земли приглушены, стены и машины — ярче и с тёмным контуром.
    /// • Светлая локация (карьер, кафель) снимается с меньшим светом — подбирается сам (<see cref="CalmLight"/>).
    /// • Сцена не сохраняется: после съёмки открывается заново с диска.
    /// </summary>
    public static class RaidMapMenu
    {
        private const string Folder = "Assets/_Project/Resources/" + RaidMap.PicturesFolder;
        private const int LongSide = 4096;
        private const float MaxPixelsPerMeter = 32f; // маленькой ферме 4096 ни к чему: крупнее карта не приближается
        private const int JpgQuality = 90;
        private const int Supersample = 2;
        private const float Tile = 40f;          // снимаем кусками: тени остаются чёткими
        private const float Margin = 4f;         // запас вокруг куска, чтобы не было швов от обводки
        private const float CameraHeight = 60f;
        private const float WallHeight = 0.6f;   // что выше — стены, машины, вещи; ниже — земля и полы
        private const float GroundCalm = 0.3f;   // насколько приглушить пятна земли (0 — как есть)
        private const float BrightLimit = 150f;  // светлее этого в среднем (песок, кафель) — света меньше, иначе белое сливается
        private const float GroundBlur = 2.2f;   // метров: пятна мельче этого сглаживаются, дорога остаётся

        [MenuItem("Survival Life/Maps/Render Open Raid Scene (repeat after scene changes)")]
        public static void RenderOpenScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (Object.FindAnyObjectByType<RuntimeNavMeshBaker>() == null || Object.FindAnyObjectByType<ExtractionZone>() == null)
            {
                Debug.LogWarning("[Maps] Открой сцену рейда и запусти ещё раз.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }
            string scenePath = scene.path;
            string sceneName = scene.name;
            Render(scenePath, $"{Folder}/{sceneName}.jpg", Object.FindAnyObjectByType<RuntimeNavMeshBaker>().Area);
            LowerLevel lower = Object.FindAnyObjectByType<LowerLevel>();
            if (lower != null && !lower.Whole)
            {
                Render(scenePath, $"{Folder}/{sceneName}{LowerLevel.PictureSuffix}.jpg", lower.Area); // у подземелья свой снимок
            }
        }

        private static void Render(string scenePath, string file, Bounds area)
        {
            try
            {
                byte[] jpg = Shoot(area, out int width, out int height);
                Directory.CreateDirectory(Folder);
                AssetDatabase.DeleteAsset(Path.ChangeExtension(file, ".png")); // прежний формат
                File.WriteAllBytes(file, jpg);
                AssetDatabase.ImportAsset(file);
                SetImport(file);
                Debug.Log($"[Maps] {file}: {width}×{height}, {jpg.Length / 1048576f:F1} МБ. Поменяешь сцену — сними заново.");
            }
            finally
            {
                EditorSceneManager.OpenScene(scenePath); // всё, что спрятали для съёмки, не сохраняем
            }
        }

        private static byte[] Shoot(Bounds area, out int width, out int height)
        {
            float ppm = Mathf.Min(LongSide / Mathf.Max(area.size.x, area.size.z), MaxPixelsPerMeter);
            // Стороны — степени двойки: иначе Unity оставляет картинку для телефона несжатой (40 МБ вместо 5). Карта всё равно
            // растягивается ровно по области, поэтому пиксель может быть чуть не квадратным
            width = Mathf.ClosestPowerOfTwo(Mathf.RoundToInt(area.size.x * ppm));
            height = Mathf.ClosestPowerOfTwo(Mathf.RoundToInt(area.size.z * ppm));

            HideMoving();
            RemoveCrateShades();
            Light sun = SetLight();

            var cameraGo = new GameObject("MapCamera") { hideFlags = HideFlags.HideAndDontSave };
            var camera = cameraGo.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.16f, 0.14f, 0.12f);
            camera.nearClipPlane = 0.5f;
            camera.farClipPlane = CameraHeight + 30f;
            camera.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // вправо +X, вверх +Z
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;

            var pixels = new Color32[width * height];
            var tall = new Color32[width * height]; // белое — стены и вещи, чёрное — земля
            int tilesX = Mathf.CeilToInt(area.size.x / Tile), tilesZ = Mathf.CeilToInt(area.size.z / Tile);
            float metersX = area.size.x / width, metersZ = area.size.z / height; // метров в пикселе
            int margin = Mathf.CeilToInt(Margin / metersX);
            int tileW = Mathf.CeilToInt((float)width / tilesX), tileH = Mathf.CeilToInt((float)height / tilesZ);
            int shotW = tileW + margin * 2, shotH = tileH + margin * 2;
            var target = new RenderTexture(shotW * Supersample, shotH * Supersample, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var read = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            camera.targetTexture = target;
            camera.orthographicSize = shotH * metersZ * 0.5f;
            camera.aspect = shotW * metersX / (shotH * metersZ);

            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            float shadowDistance = pipeline != null ? pipeline.shadowDistance : 0f;
            RenderTexture active = RenderTexture.active;
            CalmLight(sun, area);
            try
            {
                if (pipeline != null)
                {
                    pipeline.shadowDistance = CameraHeight + 25f;
                }
                for (int tz = 0; tz < tilesZ; tz++)
                {
                    for (int tx = 0; tx < tilesX; tx++)
                    {
                        int x0 = tx * tileW, z0 = tz * tileH;
                        camera.transform.position = new Vector3(area.min.x + (x0 + tileW * 0.5f) * metersX, CameraHeight,
                            area.min.z + (z0 + tileH * 0.5f) * metersZ);
                        camera.Render();
                        RenderTexture.active = target;
                        read.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                        CopyTile(read.GetPixels32(), target.width, margin, pixels, width, height, x0, z0, tileW, tileH);

                        // Второй кадр — только то, что выше земли: остальное за дальней границей камеры
                        Color ground = camera.backgroundColor;
                        float far = camera.farClipPlane;
                        camera.backgroundColor = Color.magenta;
                        camera.farClipPlane = CameraHeight - WallHeight;
                        camera.Render();
                        camera.backgroundColor = ground;
                        camera.farClipPlane = far;
                        RenderTexture.active = target;
                        read.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                        CopyTile(ToMask(read.GetPixels32()), target.width, margin, tall, width, height, x0, z0, tileW, tileH);
                    }
                }
            }
            finally
            {
                if (pipeline != null)
                {
                    pipeline.shadowDistance = shadowDistance;
                }
                RenderTexture.active = active;
                camera.targetTexture = null;
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(read);
                Object.DestroyImmediate(cameraGo);
            }

            MakeReadable(pixels, tall, width, height, 1f / metersX);
            var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            picture.SetPixels32(pixels);
            byte[] jpg = picture.EncodeToJPG(JpgQuality);
            Object.DestroyImmediate(picture);
            return jpg;
        }

        /// <summary>Пробный мелкий кадр всей локации: если она в среднем слишком светлая, убавляет свет.</summary>
        private static void CalmLight(Light sun, Bounds area)
        {
            const int size = 512;
            var cameraGo = new GameObject("MapProbe") { hideFlags = HideFlags.HideAndDontSave };
            var camera = cameraGo.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.nearClipPlane = 0.5f;
            camera.farClipPlane = CameraHeight + 30f;
            camera.transform.SetPositionAndRotation(new Vector3(area.center.x, CameraHeight, area.center.z), Quaternion.Euler(90f, 0f, 0f));
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            var target = new RenderTexture(size, size, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var read = new Texture2D(size, size, TextureFormat.RGBA32, false);
            camera.targetTexture = target;
            camera.orthographicSize = area.size.z * 0.5f;
            camera.aspect = area.size.x / area.size.z;
            RenderTexture active = RenderTexture.active;
            camera.Render();
            RenderTexture.active = target;
            read.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            RenderTexture.active = active;
            double sum = 0;
            foreach (Color32 c in read.GetPixels32())
            {
                sum += c.r * 0.3 + c.g * 0.59 + c.b * 0.11;
            }
            float average = (float)(sum / (size * size));
            float light = Mathf.Pow(Mathf.Clamp(BrightLimit / average, 0.6f, 1f), 2.2f); // свет считается линейно
            sun.intensity *= light;
            RenderSettings.ambientLight = new Color(0.85f * light, 0.85f * light, 0.87f * light);
            Debug.Log($"[Maps] Средняя яркость {average:F0}, свет ×{light:F2}");
            camera.targetTexture = null;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(read);
            Object.DestroyImmediate(cameraGo);
        }

        private static Color32[] ToMask(Color32[] shot)
        {
            for (int i = 0; i < shot.Length; i++)
            {
                Color32 c = shot[i];
                bool empty = c.r - c.g > 110 && c.b - c.g > 110; // розовый фон; на части локаций он приходит темнее
                byte v = empty ? (byte)0 : (byte)255;
                shot[i] = new Color32(v, v, v, 255);
            }
            return shot;
        }

        /// <summary>Земля спокойнее, стены и машины ярче и с тёмным контуром: сразу видно, где можно пройти.</summary>
        private static void MakeReadable(Color32[] pixels, Color32[] tall, int width, int height, float pixelsPerMeter)
        {
            int n = pixels.Length;
            var weight = new float[n];
            var solid = new float[n];
            var channels = new[] { new float[n], new float[n], new float[n] };
            for (int i = 0; i < n; i++)
            {
                solid[i] = tall[i].r / 255f;
                weight[i] = solid[i] < 0.01f ? 1f : 0f; // среднее — только по земле, без машин
                channels[0][i] = pixels[i].r * weight[i];
                channels[1][i] = pixels[i].g * weight[i];
                channels[2][i] = pixels[i].b * weight[i];
            }
            int radius = Mathf.RoundToInt(GroundBlur * pixelsPerMeter);
            Blur(weight, width, height, radius);
            foreach (float[] channel in channels)
            {
                Blur(channel, width, height, radius);
            }
            var near = (float[])solid.Clone();
            Blur(near, width, height, 3); // тень у подножия стен и контур

            for (int i = 0; i < n; i++)
            {
                Color32 c = pixels[i];
                var ground = new Vector3(c.r, c.g, c.b);
                if (weight[i] > 0.001f)
                {
                    var calm = new Vector3(channels[0][i], channels[1][i], channels[2][i]) / weight[i];
                    ground = Vector3.Lerp(ground, calm, GroundCalm);
                }
                ground = Vivid(ground) * (1f - 0.75f * Mathf.Clamp01(near[i] * 2.2f));
                Vector3 result = Vector3.Lerp(ground, Vivid(new Vector3(c.r, c.g, c.b)), solid[i]);
                pixels[i] = new Color32(ToByte(result.x), ToByte(result.y), ToByte(result.z), 255);
            }
        }

        /// <summary>Краски сочнее, контраст выше; самое светлое прижато, чтобы белые крыши и баки не слились в пятно.</summary>
        private static Vector3 Vivid(Vector3 c)
        {
            const float bright = 210f;
            float grey = c.x * 0.3f + c.y * 0.59f + c.z * 0.11f;
            c = Vector3.LerpUnclamped(Vector3.one * grey, c, 1.2f);
            c = Vector3.LerpUnclamped(Vector3.one * 105f, c, 1.18f) + Vector3.one * 8f;
            for (int i = 0; i < 3; i++)
            {
                c[i] = c[i] > bright ? bright + (c[i] - bright) * 0.5f : c[i];
            }
            return c;
        }

        private static byte ToByte(float value) => (byte)Mathf.Clamp(Mathf.RoundToInt(value), 0, 255);

        /// <summary>Размытие квадратом, два прохода — почти круглое.</summary>
        private static void Blur(float[] data, int width, int height, int radius)
        {
            var line = new float[Mathf.Max(width, height)];
            for (int pass = 0; pass < 2; pass++)
            {
                for (int y = 0; y < height; y++)
                {
                    BlurLine(data, y * width, 1, width, radius, line);
                }
                for (int x = 0; x < width; x++)
                {
                    BlurLine(data, x, width, height, radius, line);
                }
            }
        }

        private static void BlurLine(float[] data, int start, int step, int count, int radius, float[] line)
        {
            double sum = 0;
            for (int i = 0; i < count; i++)
            {
                line[i] = data[start + i * step];
            }
            for (int i = 0; i < Mathf.Min(radius, count); i++)
            {
                sum += line[i];
            }
            for (int i = 0; i < count; i++)
            {
                if (i + radius < count)
                {
                    sum += line[i + radius];
                }
                if (i - radius - 1 >= 0)
                {
                    sum -= line[i - radius - 1];
                }
                data[start + i * step] = (float)(sum / (radius * 2 + 1));
            }
        }

        /// <summary>Середина снятого куска — в общую картинку, со сглаживанием.</summary>
        private static void CopyTile(Color32[] from, int fromWidth, int margin, Color32[] to, int width, int height,
            int x0, int z0, int tileW, int tileH)
        {
            for (int z = 0; z < tileH && z0 + z < height; z++)
            {
                for (int x = 0; x < tileW && x0 + x < width; x++)
                {
                    int r = 0, g = 0, b = 0;
                    for (int s = 0; s < Supersample * Supersample; s++)
                    {
                        Color32 c = from[((z + margin) * Supersample + s / Supersample) * fromWidth + (x + margin) * Supersample + s % Supersample];
                        r += c.r;
                        g += c.g;
                        b += c.b;
                    }
                    const int n = Supersample * Supersample;
                    to[(z0 + z) * width + x0 + x] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 255);
                }
            }
        }

        private static void HideMoving()
        {
            GameObject hero = GameObject.FindWithTag("Player");
            foreach (Renderer r in Object.FindObjectsByType<Renderer>())
            {
                if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer ||
                    (hero != null && r.transform.IsChildOf(hero.transform)) ||
                    r.GetComponentInParent<NavMeshAgent>() != null || r.GetComponentInParent<BossBase>() != null ||
                    r.GetComponentInParent<LootContainer>() != null || r.GetComponentInParent<ItemPickup>() != null ||
                    r.GetComponentInParent<ExtractionZone>() != null || r.GetComponentInParent<StashGate>() != null)
                {
                    r.enabled = false;
                }
                else if (r.name.Contains("WheelSeg") || r.name.Contains("WheelCab") || r.name.Contains("WheelHub") || r.name.Contains("WheelLegs"))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off; // тень колеса обозрения перегораживала дорожку
                }
            }
            foreach (Canvas canvas in Object.FindObjectsByType<Canvas>())
            {
                canvas.enabled = false;
            }
        }

        /// <summary>
        /// Тёмный край у основания предметов лежит на земле отдельной сеткой (BuildJunkContact, 16 вершин на предмет).
        /// Ящиков на снимке нет, а их пятна выдавали бы ещё не найденные — убираем (в копии сетки, ассет не трогаем).
        /// </summary>
        private static void RemoveCrateShades()
        {
            const int verticesPerThing = 16;
            LootContainer[] crates = Object.FindObjectsByType<LootContainer>();
            foreach (MeshFilter filter in Object.FindObjectsByType<MeshFilter>())
            {
                if (!filter.name.StartsWith("Contact") || filter.sharedMesh == null)
                {
                    continue;
                }
                Vector3[] v = filter.sharedMesh.vertices;
                var left = new List<int>();
                foreach (int index in filter.sharedMesh.triangles)
                {
                    int start = index / verticesPerThing * verticesPerThing;
                    Vector3 middle = filter.transform.TransformPoint((v[start] + v[start + verticesPerThing - 1]) * 0.5f);
                    bool underCrate = false;
                    foreach (LootContainer crate in crates)
                    {
                        Vector3 offset = crate.transform.position - middle;
                        underCrate |= offset.x * offset.x + offset.z * offset.z < 0.16f;
                    }
                    if (!underCrate)
                    {
                        left.Add(index);
                    }
                }
                Mesh copy = Object.Instantiate(filter.sharedMesh);
                copy.SetTriangles(left, 0);
                filter.sharedMesh = copy;
            }
        }

        private static Light SetLight()
        {
            foreach (Light light in Object.FindObjectsByType<Light>())
            {
                light.enabled = false;
            }
            var sunGo = new GameObject("MapSun");
            sunGo.transform.rotation = Quaternion.Euler(58f, 180f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.97f, 0.9f);
            sun.intensity = 1.75f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.7f;
            RenderSettings.sun = sun;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.85f, 0.85f, 0.87f);
            Shader.SetGlobalVector("_SLFill", Vector4.zero);
            Shader.SetGlobalColor("_SLHazeColor", Color.clear);
            return sun;
        }

        private static void SetImport(string file)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(file);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = false;
            importer.isReadable = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.mipMapBias = -0.4f; // мини-карта чуть резче
            importer.maxTextureSize = LongSide;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Standalone", overridden = true, maxTextureSize = LongSide, format = TextureImporterFormat.BC7,
            });
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = LongSide, format = TextureImporterFormat.ASTC_6x6,
            });
            importer.SaveAndReimport();
        }
    }
}
