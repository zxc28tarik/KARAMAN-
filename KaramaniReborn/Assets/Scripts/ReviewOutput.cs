using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using UnityEngine;

namespace KaramaniReborn
{
    // Açık önizlemenin Windows'ta eşlediği dosya yerinde kısaltılamaz (IO 1224).
    // Yeni kanıtı yan dosyada tamamla, sonra atomik değiştir; yarım çıktı da oluşmaz.
    public static class ReviewOutput
    {
        static readonly Dictionary<string, string> latest = new();
        public static string ActualPath(string path) => latest.TryGetValue(Path.GetFullPath(path), out var actual) ? actual : path;
        public static string WriteText(string path, string text) => WriteBytes(path, new UTF8Encoding(false).GetBytes(text));
        public static string WriteBytes(string path, byte[] bytes)
        {
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            string actual = path;
            try
            {
                File.WriteAllBytes(temporary, bytes);
                if (File.Exists(path))
                {
                    try { File.Replace(temporary, path, null); }
                    catch (IOException)
                    {
                        // Bazı önizlemeler yeniden adlandırmayı da engeller: eski kanıtı koru,
                        // yeni kanıtı ayrı adla kaydet; okuyucu ve günlük gerçek yolu kullanır.
                        actual = Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path)
                            + ".fresh-" + Guid.NewGuid().ToString("N").Substring(0, 8) + Path.GetExtension(path));
                        File.Move(temporary, actual);
                        Debug.LogWarning("KARAMANI_REVIEW_REDIRECT " + Path.GetFullPath(path) + " => " + Path.GetFullPath(actual));
                    }
                }
                else File.Move(temporary, path);
                latest[Path.GetFullPath(path)] = actual;
                return actual;
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
