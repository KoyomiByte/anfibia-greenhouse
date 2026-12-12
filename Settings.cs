using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Invernadero
{
    // Recuerda el último puerto y el último perfil en %AppData%\AnfibiaGreenhouse\ajustes.txt
    internal static class AppSettings
    {
        static readonly string Dir =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AnfibiaGreenhouse");
        static readonly string FilePath = Path.Combine(Dir, "ajustes.txt");
        static readonly Dictionary<string, string> data = new Dictionary<string, string>();

        public static void Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (string l in File.ReadAllLines(FilePath))
                {
                    int i = l.IndexOf('=');
                    if (i > 0) data[l.Substring(0, i)] = l.Substring(i + 1);
                }
            }
            catch { }
        }

        public static string Get(string key, string def)
        {
            string v;
            return data.TryGetValue(key, out v) ? v : def;
        }

        public static void Set(string key, string value)
        {
            data[key] = value;
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllLines(FilePath, data.Select(kv => kv.Key + "=" + kv.Value).ToArray());
            }
            catch { }
        }
    }
}
