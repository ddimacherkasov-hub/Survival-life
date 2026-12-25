using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using SurvivalLife.Items;
using SurvivalLife.Promo;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Survival Life → Promo Codes: придумывает коды. В проект попадают только отпечатки (<see cref="PromoBook"/>), сами коды
    /// дописываются в файл ВНЕ папки проекта: репозиторий открытый. Новые коды работают со следующей сборки игры.
    /// </summary>
    public class PromoCodesWindow : EditorWindow
    {
        private const string AssetPath = "Assets/_Project/Resources/" + PromoBook.ResourceName + ".asset";

        private int count = 10;
        private ItemData gift;
        private int giftCount = 1;
        private string lastDay = string.Empty;
        private string note = string.Empty;
        private string file;

        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        /// <summary>Рядом с папкой проекта, а не в ней.</summary>
        internal static string DefaultFile => Path.GetFullPath(Path.Combine(ProjectRoot, "..", "Survival-life-promo", "codes.txt"));

        [MenuItem("Survival Life/Promo Codes")]
        private static void OpenWindow() => GetWindow<PromoCodesWindow>("Подарочные коды");

        private void OnEnable()
        {
            file = DefaultFile;
            gift = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/_Project/Data/Items/I_Katana.asset");
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox("В проект записываются только отпечатки. Сами коды — в файл ниже, он вне проекта: в репозиторий, " +
                                    "в чат с посторонними и на скриншоты их не отправлять.", MessageType.Info);
            count = EditorGUILayout.IntSlider("Сколько кодов", count, 1, 100);
            gift = (ItemData)EditorGUILayout.ObjectField("Подарок", gift, typeof(ItemData), false);
            giftCount = Mathf.Max(1, EditorGUILayout.IntField("Штук", giftCount));
            lastDay = EditorGUILayout.TextField(new GUIContent("Последний день", "2027-03-31. Пусто — без срока"), lastDay);
            note = EditorGUILayout.TextField(new GUIContent("Партия (видна всем)", "Без имён людей: попадёт в репозиторий"), note);
            file = EditorGUILayout.TextField("Файл с кодами", file);
            using (new EditorGUI.DisabledScope(gift == null))
            {
                if (GUILayout.Button("Сделать коды", GUILayout.Height(32f)))
                {
                    try
                    {
                        Make(count, new[] { new ItemStack(gift, giftCount) }, lastDay.Trim(), note.Trim(), file);
                        EditorUtility.RevealInFinder(file);
                    }
                    catch (ArgumentException e)
                    {
                        EditorUtility.DisplayDialog("Подарочные коды", e.Message, "Понятно");
                    }
                }
            }
        }

        /// <summary>Коды дописываются в файл раньше, чем отпечатки — в проект: отпечаток без кода никому не нужен.</summary>
        internal static void Make(int count, IReadOnlyList<ItemStack> gifts, string lastDay, string note, string file)
        {
            file = Path.GetFullPath(file);
            if (file.StartsWith(ProjectRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("Файл с кодами внутри папки проекта: он уйдёт в открытый репозиторий. Выбери другое место.");
            }
            var entry = new PromoBook.Entry { lastDay = lastDay };
            if (lastDay.Length > 0 && PromoBook.IsExpired(entry, DateTime.Now))
            {
                throw new ArgumentException("Последний день пишется как 2027-03-31 и не может быть в прошлом.");
            }

            var book = AssetDatabase.LoadAssetAtPath<PromoBook>(AssetPath);
            if (book == null)
            {
                book = CreateInstance<PromoBook>();
                book.salt = RandomText(24);
                AssetDatabase.CreateAsset(book, AssetPath);
            }
            string giftText = string.Join(", ", gifts.Select(g => g.item.devName + (g.count > 1 ? " x" + g.count : string.Empty)));
            var lines = new StringBuilder();
            lines.AppendLine().AppendLine($"# {DateTime.Now:yyyy-MM-dd HH:mm} — {giftText}, срок: {(lastDay.Length > 0 ? lastDay : "без срока")} {note}".TrimEnd());
            for (int i = 0; i < count; i++)
            {
                string code = RandomText(PromoBook.CodeLength);
                book.entries.Add(new PromoBook.Entry
                {
                    print = book.PrintOf(code), lastDay = lastDay, note = note,
                    gifts = gifts.Select(g => new ItemStack(g.item, g.count)).ToList(),
                });
                lines.AppendLine(string.Join("-", Enumerable.Range(0, PromoBook.CodeLength / 4).Select(k => code.Substring(k * 4, 4))));
            }
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.AppendAllText(file, lines.ToString(), new UTF8Encoding(true));
            EditorUtility.SetDirty(book);
            AssetDatabase.SaveAssets();
            Debug.Log("[Promo] Готово кодов: " + count + ". Они в файле " + file);
        }

        private static string RandomText(int length)
        {
            var bytes = new byte[length];
            using (RandomNumberGenerator random = RandomNumberGenerator.Create())
            {
                random.GetBytes(bytes);
            }
            return new string(bytes.Select(b => PromoBook.Alphabet[b % PromoBook.Alphabet.Length]).ToArray()); // 256 делится на 32 ровно
        }
    }
}
