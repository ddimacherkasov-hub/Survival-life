using System;
using System.Collections.Generic;
using System.IO;
using SurvivalLife.Combat;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Новые кисти героя: собирает Resources/HeroHands.asset (перчатки, подсумок, хват и перезарядка по стволам) и
    /// Resources/ShellCasings.asset (объёмные гильзы) из файлов Art/Wear. Повторный запуск обновляет, ссылки целы.
    /// </summary>
    public static class HeroHandsMenu
    {
        private const string Folder = "Assets/_Project/Art/Wear/";
        private const string GripPath = "Assets/_Project/Art/Sidearm/HeroPistolGrip.asset";
        private const string HeroSkin = "Assets/_Project/Resources/Skins/Skin_RaidHero.asset";

        [Serializable]
        private class Sheet
        {
            public HeroHandsData.Gun[] guns;
        }

        // Где ствол: семейство — имя в hands.json и модель, из которой вырезается магазин
        private static readonly (string id, string family, string prefab)[] Guns =
        {
            ("scar", "battle_rifle", "Assets/_Project/Art/Models/Arsenal/BattleRifle.prefab"),
        };

        [MenuItem("Survival Life/Models/Build Hero Hands")]
        public static void Build()
        {
            var sheet = JsonUtility.FromJson<Sheet>(File.ReadAllText(Folder + "hands.json"));
            var data = Asset<HeroHandsData>("Assets/_Project/Resources/HeroHands.asset");
            data.left = Wear("glove_left");
            data.right = Wear("glove_right");
            data.pouchClosed = Wear("pouch_closed");
            data.pouchOpen = Wear("pouch_open");
            data.glove = HeroMaterial("M_HeroGlove", "glove2", 512);
            data.pouch = HeroMaterial("M_HeroPouch", "pouch", 512);
            data.bareBody = WithoutHands();
            // В таблице позы всех стволов; в игру идут те, что перечислены в Guns
            sheet.guns = Array.FindAll(sheet.guns, gun => Array.Exists(Guns, g => g.id == gun.id));
            foreach (HeroHandsData.Gun gun in sheet.guns)
            {
                (string id, string family, string prefab) row = Array.Find(Guns, g => g.id == gun.id);
                gun.family = row.family;
                Cut(gun, row.prefab);
            }
            data.guns = sheet.guns;
            EditorUtility.SetDirty(data);
            BuildCasings();
            BuildWear();
            AssetDatabase.SaveAssets();
            Debug.Log($"Руки героя собраны: стволов {data.guns.Length}, без кистей {data.bareBody.triangles.Length / 3} треугольников");
        }

        private static WearMesh Wear(string name)
        {
            var wear = AssetDatabase.LoadAssetAtPath<WearMesh>(Folder + name + ".slwear");
            if (!wear) throw new InvalidOperationException("Нет файла " + name + ".slwear");
            return wear;
        }

        private static T Asset<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static Mesh Keep(Mesh mesh, string name)
        {
            string path = Folder + name + ".asset";
            mesh.name = name;
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!old)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, old);
            old.name = name;
            return old;
        }

        /// <summary>Материал героя с другой картинкой: свет, фонарь и силуэт за стеной работают так же.</summary>
        private static Material HeroMaterial(string name, string picture, int size)
        {
            string path = Folder + name + ".mat", image = Folder + picture + ".png";
            if (AssetImporter.GetAtPath(image) is TextureImporter importer &&
                (importer.maxTextureSize != size || importer.textureShape != TextureImporterShape.Texture2D))
            {
                importer.textureType = TextureImporterType.Default;
                importer.textureShape = TextureImporterShape.Texture2D; // с пустым .meta картинка ложится кубической картой, и материал остаётся белым
                importer.maxTextureSize = size;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                Material hero = AssetDatabase.LoadAssetAtPath<CharacterSkin>(HeroSkin).materials[0].material;
                material = new Material(hero);
                foreach (string map in new[] { "_BumpMap", "_EmissionMap" })
                {
                    if (material.HasProperty(map)) material.SetTexture(map, null);
                }
                material.DisableKeyword("_NORMALMAP");
                material.DisableKeyword("_EMISSION");
                AssetDatabase.CreateAsset(material, path);
            }
            var skin = AssetDatabase.LoadAssetAtPath<Texture2D>(image);
            if (!skin) throw new InvalidOperationException("Нет картинки " + image);
            material.mainTexture = skin;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Тело героя без кистей: их место занимают перчатки.</summary>
        private static Mesh WithoutHands()
        {
            Mesh mesh = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<Mesh>(GripPath));
            var gone = new HashSet<int>(HandTriangles(mesh));
            mesh.ClearBlendShapes();
            int[] all = mesh.triangles;
            var left = new List<int>(all.Length);
            for (int i = 0; i < all.Length; i++)
            {
                if (!gone.Contains(i / 3)) left.Add(all[i]);
            }
            mesh.triangles = left.ToArray();
            return Keep(mesh, "HeroNoHands");
        }

        /// <summary>
        /// Треугольники, которые закрывают перчатки: кисти и всё, что ушло под манжету. Остатки старого запястья иначе
        /// протыкают перчатку, когда кисть согнута.
        /// </summary>
        private static List<int> HandTriangles(Mesh mesh)
        {
            var hero = AssetDatabase.LoadAssetAtPath<CharacterSkin>(HeroSkin).model.GetComponentInChildren<SkinnedMeshRenderer>();
            var hands = new HashSet<int>();
            for (int i = 0; i < hero.bones.Length; i++)
            {
                if (hero.bones[i].name is "LeftHand" or "RightHand") hands.Add(i);
            }
            BoneWeight[] weights = mesh.boneWeights;
            float Weight(int v)
            {
                BoneWeight w = weights[v];
                return (hands.Contains(w.boneIndex0) ? w.weight0 : 0f) + (hands.Contains(w.boneIndex1) ? w.weight1 : 0f) +
                    (hands.Contains(w.boneIndex2) ? w.weight2 : 0f) + (hands.Contains(w.boneIndex3) ? w.weight3 : 0f);
            }
            int[] all = mesh.triangles;
            Vector3[] points = mesh.vertices;
            Cuff[] cuffs = { new Cuff(Wear("glove_left").mesh), new Cuff(Wear("glove_right").mesh) };
            var list = new List<int>();
            for (int i = 0; i < all.Length; i += 3)
            {
                if (Weight(all[i]) + Weight(all[i + 1]) + Weight(all[i + 2]) > 1.5f ||
                    Array.Exists(cuffs, c => c.Covers(points[all[i]], points[all[i + 1]], points[all[i + 2]]))) list.Add(i / 3);
            }
            return list;
        }

        /// <summary>Манжета перчатки в исходной позе: что из тела лежит глубже её края.</summary>
        private readonly struct Cuff
        {
            private const float Under = .010f, Deep = .030f; // на сколько тело заходит под край: середина треугольника и его дальняя точка
            private readonly Vector3 hand, along;
            private readonly float edge;

            /// <summary>Первая кость перчатки — кисть, вторая — предплечье; край манжеты — единственный открытый край сетки.</summary>
            public Cuff(Mesh glove)
            {
                Matrix4x4[] bind = glove.bindposes;
                hand = bind[0].inverse.GetColumn(3);
                along = (hand - (Vector3)bind[1].inverse.GetColumn(3)).normalized;
                Vector3[] points = glove.vertices;
                int[] all = glove.triangles;
                var sides = new Dictionary<(Vector3Int, Vector3Int), int>();
                static Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * 10000f);
                for (int i = 0; i < all.Length; i++)
                {
                    Vector3Int a = Key(points[all[i]]), b = Key(points[all[i % 3 == 2 ? i - 2 : i + 1]]);
                    bool turned = (a.x, a.y, a.z).CompareTo((b.x, b.y, b.z)) > 0;
                    (Vector3Int, Vector3Int) side = turned ? (b, a) : (a, b);
                    sides.TryGetValue(side, out int count);
                    sides[side] = count + 1;
                }
                edge = float.NegativeInfinity;
                foreach (KeyValuePair<(Vector3Int a, Vector3Int b), int> side in sides)
                {
                    if (side.Value == 1) edge = Mathf.Max(edge, Vector3.Dot((Vector3)side.Key.a / 10000f - hand, along));
                }
            }

            public bool Covers(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 middle = (a + b + c) / 3f - hand;
                float at = Vector3.Dot(middle, along);
                if ((middle - along * at).magnitude > .12f || at > .3f) return false; // это не рука
                float far = Mathf.Max(Vector3.Dot(a - hand, along), Vector3.Dot(b - hand, along), Vector3.Dot(c - hand, along));
                return at > edge + Under || far > edge + Deep;
            }
        }

        // ---------- Броня ----------

        [Serializable]
        private class Under
        {
            public int[] hidden, index;
            public Vector3[] shift;
        }

        private static readonly (string slot, string item)[] Armor =
        {
            ("helmet", "helmet_scavenger"), ("top", "armor_scavenger"), ("pants", "pants_scavenger"), ("boots", "boots_scavenger"),
        };

        /// <summary>Копия, которую игра может читать и менять: исходная сетка закрыта для чтения.</summary>
        private static Mesh Readable(Mesh source)
        {
            var mesh = new Mesh
            {
                vertices = source.vertices, normals = source.normals, tangents = source.tangents, uv = source.uv,
                boneWeights = source.boneWeights, bindposes = source.bindposes, triangles = source.triangles,
            };
            int count = source.vertexCount;
            for (int i = 0; i < source.blendShapeCount; i++)
            {
                for (int frame = 0; frame < source.GetBlendShapeFrameCount(i); frame++)
                {
                    Vector3[] move = new Vector3[count], turn = new Vector3[count], tangent = new Vector3[count];
                    source.GetBlendShapeFrameVertices(i, frame, move, turn, tangent);
                    mesh.AddBlendShapeFrame(source.GetBlendShapeName(i), source.GetBlendShapeFrameWeight(i, frame), move, turn, tangent);
                }
            }
            mesh.bounds = source.bounds;
            return mesh;
        }

        private static void BuildWear()
        {
            var data = Asset<HeroWearData>("Assets/_Project/Resources/HeroWear.asset");
            Mesh body = Readable(AssetDatabase.LoadAssetAtPath<Mesh>(GripPath));
            data.hands = HandTriangles(body).ToArray();
            data.body = Keep(body, "HeroBody");
            data.pieces = Array.ConvertAll(Armor, row =>
            {
                var under = JsonUtility.FromJson<Under>(File.ReadAllText(Folder + "body_" + row.slot + ".json"));
                return new HeroWearData.Piece
                {
                    item = row.item, wear = Wear("wear_" + row.slot), material = HeroMaterial("M_Wear_" + row.slot, "wear_" + row.slot, 1024),
                    hidden = under.hidden, index = under.index, shift = under.shift,
                };
            });
            EditorUtility.SetDirty(data);
        }

        /// <summary>Отделить магазин: какие треугольники его, говорит файл id_cut (их середины в осях ствола).</summary>
        private static void Cut(HeroHandsData.Gun gun, string prefab)
        {
            var wear = AssetDatabase.LoadAssetAtPath<WearMesh>(Folder + gun.id + "_cut.slwear");
            if (!wear) return;
            Mesh source = AssetDatabase.LoadAssetAtPath<GameObject>(prefab).GetComponent<MeshFilter>().sharedMesh;
            Vector3[] points = source.vertices, marks = wear.mesh.vertices;
            int[] all = source.triangles;
            var body = new List<int>();
            var magazine = new List<int>();
            for (int i = 0; i < all.Length; i += 3)
            {
                Vector3 middle = (points[all[i]] + points[all[i + 1]] + points[all[i + 2]]) / 3f;
                bool mine = Array.Exists(marks, m => (m - middle).sqrMagnitude < .0015f * .0015f);
                (mine ? magazine : body).AddRange(new[] { all[i], all[i + 1], all[i + 2] });
            }
            Debug.Log($"{gun.id}: в магазине {magazine.Count / 3} треугольников из {marks.Length}, в стволе {body.Count / 3}");
            gun.body = Keep(Part(source, body), "Gun_" + gun.id);
            gun.magazine = Keep(Part(source, magazine), "Magazine_" + gun.id);
        }

        private static Mesh Part(Mesh source, List<int> triangles)
        {
            Vector3[] points = source.vertices, normals = source.normals;
            Vector2[] uv = source.uv;
            var number = new Dictionary<int, int>();
            var p = new List<Vector3>();
            var n = new List<Vector3>();
            var u = new List<Vector2>();
            var list = new int[triangles.Count];
            for (int i = 0; i < list.Length; i++)
            {
                if (!number.TryGetValue(triangles[i], out int at))
                {
                    number[triangles[i]] = at = p.Count;
                    p.Add(points[triangles[i]]);
                    n.Add(normals[triangles[i]]);
                    u.Add(uv[triangles[i]]);
                }
                list[i] = at;
            }
            var mesh = new Mesh();
            mesh.SetVertices(p);
            mesh.SetNormals(n);
            mesh.SetUVs(0, u);
            mesh.SetTriangles(list, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---------- Гильзы ----------

        private static void BuildCasings()
        {
            var data = Asset<ShellCasings>("Assets/_Project/Resources/ShellCasings.asset");
            bool fresh = data.kinds.Length == 0;
            data.material = HeroMaterial("M_Casing", "casing", 64);
            data.material.renderQueue = 2501; // после силуэта героя, иначе он красит летящую гильзу синим
            if (data.material.HasProperty("_HeroMask")) data.material.SetFloat("_HeroMask", 0f);
            // В игре камера далеко: гильзы крупнее настоящих примерно вдвое
            data.kinds = new[]
            {
                new ShellCasings.Kind { kind = CasingKind.Pistol, mesh = Keep(Tube(.017f, .068f, 0f), "CasingPistol"), radius = .017f },
                new ShellCasings.Kind { kind = CasingKind.Rifle, mesh = Keep(Tube(.018f, .128f, .72f), "CasingRifle"), radius = .018f },
                new ShellCasings.Kind { kind = CasingKind.Shotgun, mesh = Keep(Shell(.025f, .118f), "CasingShotgun"), radius = .025f },
            };
            if (fresh)
            {
                var side = new Vector3(.03f, .09f, .06f);
                data.guns = new[]
                {
                    Gun("pistol", CasingKind.Pistol, new Vector3(.02f, .09f, 0f)), Gun("uzi_dual", CasingKind.Pistol, new Vector3(.02f, .08f, .03f)),
                    Gun("compact_smg", CasingKind.Pistol, new Vector3(.03f, .0f, -.03f)),
                    Gun("assault_rifle", CasingKind.Rifle, side), Gun("battle_rifle", CasingKind.Rifle, side),
                    Gun("rifle", CasingKind.Rifle, side), Gun("shotgun", CasingKind.Shotgun, side), Gun("combat_shotgun", CasingKind.Shotgun, side),
                };
            }
            EditorUtility.SetDirty(data);
        }

        private static ShellCasings.Gun Gun(string family, CasingKind kind, Vector3 port) =>
            new ShellCasings.Gun { family = family, kind = kind, port = port };

        // Картинка casing.png: четыре полосы слева направо — латунь, тёмное дно и нутро, красная гильза, светлая латунь
        private static Mesh Tube(float radius, float length, float neckAt)
        {
            float h = length * .5f;
            var rings = new List<(float z, float r, int color)> { (-h, radius * 1.04f, 3), (-h + length * .07f, radius * 1.04f, 3), (-h + length * .07f, radius * .86f, 1), (-h + length * .12f, radius * .86f, 1), (-h + length * .12f, radius, 0) };
            if (neckAt > 0f)
            {
                rings.Add((-h + length * neckAt, radius * .95f, 0));
                rings.Add((-h + length * (neckAt + .08f), radius * .66f, 0));
                rings.Add((h, radius * .66f, 0));
            }
            else
            {
                rings.Add((h, radius * .96f, 0));
            }
            return Turned(rings);
        }

        private static Mesh Shell(float radius, float length)
        {
            float h = length * .5f;
            return Turned(new List<(float, float, int)> { (-h, radius * 1.06f, 3), (-h + length * .05f, radius * 1.06f, 3), (-h + length * .05f, radius, 0), (-h + length * .30f, radius, 0), (-h + length * .30f, radius * .97f, 2), (h, radius * .97f, 2) });
        }

        private static Mesh Turned(List<(float z, float r, int color)> rings)
        {
            const int Sides = 9;
            var points = new List<Vector3>();
            var uv = new List<Vector2>();
            var list = new List<int>();
            for (int k = 0; k + 1 < rings.Count; k++)
            {
                int at = points.Count;
                foreach ((float z, float r, int _) in new[] { rings[k], rings[k + 1] })
                {
                    for (int i = 0; i <= Sides; i++)
                    {
                        float a = Mathf.PI * 2f * i / Sides;
                        points.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z));
                        uv.Add(new Vector2((rings[k + 1].color + .5f) / 4f, (i + .5f) / (Sides + 1)));
                    }
                }
                for (int i = 0; i < Sides; i++)
                {
                    int a = at + i, b = at + i + Sides + 1;
                    list.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
                }
            }
            foreach (bool front in new[] { false, true })
            {
                (float z, float r, int color) = front ? rings[rings.Count - 1] : rings[0];
                int at = points.Count;
                points.Add(new Vector3(0f, 0f, front ? z - r * .5f : z)); // спереди видно пустое нутро
                uv.Add(new Vector2((front ? 1.5f : 3.5f) / 4f, .5f));
                for (int i = 0; i <= Sides; i++)
                {
                    float a = Mathf.PI * 2f * i / Sides;
                    points.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z));
                    uv.Add(new Vector2((front ? 1.5f : 3.5f) / 4f, .5f));
                }
                for (int i = 1; i <= Sides; i++) list.AddRange(front ? new[] { at, at + i, at + i + 1 } : new[] { at, at + i + 1, at + i });
            }
            var mesh = new Mesh();
            mesh.SetVertices(points);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(list, 0);
            mesh.RecalculateNormals();
            // Наружу ли смотрят бока, проверяем по первому из них: обход мог получиться обратным
            if (Vector3.Dot(mesh.normals[0], new Vector3(points[0].x, points[0].y, 0f)) < 0f)
            {
                list.Reverse();
                mesh.SetTriangles(list, 0);
                mesh.RecalculateNormals();
            }
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
