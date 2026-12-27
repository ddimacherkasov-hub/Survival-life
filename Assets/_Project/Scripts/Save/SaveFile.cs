using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace SurvivalLife.Save
{
    /// <summary>
    /// Файл сохранения с запасной копией. Рядом с <c>имя.json</c> лежит <c>имя.json.bak</c> — прошлая запись: если основной
    /// файл не читается (телефон сел посреди записи), игра откроется с неё. Когда не читается ничего, испорченный файл
    /// остаётся как <c>.broken</c>, чтобы новая игра его не затёрла.
    /// </summary>
    public static class SaveFile
    {
        private const string Temp = ".tmp";
        private const string Backup = ".bak";
        private const string Broken = ".broken";
        private const string Lost = ".lost";

        public static bool Exists(string path) => File.Exists(path) || File.Exists(path + Temp) || File.Exists(path + Backup);

        /// <summary>Запись есть или была, но отложена как испорченная. Спрашивать, когда <see cref="Read{T}"/> вернул null.</summary>
        public static bool IsDamaged(string path) => Exists(path) || File.Exists(path + Broken);

        /// <summary>Освободить место для новой игры, а нечитаемые файлы сохранить рядом как <c>.lost</c>: вдруг их удастся починить.</summary>
        public static void PutAside(string path)
        {
            foreach (string file in new[] { path, path + Temp, path + Backup, path + Broken })
            {
                if (File.Exists(file))
                {
                    File.Delete(file + Lost);
                    File.Move(file, file + Lost);
                }
            }
        }

        /// <summary>Записать во временный файл, прошлую запись сделать запасной, подменить. Ошибки диска — исключением.</summary>
        public static void Write(string path, string json)
        {
            using (var stream = new FileStream(path + Temp, FileMode.Create, FileAccess.Write))
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(json);
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true); // на диск, а не в память системы: иначе при отключении питания файл бывает пустым
            }
            if (File.Exists(path))
            {
                File.Delete(path + Backup);
                File.Move(path, path + Backup);
            }
            File.Move(path + Temp, path);
        }

        /// <summary>
        /// Прочитать: основной файл, недописанная замена, запасная копия — первый, который разобрался и прошёл проверку.
        /// null — сохранения нет или не читается ничего.
        /// </summary>
        public static T Read<T>(string path, Func<T, bool> isValid) where T : class
        {
            foreach (string file in new[] { path, path + Temp, path + Backup })
            {
                if (!File.Exists(file))
                {
                    continue;
                }
                try
                {
                    var data = JsonUtility.FromJson<T>(File.ReadAllText(file));
                    if (data != null && isValid(data))
                    {
                        if (file != path)
                        {
                            Debug.LogWarning("[SaveFile] Основной файл не прочитан, взята копия: " + file);
                            KeepBroken(path);
                        }
                        return data;
                    }
                    Debug.LogError("[SaveFile] Файл пустой или испорчен: " + file);
                }
                catch (Exception e)
                {
                    Debug.LogError("[SaveFile] Не удалось прочитать " + file + ": " + e.Message);
                }
            }
            KeepBroken(path);
            return null;
        }

        /// <summary>
        /// Новая игра: удалить и запасную копию, иначе старый лагерь вернулся бы из неё. И отложенную испорченную, иначе
        /// пустой слот считался бы повреждённым.
        /// </summary>
        public static void Delete(string path)
        {
            foreach (string file in new[] { path, path + Temp, path + Backup, path + Broken })
            {
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }
        }

        /// <summary>Отложить нечитаемый файл: иначе следующая запись сделала бы его запасной копией вместо хорошей.</summary>
        private static void KeepBroken(string path)
        {
            if (!File.Exists(path))
            {
                return;
            }
            try
            {
                File.Delete(path + Broken);
                File.Move(path, path + Broken);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveFile] Не удалось отложить испорченный файл: " + e.Message);
            }
        }
    }
}
