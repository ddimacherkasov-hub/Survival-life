using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Свет и растительность Свалки (Art/Models/Props/JunkLook): солнце ниже и теплее, тени холоднее и глубже, цветокоррекция,
    /// мягкое затемнение земли у основания предметов, трава и кусты. Всё лежит в самой сцене, общие настройки рендера не меняются,
    /// остальные локации выглядят как раньше. Генератор Свалки вызывает это сам; для готовой сцены — меню Survival Life → Models → Dress Junkyard Look.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string JunkLookFolder = "Assets/_Project/Art/Models/Props/JunkLook/";

        [MenuItem("Survival Life/Models/Dress Junkyard Look")]
        public static void DressJunkyardLookInScene() => DressJunkyardScene("свет, растений", DressJunkLook);

        private static int DressJunkLook(Transform environment)
        {
            Transform look = SetSceneLook(environment);
            BuildJunkContact(environment, look, JunkLookFolder + "JunkyardContact.asset");

            Vector4[] plants = PlaceJunkPlants(environment);
            var field = new GameObject("Plants", typeof(PlantField));
            field.transform.SetParent(look, false);
            field.GetComponent<PlantField>().Setup(JunkLookMaterial("M_JunkPlants.mat", "SurvivalLife/Props/ChainFence"), plants);
            DressJunkWind(environment); // пыль и перекати-поле (JunkyardWind.cs)
            DressJunkOutskirts(environment); // местность за оградой (JunkyardOutskirts.cs)
            return plants.Length;
        }

        /// <summary>Солнце, цветокоррекция и глубина теней текущей сцены. Возвращает объект Look внутри environment.</summary>
        private static Transform SetSceneLook(Transform environment)
        {
            Transform old = environment.Find("Look");
            if (old)
                Object.DestroyImmediate(old.gameObject);

            Light sun = Object.FindObjectsByType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
            if (sun)
            {
                sun.transform.rotation = Quaternion.Euler(37f, -22f, 0f);
                sun.color = new Color(1f, 0.90f, 0.74f);
                sun.intensity = 1.4f;
            }
            if (Camera.main)
                Camera.main.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            var look = new GameObject("Look", typeof(SceneLook), typeof(Volume)).transform;
            look.SetParent(environment, false);
            var volume = look.GetComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = JunkLookProfile();
            return look;
        }

        private static Material JunkLookMaterial(string file, string shader)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(JunkLookFolder + file);
            if (material)
                return material;
            material = new Material(Shader.Find(shader));
            if (material.HasProperty("_Rim"))
            {
                material.SetFloat("_Cull", 0f); // листья видны с обеих сторон
                material.SetFloat("_Rim", 0f);
                material.SetFloat("_Exposure", 1f);
                material.renderQueue = 2501; // после контура, как у остальных моделей: иначе он обведёт каждую травинку
            }
            AssetDatabase.CreateAsset(material, JunkLookFolder + file);
            return material;
        }

        private static VolumeProfile JunkLookProfile()
        {
            string path = JunkLookFolder + "JunkyardLook.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile)
                return profile; // подбирается руками в инспекторе
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            T Add<T>() where T : VolumeComponent
            {
                T component = profile.Add<T>();
                component.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(component, profile);
                return component;
            }

            var color = Add<ColorAdjustments>();
            color.postExposure.Override(0.62f);
            color.contrast.Override(14f);
            color.saturation.Override(12f);
            var tones = Add<ShadowsMidtonesHighlights>();
            tones.shadows.Override(new Vector4(0.90f, 0.97f, 1.12f, 0f));
            tones.highlights.Override(new Vector4(1.05f, 1.01f, 0.93f, 0f));
            var vignette = Add<Vignette>();
            vignette.color.Override(new Color(0.06f, 0.05f, 0.08f));
            vignette.intensity.Override(0.18f);
            vignette.smoothness.Override(0.55f);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        // Тёмный мягкий край вокруг основания каждого предмета: одна сетка на квадрат 50 × 50 м, без текстур
        private static void BuildJunkContact(Transform environment, Transform parent, string path)
        {
            // Сетки обновляем на месте: у удалённого и созданного заново файла другой guid, и сохранённая сцена теряет ссылки
            var saved = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToDictionary(q => q.name);
            Material material = JunkLookMaterial("M_JunkContact.mat", "SurvivalLife/ContactShade");
            Physics.SyncTransforms();
            List<Collider> boxes = environment.GetComponentsInChildren<Collider>().Where(IsJunkStanding).ToList();
            Mesh first = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            foreach (var chunk in boxes.GroupBy(c => (Mathf.FloorToInt(c.bounds.center.x / 50f), Mathf.FloorToInt(c.bounds.center.z / 50f))))
            {
                var v = new List<Vector3>();
                var colors = new List<Color32>();
                var t = new List<int>();
                foreach (Collider c in chunk)
                {
                    Vector3 half, centre = c.bounds.center, right = c.transform.right, forward = c.transform.forward;
                    right.y = forward.y = 0f;
                    if (c is BoxCollider b && right.magnitude > 0.9f && forward.magnitude > 0.9f)
                    {
                        right.Normalize();
                        forward.Normalize();
                        half = Vector3.Scale(b.size, c.transform.lossyScale) * 0.5f;
                        centre = c.transform.TransformPoint(b.center);
                    }
                    else
                    {
                        right = Vector3.right;
                        forward = Vector3.forward;
                        half = c.bounds.extents * 0.92f;
                    }
                    float x = Mathf.Abs(half.x), z = Mathf.Abs(half.z), edge = Mathf.Clamp(c.bounds.size.y * 0.35f, 0.22f, 0.75f);
                    float[] px = { -x - edge, -x + 0.08f, x - 0.08f, x + edge }, pz = { -z - edge, -z + 0.08f, z - 0.08f, z + edge };
                    int start = v.Count;
                    for (int i = 0; i < 16; i++)
                    {
                        bool inside = (i % 4 == 1 || i % 4 == 2) && (i / 4 == 1 || i / 4 == 2);
                        Vector3 p = centre + right * px[i % 4] + forward * pz[i / 4];
                        v.Add(new Vector3(p.x, 0.012f, p.z));
                        colors.Add(new Color32(20, 16, 24, (byte)(inside ? 165 : 0)));
                    }
                    for (int i = 0; i < 9; i++)
                    {
                        int a = start + i / 3 * 4 + i % 3;
                        // диагональ клетки идёт через тёмный угол, иначе угол получается рваным
                        if (i == 0 || i == 8 || i == 4 || i % 2 == 1) t.AddRange(new[] { a, a + 4, a + 5, a, a + 5, a + 1 });
                        else t.AddRange(new[] { a, a + 4, a + 1, a + 1, a + 4, a + 5 });
                    }
                }
                string id = "Contact_" + chunk.Key.Item1 + "_" + chunk.Key.Item2;
                bool known = saved.Remove(id, out Mesh mesh);
                if (known) mesh.Clear();
                else mesh = new Mesh { name = id };
                mesh.SetVertices(v);
                mesh.SetColors(colors);
                mesh.SetTriangles(t, 0);
                mesh.RecalculateBounds();
                if (known) EditorUtility.SetDirty(mesh);
                else if (first) AssetDatabase.AddObjectToAsset(mesh, path);
                else AssetDatabase.CreateAsset(first = mesh, path);
                var go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(parent, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial = material;
                go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            foreach (Mesh extra in saved.Values)
                Object.DestroyImmediate(extra, true);
            AssetDatabase.SaveAssets();
        }

        // Предмет стоит на земле: не сама земля, не зона и не длинная ограда целиком
        private static bool IsJunkStanding(Collider c) => c.enabled && !c.isTrigger && c.name != "Ground" && c.bounds.min.y < 0.25f && c.bounds.max.y > 0.35f
            && Mathf.Max(c.bounds.size.x, c.bounds.size.z) < 45f;

        // Трава у стен, ограды и машин, редкие островки с кустами. Проезды, комнаты и места с добычей остаются чистыми.
        private static Vector4[] PlaceJunkPlants(Transform environment)
        {
            var rng = new System.Random(20261);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var plants = new List<Vector4>();
            Physics.SyncTransforms();

            var rooms = new List<Rect>();
            foreach ((string path, float w, float d) in new[] { ("Entrance/Office", 8f, 5f), ("Entrance/GuardBooth", 2f, 2f), ("AutoService/Garage", 26f, 14.5f) })
            {
                Vector3 c = JunkChild(environment, path).position;
                rooms.Add(new Rect(c.x - w, c.z - d, w * 2f, d * 2f));
            }
            // Ключи, огонь, масло и другие зоны: трава не должна их прятать
            Vector3[] keep = environment.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name.StartsWith("StashKey_") || t.name.StartsWith("OilPuddle_") || t.name.StartsWith("TireFire_") || t.name == "Campfire")
                .Select(t => t.position).ToArray();
            bool Free(float x, float z, float radius)
            {
                if (Mathf.Abs(x) > JunkHalfWidth - 0.6f || Mathf.Abs(z) > JunkHalfLength - 0.6f) return false;
                if (Mathf.Abs(x) < 5f && z < -172f) return false; // въезд
                if (rooms.Any(r => r.Contains(new Vector2(x, z)))) return false;
                if (keep.Any(q => (q.x - x) * (q.x - x) + (q.z - z) * (q.z - z) < 7f)) return false;
                return !Physics.CheckBox(new Vector3(x, 0.8f, z), new Vector3(radius, 0.6f, radius), Quaternion.identity, ~0, QueryTriggerInteraction.Collide);
            }
            void Plant(float x, float z, float size, int kind)
            {
                if (Free(x, z, kind == 2 ? 0.35f : 0.08f)) plants.Add(new Vector4(x, size, z, kind));
            }
            void Tuft(float x, float z, int count, float spread)
            {
                for (int i = 0; i < count; i++)
                    Plant(x + R(-spread, spread), z + R(-spread, spread), R(0.7f, 1.45f), rng.NextDouble() < 0.72 ? 0 : 1);
            }

            // У основания построек, машин и стен
            foreach (Collider c in environment.GetComponentsInChildren<Collider>().Where(IsJunkStanding))
            {
                Vector3 centre = c.bounds.center, half = c.bounds.extents;
                float edge = (half.x + half.z) * 4f;
                for (float s = R(0f, 3f); s < edge; s += R(3f, 11f))
                {
                    bool alongX = rng.NextDouble() < half.x / (half.x + half.z);
                    float side = rng.Next(2) * 2 - 1, off = R(0.12f, 0.45f);
                    if (alongX) Tuft(centre.x + R(-half.x, half.x), centre.z + side * (half.z + off), rng.Next(1, 4), 0.3f);
                    else Tuft(centre.x + side * (half.x + off), centre.z + R(-half.z, half.z), rng.Next(1, 4), 0.3f);
                }
            }
            // Островки на открытой земле
            for (float x = -JunkHalfWidth + 4f; x < JunkHalfWidth; x += 7f)
                for (float z = -JunkHalfLength + 4f; z < JunkHalfLength; z += 7f)
                {
                    double kind = rng.NextDouble();
                    if (kind > 0.74) continue;
                    float px = x + R(-3f, 3f), pz = z + R(-3f, 3f);
                    if (kind < 0.09) Plant(px, pz, R(0.45f, 0.8f), 2);
                    Tuft(px, pz, rng.Next(3, 8), 1f);
                }
            return plants.ToArray();
        }
    }
}
