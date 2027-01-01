using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using SurvivalLife.Localization;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Переводы (этап 10Б). Русский — источник, в Loc.cs. Остальные языки —
    /// Assets/_Project/Resources/Localization/&lt;язык&gt;.txt: «ключ&lt;TAB&gt;текст», \n — перенос строки.
    /// Check Translations — чего не хватает, что лишнее, где не совпадают {0}/{1}.
    /// Export Missing — недостающие строки с русским текстом в Tools/Localization/missing_&lt;язык&gt;.txt (перевести и вставить).
    /// </summary>
    public static class LocalizationMenu
    {
        private const string Folder = "Assets/_Project/Resources/Localization";
        private static string[] Languages => Array.FindAll(Loc.Languages, lang => lang != "ru");
        private static Regex Placeholder => new Regex(@"\{\d+(:[^}]*)?\}");

        [MenuItem("Survival Life/Localization/Check Translations")]
        public static void Check()
        {
            var report = new StringBuilder();
            foreach (string lang in Languages)
            {
                Dictionary<string, string> table = Load(lang);
                int missing = 0, broken = 0, extra = 0;
                var lines = new StringBuilder();
                foreach (KeyValuePair<string, string> pair in Loc.Russian)
                {
                    if (!table.TryGetValue(pair.Key, out string translated) || string.IsNullOrEmpty(translated))
                    {
                        missing++;
                        if (missing <= 15)
                        {
                            lines.AppendLine("  нет: " + pair.Key);
                        }
                        continue;
                    }
                    if (!SamePlaceholders(pair.Value, translated))
                    {
                        broken++;
                        lines.AppendLine("  {0} не совпадают: " + pair.Key);
                    }
                }
                foreach (string key in table.Keys)
                {
                    if (!Loc.Russian.ContainsKey(key))
                    {
                        extra++;
                        lines.AppendLine("  лишний (нет в Loc.cs): " + key);
                    }
                }
                report.AppendLine($"[{lang}] строк {Loc.Russian.Count}: переведено {Loc.Russian.Count - missing}, нет {missing}, " +
                                  $"ошибок {{0}} {broken}, лишних {extra}");
                report.Append(lines);
            }
            Debug.Log("[Localization]\n" + report);
        }

        [MenuItem("Survival Life/Localization/Export Missing Keys")]
        public static void ExportMissing()
        {
            Directory.CreateDirectory("Tools/Localization");
            foreach (string lang in Languages)
            {
                Dictionary<string, string> table = Load(lang);
                var sb = new StringBuilder();
                sb.AppendLine("# Недостающие строки (" + lang + "): справа — русский, заменить переводом и вставить в " + Folder + "/" + lang + ".txt");
                int count = 0;
                foreach (KeyValuePair<string, string> pair in Loc.Russian)
                {
                    if (!table.TryGetValue(pair.Key, out string translated) || string.IsNullOrEmpty(translated))
                    {
                        sb.Append(pair.Key).Append('\t').AppendLine(Loc.Escape(pair.Value));
                        count++;
                    }
                }
                string path = "Tools/Localization/missing_" + lang + ".txt";
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
                Debug.Log($"[Localization] {lang}: недостающих {count} → {path}");
            }
        }

        private static Dictionary<string, string> Load(string lang)
        {
            string path = Folder + "/" + lang + ".txt";
            return File.Exists(path) ? Loc.Parse(File.ReadAllText(path)) : new Dictionary<string, string>();
        }

        private static bool SamePlaceholders(string a, string b)
        {
            var left = new List<string>();
            var right = new List<string>();
            foreach (Match m in Placeholder.Matches(a))
            {
                left.Add(m.Value);
            }
            foreach (Match m in Placeholder.Matches(b))
            {
                right.Add(m.Value);
            }
            left.Sort();
            right.Sort();
            return string.Join(",", left) == string.Join(",", right);
        }
    }
}
