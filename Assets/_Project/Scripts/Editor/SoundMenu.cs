using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Собирает Resources/SoundLibrary.asset из файлов <c>Assets/_Project/Audio/&lt;Папка&gt;/&lt;звук&gt;_&lt;номер&gt;.ogg</c> (подойдут и .mp3, .wav).
    /// Положил новый файл (например shot_pistol_3.ogg) — запусти меню ещё раз, он добавится к звуку.
    /// Громкость, дистанции и паузы, поправленные в ассете руками, меню не трогает: пишет их только новым звукам.
    /// </summary>
    public static class SoundMenu
    {
        public const string AudioFolder = "Assets/_Project/Audio";
        private const string AssetPath = "Assets/_Project/Resources/SoundLibrary.asset";
        private const string WeaponFolder = "Assets/_Project/Data/Items/";
        private const string SkinFolder = "Assets/_Project/Data/Skins/";
        private static readonly Regex ClipName = new Regex(@"^(?<id>.+?)_(?<n>\d+)$");

        [MenuItem("Survival Life/Sound/Build Sound Library")]
        public static void Build()
        {
            var library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(AssetPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<SoundLibrary>();
                AssetDatabase.CreateAsset(library, AssetPath);
            }

            SortedDictionary<string, List<AudioClip>> found = FindClips(out Dictionary<string, string> folders);
            int added = 0;
            foreach (KeyValuePair<string, List<AudioClip>> pair in found)
            {
                SoundCue cue = library.cues.Find(c => c.id == pair.Key);
                if (cue == null)
                {
                    cue = NewCue(pair.Key, folders[pair.Key]);
                    library.cues.Add(cue);
                    added++;
                }
                cue.clips = pair.Value.ToArray();
            }
            foreach (SoundCue cue in library.cues.Where(c => !found.ContainsKey(c.id)))
            {
                cue.clips = new AudioClip[0];
                Debug.LogWarning("[Sound] Нет файлов для звука " + cue.id + " в " + AudioFolder);
            }
            library.cues.Sort((a, b) => string.CompareOrdinal(a.id, b.id));

            AddWeapon(library, "W_Pistol", "shot_pistol", "reload_pistol");
            AddWeapon(library, "W_UziDual", "shot_uzi", "reload_uzi");
            AddWeapon(library, "W_AssaultRifle", "shot_assault", "reload_assault");
            AddWeapon(library, "W_Rifle", "shot_rifle", "reload_rifle");
            AddWeapon(library, "W_Shotgun", "shot_shotgun", "reload_shotgun");
            AddWeapon(library, "W_CompactSmg", "shot_wasp", "reload_uzi");
            AddWeapon(library, "W_BattleRifle", "shot_scar", "reload_assault");
            AddWeapon(library, "W_CombatShotgun", "shot_combat", "reload_shotgun");
            AddWeapon(library, "W_ArcShotgun", "shot_arc", "reload_shotgun");
            AddWeapon(library, "W_NailRifle", "shot_rail", "reload_rifle");
            AddWeapon(library, "W_GrenadeLauncher", "shot_launcher", "reload_launcher");

            AddFigure(library, "Skin_fighter_1", "shot_assault");
            AddFigure(library, "Skin_fighter_2", "shot_assault");
            AddFigure(library, "Skin_fighter_3", "shot_shotgun");
            AddFigure(library, "Skin_fighter_4", "shot_shotgun");
            AddFigure(library, "Skin_tower_sniper", "shot_rifle");

            AddLocation(library, "farm_outskirts", "amb_farm", "step_grass", "far_crow", "far_dog", "far_moan", "far_twig");
            AddLocation(library, "junkyard", "amb_junkyard", "step_dirt", "far_metal", "far_creak", "far_crow", "far_dog", "far_moan");
            AddLocation(library, "meat_plant", "amb_meat_plant", "step_concrete", "far_chain", "far_metal", "far_drip", "far_moan");
            AddLocation(library, "hospital", "amb_hospital", "step_concrete", "far_drip", "far_creak", "far_whisper", "far_moan");
            AddLocation(library, "oil_depot", "amb_oil_depot", "step_concrete", "far_metal", "far_creak", "far_crow", "far_moan");
            AddLocation(library, "treatment_plant", "amb_treatment_plant", "step_concrete", "far_drip", "far_metal", "far_moan");
            AddLocation(library, "amusement_park", "amb_amusement_park", "step_dirt", "far_laugh", "far_creak", "far_whisper", "far_moan");
            AddLocation(library, "raider_camp", "amb_raider_camp", "step_dirt", "far_dog", "far_crow", "far_metal");
            AddLocation(library, "industrial_zone", "amb_oil_depot", "step_concrete", "far_metal", "far_chain", "far_creak", "far_drip", "far_moan");
            AddLocation(library, "military_sector", "amb_raider_camp", "step_concrete", "far_metal", "far_dog", "far_crow", "far_creak", "far_moan");
            AddLocation(library, "flooded_city", "amb_flooded_city", "step_concrete", "far_drip", "far_crow", "far_creak", "far_metal", "far_moan");
            AddLocation(library, "science_complex", "amb_science_complex", "step_concrete", "far_metal", "far_creak", "far_crow", "far_moan");
            AddFloor(library, 1, "amb_lab_deep", "far_metal", "far_chain", "far_creak");
            AddFloor(library, 2, "amb_lab_deep", "far_whisper", "far_creak", "far_moan");
            AddFloor(library, 3, "amb_lab_deep", "far_whisper", "far_knock", "far_moan", "far_drip");
            AddFloor(library, 4, "amb_lab_wet", "far_knock", "far_drip", "far_metal", "far_moan");
            AddFloor(library, 5, "amb_lab_hall", "far_knock", "far_whisper");
            if (string.IsNullOrEmpty(library.baseCamp.ambience))
            {
                library.baseCamp = new LocationSound
                {
                    ambience = "amb_base_day", steps = "step_dirt", far = new[] { "far_bird", "far_crow", "far_dog", "far_twig" },
                    farPause = new Vector2(12f, 30f),
                };
            }

            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log("[Sound] Библиотека звуков готова: звуков " + library.cues.Count + " (новых " + added + "), файлов " +
                      found.Sum(p => p.Value.Count) + ". Настройка — " + AssetPath, library);
        }

        /// <summary>Каких звуков, которые зовёт код, нет в библиотеке.</summary>
        [MenuItem("Survival Life/Sound/Check Sounds")]
        public static void Check()
        {
            var library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(AssetPath);
            if (library == null)
            {
                Debug.LogError("[Sound] Нет " + AssetPath + " — сначала Survival Life → Sound → Build Sound Library.");
                return;
            }
            // Имена звуков — строки вида "zombie_idle" в коде и в самой библиотеке
            var used = new SortedSet<string>();
            foreach (string file in Directory.GetFiles("Assets/_Project/Scripts/Audio", "*.cs"))
            {
                foreach (Match m in Regex.Matches(File.ReadAllText(file),
                             "\"((?:shot|reload|weapon|dry|throw|explosion|flame|hit|body|stomp|acid|punch|step|zombie|brute|larva|spit|bag|" +
                             "hero|raider|chainsaw|slash|bat|axe|nails|saw|heartbeat|heal|pickup|crate|rummage|exit|switch|valve|gate|steam|siren|car|fence|march|loop|build|quest|" +
                             "radio|trader|night|dawn|ui|far|amb|music)(?:_[a-z_]+)?)\""))
                {
                    used.Add(m.Groups[1].Value);
                }
            }
            used.ExceptWith(new[] { "brute", "larva", "zombie", "raider" }); // это id зомби и вид врага, не звуки
            foreach (string ground in StepGround.Names)
            {
                used.Add("step_" + ground);
                used.Add("step_zombie_" + ground);
                used.Add("step_raider_" + ground);
            }
            foreach (WeaponSound w in library.weapons)
            {
                used.Add(w.shot);
                used.Add(w.reload);
            }
            used.UnionWith(library.figures.Select(f => f.shot));
            foreach (LocationSound l in library.locations.Append(library.baseCamp))
            {
                used.Add(l.ambience);
                used.Add(l.steps);
                used.UnionWith(l.far);
            }
            foreach (string boss in new[] { "brute", "butcher", "screamer", "pyro", "matriarch", "ringmaster", "sorvanets", "watchman", "seven", "ferryman", "captain", "eight" })
            {
                used.UnionWith(new[] { "awake", "rage", "voice", "death" }.Select(s => "boss_" + boss + "_" + s));
            }
            used.UnionWith(new[] { "whip", "grab", "bite", "spit", "chorus", "lunge", "stun", "drink", "head", "hale", "crawl" }.Select(s => "boss_eight_" + s));
            used.UnionWith(new[] { "flare_shot", "boat_horn", "dock_bell", "flood_rush", "net_pull", "pipe_knock", "probe_beep" }); // «Список Элиаса», щуп «Семи имён»
            used.UnionWith(new[] { "truck_start", "truck_stall", "truck_horn", "apc_horn", "gate_big", "barricade_drag", "wagon_knock", "mic_on", "call_name", "weapon_drop", "lamp_on", "guard_whistle", "tag_chain" }); // «Ночная смена» и «Семь имён»
            string[] missing = used.Where(id => library.Find(id) == null).ToArray();
            if (missing.Length > 0)
            {
                Debug.LogWarning("[Sound] Нет звуков: " + string.Join(", ", missing), library);
            }
            else
            {
                Debug.Log("[Sound] Все звуки на месте: проверено " + used.Count, library);
            }
        }

        private static SortedDictionary<string, List<AudioClip>> FindClips(out Dictionary<string, string> folders)
        {
            var result = new SortedDictionary<string, List<AudioClip>>(System.StringComparer.Ordinal);
            folders = new Dictionary<string, string>();
            foreach (string path in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioFolder })
                         .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, System.StringComparer.Ordinal))
            {
                Match match = ClipName.Match(Path.GetFileNameWithoutExtension(path));
                if (!match.Success)
                {
                    Debug.LogWarning("[Sound] Имя файла должно быть вида звук_1.ogg: " + path);
                    continue;
                }
                string id = match.Groups["id"].Value;
                if (!result.TryGetValue(id, out List<AudioClip> clips))
                {
                    result[id] = clips = new List<AudioClip>();
                    folders[id] = Path.GetFileName(Path.GetDirectoryName(path));
                }
                clips.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(path));
            }
            return result;
        }

        private static void AddWeapon(SoundLibrary library, string asset, string shot, string reload)
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponFolder + asset + ".asset");
            if (weapon == null)
            {
                Debug.LogWarning("[Sound] Нет оружия " + WeaponFolder + asset + ".asset");
                return;
            }
            if (library.weapons.All(w => w.weapon != weapon))
            {
                library.weapons.Add(new WeaponSound { weapon = weapon, shot = shot, reload = reload });
            }
        }

        private static void AddFigure(SoundLibrary library, string asset, string shot)
        {
            var skin = AssetDatabase.LoadAssetAtPath<CharacterSkin>(SkinFolder + asset + ".asset");
            if (skin == null)
            {
                Debug.LogWarning("[Sound] Нет модели " + SkinFolder + asset + ".asset");
                return;
            }
            if (library.figures.All(f => f.skin != skin))
            {
                library.figures.Add(new FigureSound { skin = skin, shot = shot });
            }
        }

        private static void AddLocation(SoundLibrary library, string id, string ambience, string steps, params string[] far)
        {
            if (library.ForLocation(id) == null)
            {
                library.locations.Add(new LocationSound { locationId = id, ambience = ambience, steps = steps, far = far });
            }
        }

        /// <summary>Этаж под «Карьером-4»: свой фон, дождя и ночи наверху не слышно.</summary>
        private static void AddFloor(SoundLibrary library, int number, string ambience, params string[] far)
        {
            string id = SoundScene.FloorPrefix + number;
            if (library.ForLocation(id) == null)
            {
                AddLocation(library, id, ambience, "step_concrete", far);
                library.ForLocation(id).indoors = true;
            }
        }

        // ---------- Значения для новых звуков ----------

        private static SoundCue NewCue(string id, string folder)
        {
            var cue = new SoundCue { id = id };
            switch (folder)
            {
                case "Weapons": Set(cue, 0.75f, 6f, 40f, 0.03f, 5, 40); cue.replaceOldest = id.StartsWith("shot_"); break;
                case "Impacts": Set(cue, 0.55f, 5f, 28f, 0.04f, 4, 150); break;
                case "Steps": Set(cue, 0.75f, 5f, 22f, 0.12f, 2, 170); break;
                case "Zombies": Set(cue, 0.75f, 4f, 24f, 0.12f, 3, 120); break;
                case "Bosses": Set(cue, 0.9f, 9f, 45f, 0.5f, 2, 10); break;
                case "People": Set(cue, 0.7f, 6f, 30f, 0.25f, 2, 60); break;
                case "World": Set(cue, 0.7f, 6f, 32f, 0.06f, 3, 80); break;
                case "Loops": Set(cue, 0.5f, 3f, 18f, 0f, 2, 100); break;
                case "Base": Set(cue, 0.7f, 8f, 35f, 0.2f, 2, 90); break;
                case "UI": Set(cue, 0.9f, 1f, 2f, 0.04f, 2, 0); cue.spatial = false; break;
                case "Ambience": Set(cue, 0.55f, 6f, 26f, 1f, 1, 160); cue.channel = VolumeChannel.Ambient; break;
                case "Music": Set(cue, 0.5f, 1f, 2f, 0f, 1, 0); cue.channel = VolumeChannel.Music; break;
            }
            if (folder == "Music" || folder == "UI" || id.StartsWith("amb_"))
            {
                cue.spatial = false;
                cue.pitch = Vector2.one;
            }

            // Кому общие значения папки не подходят
            switch (id)
            {
                case "shot_uzi": cue.volume = 0.6f; cue.cooldown = 0.04f; break;
                case "shot_assault": cue.volume = 0.65f; break;
                case "shot_wasp": cue.volume = 0.55f; cue.cooldown = 0.04f; break;
                case "shot_scar": cue.volume = 0.75f; break;
                case "shot_combat": case "shot_arc": case "shot_rail": case "shot_launcher": cue.volume = 0.85f; cue.priority = 30; break;
                case "rail_charge": cue.volume = 0.5f; cue.pitch = Vector2.one; break;
                case "rail_hold": cue.volume = 0.32f; cue.pitch = Vector2.one; break;
                case "rail_ready": cue.volume = 0.6f; cue.pitch = Vector2.one; cue.priority = 30; break;
                case "shot_shotgun": case "shot_rifle": case "shot_sks": cue.volume = 0.85f; cue.priority = 30; break;
                case "arc_jump": case "arc_full": cue.volume = 0.7f; cue.priority = 40; break;
                case "shot_turret": cue.volume = 0.45f; cue.cooldown = 0.06f; cue.maxVoices = 4; break;
                case "flame_shot": cue.volume = 0.45f; cue.cooldown = 0.35f; cue.maxVoices = 2; break;
                case "explosion": cue.volume = 1f; cue.minDistance = 12f; cue.maxDistance = 60f; cue.priority = 5; cue.maxVoices = 3; break;
                case "weapon_swap": case "dry_fire": case "throw": cue.volume = 0.5f; cue.priority = 70; break;
                case "slash_swing": case "bat_swing": case "axe_swing": cue.volume = 0.35f; cue.priority = 60; break;
                // Попадание главнее свиста и мотора
                case "axe_hit": case "nails_hit": case "bat_hit": case "slash_hit": cue.volume = 1f; cue.priority = 45; break;
                case "saw_hit": cue.volume = 0.7f; cue.priority = 45; break;
                case "loop_chainsaw_cut": cue.volume = 0.4f; break;
                case "stomp": cue.volume = 0.9f; cue.minDistance = 9f; cue.maxDistance = 45f; cue.priority = 15; break;
                case "acid_geyser": cue.minDistance = 7f; break;
                case { } when id.StartsWith("step_zombie_"):
                    Set(cue, 0.75f, 2.5f, 22f, 0f, 6, 190); cue.pitch = new Vector2(0.92f, 1.08f); break;
                case { } when id.StartsWith("step_raider_"):
                    Set(cue, 0.75f, 2.5f, 26f, 0f, 6, 185); cue.pitch = new Vector2(0.95f, 1.06f); break;
                case "step_larva": Set(cue, 0.6f, 2f, 16f, 0f, 6, 190); cue.pitch = new Vector2(0.9f, 1.12f); break;
                case "boss_eight_crawl": Set(cue, 0.6f, 7f, 32f, 0.3f, 2, 50); break;
                case "boss_eight_voice": cue.maxVoices = 1; break;
                case "boss_eight_chorus": case "boss_eight_drink": cue.pitch = Vector2.one; cue.maxVoices = 1; break; // длина совпадает с замахом
                case "boss_eight_whip": case "boss_eight_spit": cue.pitch = new Vector2(0.98f, 1.02f); break;
                case "step_boss": cue.volume = 0.6f; cue.minDistance = 7f; cue.maxDistance = 32f; cue.priority = 50; break;
                case "zombie_idle": case "brute_idle": case "larva_idle": cue.volume = 0.7f; cue.cooldown = 0.5f; cue.priority = 180; break;
                case "roadman_idle": cue.volume = 0.9f; cue.minDistance = 7f; cue.maxDistance = 34f; cue.cooldown = 1f; cue.priority = 60; break;
                case "roadman_roar": cue.volume = 1f; cue.minDistance = 12f; cue.maxDistance = 50f; cue.cooldown = 1f; cue.maxVoices = 1; cue.priority = 8; break;
                case "plane": case "roadman_far": cue.spatial = false; cue.pitch = Vector2.one; cue.volume = 0.8f; cue.cooldown = 1f;
                    cue.maxVoices = 1; cue.priority = 10; break;
                case "flare_shot": cue.volume = 0.9f; cue.minDistance = 10f; cue.maxDistance = 45f; cue.maxVoices = 1; cue.pitch = new Vector2(0.98f, 1.02f); cue.priority = 20; break;
                case "boat_horn": case "dock_bell": case "flood_rush": Set(cue, 0.8f, 12f, 60f, 1f, 1, 25); cue.pitch = Vector2.one; break;
                case "pipe_knock": Set(cue, 0.75f, 7f, 32f, 1f, 1, 40); break; // по нему ищут Лукаса
                case "probe_beep": Set(cue, 0.5f, 8f, 30f, 0f, 2, 40); cue.pitch = Vector2.one; break; // высоту задаёт щуп
                case "truck_horn": case "apc_horn": case "gate_big": case "mic_on": case "call_name": Set(cue, 0.85f, 12f, 60f, 1f, 1, 25); cue.pitch = Vector2.one; break;
                case "truck_start": case "truck_stall": case "barricade_drag": Set(cue, 0.8f, 9f, 45f, 0.5f, 1, 35); cue.pitch = new Vector2(0.97f, 1.03f); break;
                case "guard_whistle": Set(cue, 0.7f, 9f, 40f, 1.5f, 1, 30); cue.pitch = new Vector2(0.96f, 1.04f); break;
                case "wagon_knock": Set(cue, 0.7f, 5f, 22f, 1f, 1, 45); break; // три ровных удара: там люди
                case "weapon_drop": Set(cue, 0.7f, 6f, 30f, 0.1f, 3, 60); break;
                case "lamp_on": Set(cue, 0.6f, 12f, 60f, 1f, 1, 60); cue.pitch = Vector2.one; break;
                case "tag_chain": cue.spatial = false; cue.volume = 0.6f; cue.cooldown = 0.3f; cue.maxVoices = 1; break;
                case "loop_truck": Set(cue, 0.55f, 6f, 45f, 0f, 1, 80); break;
                case "loop_boat": Set(cue, 0.55f, 6f, 48f, 0f, 1, 90); break;
                case "supply_land": cue.volume = 1f; cue.minDistance = 10f; cue.maxDistance = 45f; cue.priority = 15; break;
                case "zombie_alert": cue.cooldown = 0.35f; cue.priority = 90; break;
                case "hero_hurt": case "hero_death": cue.cooldown = 0.45f; cue.maxVoices = 1; cue.priority = 20; break;
                case "heartbeat": cue.volume = 0.6f; cue.pitch = Vector2.one; cue.priority = 25; break;
                case "pickup": cue.volume = 0.5f; cue.cooldown = 0.08f; break;
                case "exit_tick": cue.volume = 0.5f; cue.pitch = Vector2.one; break;
                case "exit_done": case "quest_done": case "quest_new": case "dawn": case "build_done": cue.pitch = Vector2.one; break;
                case "siren": case "march": cue.volume = 0.9f; cue.minDistance = 14f; cue.maxDistance = 70f; cue.pitch = Vector2.one;
                    cue.cooldown = 2f; cue.maxVoices = 1; cue.priority = 20; break;
                // «Последний рубеж»: своих файлов может не быть, тогда играют запасные (SoundPlayer.PlayFirst)
                case "stand_radio_voice": case "stand_radio_voice_ru": case "stand_radio_voice_uk": case "stand_radio_voice_en":
                case "stand_siren": case "stand_wave": case "stand_breather": case "stand_victory": case "stand_defeat":
                    cue.spatial = false; cue.pitch = Vector2.one; cue.volume = 0.9f; cue.cooldown = 1f; cue.maxVoices = 1; cue.priority = 8; break;
                case "stand_boss_roar": Set(cue, 1f, 14f, 70f, 1f, 1, 6); cue.pitch = new Vector2(0.97f, 1.03f); break;
                case "car_alarm": cue.volume = 0.6f; cue.minDistance = 8f; cue.maxDistance = 45f; cue.priority = 30; break;
                case "loop_generator": case "loop_conveyor": cue.volume = 0.45f; cue.minDistance = 4f; cue.maxDistance = 22f; break;
                case "ui_level_up": cue.volume = 0.8f; break;
                case "music_battle": case "music_boss": cue.volume = 0.55f; break;
            }
            return cue;
        }

        private static void Set(SoundCue cue, float volume, float near, float far, float cooldown, int voices, int priority)
        {
            cue.volume = volume;
            cue.minDistance = near;
            cue.maxDistance = far;
            cue.cooldown = cooldown;
            cue.maxVoices = voices;
            cue.priority = priority;
        }
    }

    /// <summary>
    /// Настройки импорта звуков под телефон. Ставятся один раз, при первом появлении файла; дальше их можно менять в Unity.
    /// Музыка и фон читаются с диска потоком, короткие звуки распакованы в памяти (не грузят процессор), длинные — сжаты.
    /// </summary>
    public class SoundImport : AssetPostprocessor
    {
        private const long ShortFile = 14 * 1024;

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(SoundMenu.AudioFolder + "/") || !assetImporter.importSettingsMissing)
            {
                return;
            }
            var importer = (AudioImporter)assetImporter;
            bool stereo = assetPath.Contains("/Music/") || Path.GetFileName(assetPath).StartsWith("amb_");
            importer.forceToMono = !stereo;
            importer.loadInBackground = true; // запуск игры не ждёт, пока распакуются все звуки
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = stereo ? 0.45f : 0.55f;
            settings.loadType = stereo ? AudioClipLoadType.Streaming
                : new FileInfo(assetPath).Length < ShortFile ? AudioClipLoadType.DecompressOnLoad
                : AudioClipLoadType.CompressedInMemory;
            importer.defaultSampleSettings = settings;
        }
    }
}
