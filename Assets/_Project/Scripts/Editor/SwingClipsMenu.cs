using System.Collections.Generic;
using System.IO;
using System.Linq;
using SurvivalLife.Combat;
using SurvivalLife.Items;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Готовые анимации ударов: ставит клипы в оружие (ME_….attacks). FBX кладём в Art/Animations/SwingsLocal — эта папка не
    /// попадает в репозиторий, потому что клипы Mixamo раздавать нельзя; что раздавать можно (CC0) — в Art/Animations/Swings.
    /// Новый удар: файл + строка в таблице Swings. Кадры записи — 60 в секунду. У кого файлов нет, у того взмах из кода.
    /// </summary>
    public static class SwingClipsMenu
    {
        private const string LocalFolder = ModelImportRules.AnimationsRoot + "SwingsLocal";
        private const string SharedFolder = ModelImportRules.AnimationsRoot + "Swings";
        private const float Fps = 60f;

        private struct Swing
        {
            public string Item, File;
            public MeleeAttackUse Use;
            public float Start, End, Speed, Damage, Arc, Cooldown;
            public float[] Hits; // кадры
        }

        /// <summary>
        /// Топор: Mixamo «Standing Melee Attack Downward», «Combo Attack Ver. 3», «Attack 360 High». Урон в секунду по одному
        /// врагу у всех как у прежнего удара: 90 за 1,35 с.
        /// Катана: два разных «Great Sword Slash» по очереди: косой сверху; оборот с ударом и сразу второй сверху. Тоже как раньше: 46 за 0,5 с.
        /// </summary>
        private static Swing[] Swings() => new[]
        {
            new Swing { Item = "fire_axe", File = "fire_axe_1", Use = MeleeAttackUse.First, Start = 8, Hits = new[] { 50f }, End = 98, Speed = 1.67f, Damage = 1f, Arc = 170f, Cooldown = 1.35f },
            new Swing { Item = "fire_axe", File = "fire_axe_2", Use = MeleeAttackUse.Chain, Start = 20, Hits = new[] { 61f, 98f }, End = 146, Speed = 1.6f, Damage = 0.67f, Arc = 170f, Cooldown = 1.8f },
            new Swing { Item = "fire_axe", File = "fire_axe_3", Use = MeleeAttackUse.Surrounded, Start = 12, Hits = new[] { 62f }, End = 112, Speed = 1.75f, Damage = 1f, Arc = 360f, Cooldown = 1.35f },
            new Swing { Item = "katana", File = "katana_1", Use = MeleeAttackUse.First, Start = 19, Hits = new[] { 36f }, End = 60, Speed = 1.5f, Damage = 1f, Arc = 140f, Cooldown = 0.5f },
            new Swing { Item = "katana", File = "katana_2", Use = MeleeAttackUse.Chain, Start = 8, Hits = new[] { 45f, 84f }, End = 98, Speed = 1.7f, Damage = 1f, Arc = 140f, Cooldown = 1f },
            // Биты: из «Combo Attack Ver. 3» взмах справа и отдельно обратный слева, одной рукой
            new Swing { Item = "bat", File = "fire_axe_2", Use = MeleeAttackUse.First, Start = 39, Hits = new[] { 60f }, End = 84, Speed = 1.45f, Damage = 1f, Arc = 130f, Cooldown = 0.8f },
            new Swing { Item = "bat", File = "fire_axe_2", Use = MeleeAttackUse.Chain, Start = 78, Hits = new[] { 98f }, End = 121, Speed = 1.4f, Damage = 1f, Arc = 130f, Cooldown = 0.8f },
            new Swing { Item = "bat_nails", File = "fire_axe_2", Use = MeleeAttackUse.First, Start = 39, Hits = new[] { 60f }, End = 84, Speed = 1.45f, Damage = 1f, Arc = 130f, Cooldown = 0.8f },
            new Swing { Item = "bat_nails", File = "fire_axe_2", Use = MeleeAttackUse.Chain, Start = 78, Hits = new[] { 98f }, End = 121, Speed = 1.4f, Damage = 1f, Arc = 130f, Cooldown = 0.8f },
        };

        [MenuItem("Survival Life/Weapons/Setup Swing Clips")]
        public static void Setup()
        {
            Directory.CreateDirectory(LocalFolder);
            AssetDatabase.Refresh();
            var items = AssetDatabase.FindAssets("t:ItemData")
                .Select(g => AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(i => i != null && i.melee != null).ToDictionary(i => i.id, i => i.melee);
            items["bat"] = Resources.Load<MeleeWeaponData>("Melee/Bat");
            var report = new List<string>();
            foreach (IGrouping<string, Swing> group in Swings().GroupBy(s => s.Item))
            {
                var attacks = new List<MeleeAttack>();
                foreach (Swing swing in group)
                {
                    AnimationClip clip = Import(swing.File, report);
                    if (clip != null)
                    {
                        attacks.Add(new MeleeAttack
                        {
                            name = clip.name, use = swing.Use, clip = clip, clipStart = swing.Start / Fps,
                            clipHits = swing.Hits.Select(h => h / Fps).ToArray(), clipEnd = swing.End / Fps,
                            speed = swing.Speed, damage = swing.Damage, arc = swing.Arc, cooldown = swing.Cooldown,
                        });
                    }
                }
                if (attacks.Count == group.Count()) // не хватает файлов — в ассете ничего не трогаем
                {
                    items[group.Key].attacks = attacks.ToArray();
                    EditorUtility.SetDirty(items[group.Key]);
                    report.Add(group.Key + ": ударов " + attacks.Count);
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Weapons] Клипы ударов: " + string.Join("; ", report));
        }

        private struct Cut
        {
            public string File, Name;
            public int First, Last;
            public bool Mirror; // замах левой вместо правой
        }

        /// <summary>
        /// Удары боссов из записей живых движений. Седьмой: обеими руками сверху («Great Sword Slash») и бросок цепи левой
        /// («Standing Melee Attack Downward» в зеркале). Паромщик: веслом сбоку и сверху, обеими руками (OarHold).
        /// </summary>
        private static readonly Cut[] BossCuts =
        {
            new Cut { File = "katana_1", Name = "Seven_Slam", First = 6, Last = 72 },
            new Cut { File = "fire_axe_1", Name = "Seven_Lash", First = 8, Last = 112, Mirror = true },
            new Cut { File = "fire_axe_2", Name = "Ferry_Sweep", First = 20, Last = 78 },
            new Cut { File = "katana_1", Name = "Ferry_Slam", First = 6, Last = 72 },
        };

        /// <summary>Клип босса по имени; null — файлов с записями нет, босс берёт запасной клип.</summary>
        internal static AnimationClip BossClip(string name)
        {
            string file = BossCuts.First(b => b.Name == name).File;
            string path = new[] { LocalFolder, SharedFolder }.Select(f => f + "/" + file + ".fbx").FirstOrDefault(File.Exists);
            if (path == null)
            {
                return null;
            }
            AnimationClip Find() => AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => c.name == name);
            Import(file, new List<string>());
            return Find();
        }

        private static AnimationClip Import(string file, List<string> report)
        {
            string path = new[] { LocalFolder, SharedFolder }.Select(f => f + "/" + file + ".fbx").FirstOrDefault(File.Exists);
            if (path == null)
            {
                report.Add(file + ": нет файла");
                return null;
            }
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation c in clips)
            {
                // Шаги и повороты клипа остаются в позе: героя по земле двигает игра
                c.name = file;
                c.loopTime = false;
                c.rotationOffset = 180f; // после смены осей (ModelImportRules) клип смотрит назад
                c.lockRootRotation = c.lockRootHeightY = c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = c.keepOriginalPositionY = c.keepOriginalPositionXZ = true;
            }
            // Куски тех же записей для боссов: своё имя, свои кадры, смотрят вперёд
            string take = clips[0].takeName;
            importer.clipAnimations = clips.Concat(BossCuts.Where(b => b.File == file).Select(b => new ModelImporterClipAnimation
            {
                name = b.Name, takeName = take, firstFrame = b.First, lastFrame = b.Last, mirror = b.Mirror, loopTime = false, rotationOffset = 180f,
                lockRootRotation = true, lockRootHeightY = true, lockRootPositionXZ = true,
                keepOriginalOrientation = true, keepOriginalPositionY = true, keepOriginalPositionXZ = true,
            })).ToArray();
            importer.SaveAndReimport();
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).OrderByDescending(c => c.length).FirstOrDefault();
            if (clip == null || !clip.isHumanMotion)
            {
                report.Add(file + ": НЕ ПОДОШЁЛ, нет гуманоидного клипа");
                return null;
            }
            report.Add(file + " " + clip.length.ToString("0.00") + " с");
            return clip;
        }
    }
}
