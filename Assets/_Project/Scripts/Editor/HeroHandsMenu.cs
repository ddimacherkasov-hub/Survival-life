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
            public HeroHandsData.Fist fistRight, fistLeft; // рукоять ближнего боя в перчатках
        }

        // Ствол: имя в hands.json, семейство, модель, набор обвесов (в нём свои сетки ствола «приставка + Body…») и патрон в пальцах
        private static readonly (string id, string family, string prefab, string parts, string prefix, string round)[] Guns =
        {
            ("scar", "battle_rifle", "Arsenal/BattleRifle", "ScarParts", "Scar", null),
            ("shotgun", "shotgun", "Weapons/Shotgun", "GunParts", "Shotgun", "round_shell"),
            ("rifle", "rifle", "Weapons/Rifle", "GunParts", "Rifle", "round_rifle"),
            ("thunder", "combat_shotgun", "Arsenal/CombatShotgun", "GunParts", "Combat", "round_shell"),
            ("ak", "assault_rifle", "Weapons/AssaultRifle", "GunParts", "Assault", null),
            ("p90", "compact_smg", "Arsenal/CompactSmg", "OsaParts", "Osa", null),
            ("nail", "nail_rifle", "Arsenal/NailRifle", null, null, null),
            ("gl", "grenade_launcher", "Arsenal/GrenadeLauncher", "ThunderParts", "Thunder", "round_grenade"),
            ("arc", "arc_shotgun", "Arsenal/ArcShotgun", null, null, "round_cell"),
            ("pistol", "pistol", "../Sidearm/Pistol", "GunParts", "Pistol", null),
            ("uzi", "uzi_dual", "Weapons/UziDual", "GunParts", "Uzi", null),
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
            data.pouchRightClosed = Wear("pouch_right_closed");
            data.pouchRightOpen = Wear("pouch_right_open");
            data.glove = HeroMaterial("M_HeroGlove", "glove2", 512);
            data.pouch = HeroMaterial("M_HeroPouch", "pouch", 512);
            data.rounds = HeroMaterial("M_HeroRounds", "rounds", 64);
            data.magazines = HeroMaterial("M_HeroMags", "mags", 512);
            data.bareBody = WithoutHands();
            // В таблице позы всех стволов; в игру идут те, что перечислены в Guns
            sheet.guns = Array.FindAll(sheet.guns, gun => Array.Exists(Guns, g => g.id == gun.id));
            foreach (HeroHandsData.Gun gun in sheet.guns)
            {
                var row = Array.Find(Guns, g => g.id == gun.id);
                gun.family = row.family;
                Split(gun, (row.prefab.StartsWith("../") ? "Assets/_Project/Art/" + row.prefab.Substring(3) : "Assets/_Project/Art/Models/" + row.prefab) + ".prefab", row.parts, row.prefix);
                if (row.round != null) gun.magazine = Wear(row.round).mesh;
                gun.ownMagazine = gun.id is "pistol" or "uzi";
                gun.magazineInside = gun.id == "pistol";
                if (gun.ownMagazine) gun.magazine = Wear(gun.id + "_mag").mesh;
                if (gun.id == "uzi") gun.beltBody = Wear("uzi_belt").mesh;
                if (gun.id == "gl")
                {
                    gun.drum.back = Wear("gl_back").mesh;
                    gun.drum.crane = Wear("gl_crane").mesh;
                    gun.drum.loaded = Wear("gl_base").mesh;
                }
                Loading(gun);
            }
            data.guns = sheet.guns;
            data.fistRight = sheet.fistRight;
            data.fistLeft = sheet.fistLeft;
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
            (int[] index, Vector3[] shift) = UnderCuffs(mesh, gone);
            Vector3[] points = mesh.vertices;
            for (int i = 0; i < index.Length; i++) points[index[i]] += shift[i];
            mesh.vertices = points;
            mesh.triangles = left.ToArray();
            return Keep(mesh, "HeroNoHands");
        }

        private static Cuff[] Cuffs() => new[] { new Cuff(Wear("glove_left").mesh), new Cuff(Wear("glove_right").mesh) };

        /// <summary>
        /// Полоска голой руки между рукавом и перчаткой толще манжеты и протыкает её край. Убрать её нельзя (у рукава
        /// появится дыра), поэтому её точки втянуты к середине руки.
        /// </summary>
        private static (int[], Vector3[]) UnderCuffs(Mesh mesh, HashSet<int> gone)
        {
            Vector3[] points = mesh.vertices;
            int[] all = mesh.triangles;
            var shifts = new SortedDictionary<int, Vector3>();
            foreach (Cuff cuff in Cuffs())
            {
                for (int i = 0; i < all.Length; i += 3)
                {
                    if (gone.Contains(i / 3) || !cuff.Reaches(points[all[i]], points[all[i + 1]], points[all[i + 2]])) continue;
                    for (int k = i; k < i + 3; k++) shifts[all[k]] = cuff.Pull(points[all[k]]);
                }
            }
            return (new List<int>(shifts.Keys).ToArray(), new List<Vector3>(shifts.Values).ToArray());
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
            Cuff[] cuffs = Cuffs();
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

            /// <summary>Оставшийся треугольник заходит под манжету.</summary>
            public bool Reaches(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 middle = (a + b + c) / 3f - hand;
                float at = Vector3.Dot(middle, along);
                if ((middle - along * at).magnitude > .12f || at > .3f) return false;
                return Mathf.Max(Vector3.Dot(a - hand, along), Vector3.Dot(b - hand, along), Vector3.Dot(c - hand, along)) > edge;
            }

            /// <summary>Насколько втянуть точку: у кисти почти вдвое, у рукава на пятую часть.</summary>
            public Vector3 Pull(Vector3 point)
            {
                float at = Vector3.Dot(point - hand, along);
                Vector3 off = point - hand - along * at;
                return -off * Mathf.Lerp(.22f, .45f, Mathf.InverseLerp(edge - .03f, edge + .02f, at));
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

        private const float VestBack = .035f; // жилет толще куртки на спине

        private static void BuildWear()
        {
            var data = Asset<HeroWearData>("Assets/_Project/Resources/HeroWear.asset");
            Mesh body = Readable(AssetDatabase.LoadAssetAtPath<Mesh>(GripPath));
            data.hands = HandTriangles(body).ToArray();
            (data.cuffIndex, data.cuffShift) = UnderCuffs(body, new HashSet<int>(data.hands));
            data.body = Keep(body, "HeroBody");
            data.pieces = Array.ConvertAll(Armor, row =>
            {
                var under = JsonUtility.FromJson<Under>(File.ReadAllText(Folder + "body_" + row.slot + ".json"));
                return new HeroWearData.Piece
                {
                    item = row.item, wear = Wear("wear_" + row.slot), material = HeroMaterial("M_Wear_" + row.slot, "wear_" + row.slot, 1024),
                    hidden = under.hidden, index = under.index, shift = under.shift,
                    back = row.slot == "top" ? VestBack : 0f,
                };
            });
            EditorUtility.SetDirty(data);
        }

        /// <summary>Винтовка, дробовики, гранатомёт и «Разряд» заряжаются по одному: пометка в самих стволах всех уровней.</summary>
        private static void Loading(HeroHandsData.Gun gun)
        {
            int found = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:WeaponData"))
            {
                var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(guid));
                if (!weapon || weapon.Family != gun.family) continue;
                found++;
                bool bolt = gun.cycle == HeroHandsData.Cycle.Bolt;
                if (weapon.loadsByOne == gun.one && weapon.boltAction == bolt) continue;
                weapon.loadsByOne = gun.one;
                weapon.boltAction = bolt;
                EditorUtility.SetDirty(weapon);
            }
            if (found == 0) Debug.LogError("Нет ствола семейства " + gun.family);
        }

        /// <summary>
        /// Отделить от ствола магазин, цевьё или затвор. Новые сетки id_body, id_mag, id_slide сделаны в Blender; грани,
        /// которые есть и в модели игры, берутся из неё — с её нормалями. То же снимается с сеток ствола под обвесы.
        /// </summary>
        private static void Split(HeroHandsData.Gun gun, string prefab, string parts, string prefix)
        {
            Mesh source = AssetDatabase.LoadAssetAtPath<GameObject>(prefab).GetComponent<MeshFilter>().sharedMesh;
            var all = new Faces(source);
            var gone = new List<Vector3>(); // середины граней, которых на стволе больше нет
            var added = new List<(Mesh, int)>();
            var marks = AssetDatabase.LoadAssetAtPath<WearMesh>(Folder + gun.id + "_cut.slwear");
            var made = AssetDatabase.LoadAssetAtPath<WearMesh>(Folder + gun.id + "_body.slwear");
            if (marks)
            {
                var magazine = new List<(Mesh, int)>();
                foreach (Vector3 mark in marks.mesh.vertices)
                {
                    int at = all.Find(mark);
                    if (at < 0) continue;
                    magazine.Add((source, at));
                    gone.Add(mark);
                }
                gun.magazine = Keep(Join(magazine), "Magazine_" + gun.id);
            }
            else if (made)
            {
                var own = new Faces(made.mesh);
                for (int i = 0; i < all.middle.Length; i++)
                {
                    if (own.Find(all.middle[i]) < 0) gone.Add(all.middle[i]);
                }
                for (int i = 0; i < own.middle.Length; i++)
                {
                    if (all.Find(own.middle[i]) < 0) added.Add((made.mesh, i));
                }
                gun.magazine = Detail(gun.id + "_mag", "Magazine_", source, all);
                gun.slider = Detail(gun.id + "_slide", "Slider_", source, all);
            }
            if (gone.Count + added.Count == 0) return;

            var bodies = new List<HeroHandsData.Variant> { Without(source, gone, added, "Gun_" + gun.id) };
            if (parts != null)
            {
                foreach (Mesh kit in Resources.LoadAll<Mesh>(parts))
                {
                    if (kit.name.StartsWith(prefix + "Body", StringComparison.Ordinal)) bodies.Add(Without(kit, gone, added, "Gun_" + gun.id + "_" + kit.name));
                }
            }
            gun.bodies = bodies.ToArray();
        }

        private static Mesh Detail(string file, string name, Mesh source, Faces all)
        {
            var made = AssetDatabase.LoadAssetAtPath<WearMesh>(Folder + file + ".slwear");
            if (!made) return null;
            var own = new Faces(made.mesh);
            var list = new List<(Mesh, int)>();
            for (int i = 0; i < own.middle.Length; i++)
            {
                int at = all.Find(own.middle[i]);
                list.Add(at >= 0 ? (source, at) : (made.mesh, i));
            }
            return Keep(Join(list), name + file);
        }

        private static HeroHandsData.Variant Without(Mesh source, List<Vector3> gone, List<(Mesh, int)> added, string name)
        {
            var faces = new Faces(source);
            var drop = new HashSet<int>();
            foreach (Vector3 middle in gone) drop.Add(faces.Find(middle));
            drop.Remove(-1);
            var list = new List<(Mesh, int)>();
            for (int i = 0; i < faces.middle.Length; i++)
            {
                if (!drop.Contains(i)) list.Add((source, i));
            }
            list.AddRange(added);
            Debug.Log($"{name}: снято {drop.Count} граней из {gone.Count}, добавлено {added.Count}, осталось {list.Count}");
            return new HeroHandsData.Variant { source = source, body = Keep(Join(list), name) };
        }

        /// <summary>Грани сетки по их серединам: так находятся одни и те же грани в двух файлах.</summary>
        private sealed class Faces
        {
            private const float Cell = .002f, Near = .0004f;
            public readonly Vector3[] middle;
            private readonly Dictionary<Vector3Int, List<int>> map = new Dictionary<Vector3Int, List<int>>();

            public Faces(Mesh mesh)
            {
                Vector3[] p = mesh.vertices;
                int[] t = mesh.triangles;
                middle = new Vector3[t.Length / 3];
                for (int i = 0; i < middle.Length; i++)
                {
                    middle[i] = (p[t[i * 3]] + p[t[i * 3 + 1]] + p[t[i * 3 + 2]]) / 3f;
                    Vector3Int key = Key(middle[i]);
                    if (!map.TryGetValue(key, out List<int> list)) map[key] = list = new List<int>();
                    list.Add(i);
                }
            }

            private static Vector3Int Key(Vector3 p) => Vector3Int.FloorToInt(p / Cell);

            public int Find(Vector3 p)
            {
                int best = -1;
                float least = Near * Near;
                Vector3Int low = Key(p - Vector3.one * Near), high = Key(p + Vector3.one * Near);
                for (int x = low.x; x <= high.x; x++)
                for (int y = low.y; y <= high.y; y++)
                for (int z = low.z; z <= high.z; z++)
                {
                    if (!map.TryGetValue(new Vector3Int(x, y, z), out List<int> list)) continue;
                    foreach (int i in list)
                    {
                        float d = (middle[i] - p).sqrMagnitude;
                        if (d >= least) continue;
                        least = d;
                        best = i;
                    }
                }
                return best;
            }
        }

        /// <summary>Сетка из граней разных сеток.</summary>
        private static Mesh Join(List<(Mesh mesh, int face)> faces)
        {
            var sources = new Dictionary<Mesh, (Vector3[] p, Vector3[] n, Vector2[] u, int[] t, Dictionary<int, int> at)>();
            var p = new List<Vector3>();
            var n = new List<Vector3>();
            var u = new List<Vector2>();
            var list = new List<int>();
            foreach ((Mesh mesh, int face) in faces)
            {
                if (!sources.TryGetValue(mesh, out var from))
                    sources[mesh] = from = (mesh.vertices, mesh.normals, mesh.uv, mesh.triangles, new Dictionary<int, int>());
                for (int k = 0; k < 3; k++)
                {
                    int v = from.t[face * 3 + k];
                    if (!from.at.TryGetValue(v, out int at))
                    {
                        from.at[v] = at = p.Count;
                        p.Add(from.p[v]);
                        n.Add(from.n[v]);
                        u.Add(from.u[v]);
                    }
                    list.Add(at);
                }
            }
            var joined = new Mesh();
            joined.SetVertices(p);
            joined.SetNormals(n);
            joined.SetUVs(0, u);
            joined.SetTriangles(list, 0);
            joined.RecalculateTangents();
            joined.RecalculateBounds();
            return joined;
        }

        // ---------- Гильзы ----------

        private static void BuildCasings()
        {
            var data = Asset<ShellCasings>("Assets/_Project/Resources/ShellCasings.asset");
            bool fresh = data.kinds.Length == 0;
            data.material = HeroMaterial("M_Casing", "casing", 64);
            data.material.renderQueue = 2501; // после силуэта героя, иначе он красит летящую гильзу синим
            if (data.material.HasProperty("_HeroMask")) data.material.SetFloat("_HeroMask", 0f);
            // В игре камера далеко: гильзы крупнее настоящих примерно в два с половиной раза
            data.kinds = new[]
            {
                new ShellCasings.Kind { kind = CasingKind.Pistol, mesh = Keep(Tube(.023f, .088f, 0f), "CasingPistol"), radius = .023f },
                new ShellCasings.Kind { kind = CasingKind.Rifle, mesh = Keep(Tube(.024f, .165f, .72f), "CasingRifle"), radius = .024f },
                new ShellCasings.Kind { kind = CasingKind.Shotgun, mesh = Keep(Shell(.032f, .150f), "CasingShotgun"), radius = .032f },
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
            for (int i = 0; i < data.guns.Length; i++)
            {
                // Гильза вылетает, когда цевьё или затвор отведены назад (HeroHands.Present)
                if (data.guns[i].family == "shotgun") data.guns[i].delay = .2f;
                if (data.guns[i].family == "rifle") data.guns[i].delay = .29f;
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
