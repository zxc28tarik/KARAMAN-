using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace KaramaniReborn
{
    // Oyuncu kaydı kanıttan farklıdır: başka adla başarı bildirilemez, eski dosya önce silinemez.
    public sealed class JourneySaveStore
    {
        public const int CurrentVersion = 2;
        public readonly string Path, BackupPath;
        readonly Func<int, RoomMap> maps;

        public JourneySaveStore(string directory, Func<int, RoomMap> maps = null)
        {
            Path = System.IO.Path.Combine(directory, "journey.json");
            BackupPath = Path + ".bak";
            this.maps = maps ?? (zone => zone == GameRoot.CaveZone ? RoomMapData.Cave() : null);
        }

        public GameRoot.SaveData Read(out string notice)
        {
            notice = null;
            var errors = new List<string>();
            foreach (string candidate in new[] { Path, BackupPath })
            {
                if (!File.Exists(candidate)) continue;
                try
                {
                    var data = ReadCandidate(candidate);
                    if (candidate == BackupPath) notice = "KAYIT KURTARILDI · Son sağlam yedek yüklendi.";
                    return data;
                }
                // Yeni sürümün ilerlemesini eski yedekle değiştirme; yazım da bu dosyayı korur.
                catch (SaveVersionException) { throw; }
                catch (Exception e) when (Recoverable(e)) { errors.Add(System.IO.Path.GetFileName(candidate) + ": " + e.Message); }
            }
            if (errors.Count > 0)
            {
                Debug.LogWarning("Kayıt okunamadı: " + string.Join(" | ", errors));
                notice = "KAYIT AÇILAMADI · Eski dosyalar korundu.";
            }
            return new GameRoot.SaveData();
        }

        public void Write(GameRoot.SaveData source)
        {
            var data = ForWorld(Normalize(source), maps(source.zone));
            data.version = CurrentVersion;
            // Önceki sağlam kaydı yedekle. Bozuk ana dosya sağlam yedeğin üzerine geçemez.
            bool healthyPrimary = HealthyForWrite(Path);
            if (File.Exists(BackupPath)) HealthyForWrite(BackupPath); // ileri sürümlü yedeği de koru
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
            string temporary = Path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(data, true));
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                { stream.Write(bytes, 0, bytes.Length); stream.Flush(true); }
                if (File.Exists(Path)) File.Replace(temporary, Path, healthyPrimary ? BackupPath : null);
                else File.Move(temporary, Path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        GameRoot.SaveData ReadCandidate(string path)
        {
            var data = Parse(File.ReadAllText(path));
            return ForWorld(data, maps(data.zone));
        }

        bool HealthyForWrite(string path)
        {
            if (!File.Exists(path)) return false;
            try { ReadCandidate(path); return true; }
            catch (SaveVersionException) { throw; }
            catch (Exception e) when (e is FormatException || e is ArgumentException) { return false; }
            // Okuma/izin hatası bozuk JSON değildir; dosyayı değiştirmeden çağırana ilet.
        }

        static bool Recoverable(Exception e) => e is IOException || e is UnauthorizedAccessException ||
            e is FormatException || e is ArgumentException;

        public static GameRoot.SaveData Parse(string json)
        {
            string text = json?.Trim();
            if (string.IsNullOrEmpty(text) || !text.StartsWith("{") || !text.EndsWith("}"))
                throw new FormatException("Kayıt bir JSON nesnesi olmalı.");
            // Eski kayıtta yalnız bölüm olabilir (mevcut CompletedSave regresyonu).
            // Güncel biçimde kontrol noktası zorunlu; açık NaN/Infinity eski biçimde de kabul edilmez.
            var header = new Header(); JsonUtility.FromJsonOverwrite(text, header);
            var data = new GameRoot.SaveData { version = header.version, zone = -1,
                checkpoint = header.version == 1 ? 1.7f : float.NaN };
            JsonUtility.FromJsonOverwrite(text, data);
            return Normalize(data);
        }

        public static GameRoot.SaveData Normalize(GameRoot.SaveData data)
        {
            if (data == null) throw new FormatException("Kayıt boş.");
            if (data.version > CurrentVersion) throw new SaveVersionException(data.version);
            if (data.version < 1) throw new FormatException("Geçersiz kayıt sürümü.");
            if (data.zone < 0 || data.zone >= ZoneDefinition.Count) throw new FormatException("Kayıtlı bölüm bulunamadı.");
            if (!Finite(data.checkpoint) || !Finite(data.checkpointY)) throw new FormatException("Kontrol noktası sonlu sayı olmalı.");
            return new GameRoot.SaveData {
                version = data.version, zone = data.zone, checkpoint = data.checkpoint, checkpointY = data.checkpointY,
                room = data.room ?? "", complete = data.complete,
                killed = Ids(data.killed), fallen = Ids(data.fallen), visited = Ids(data.visited)
            };
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        [Serializable] sealed class Header { public int version = 1; }
        static string[] Ids(string[] values)
        {
            var result = new List<string>(); var seen = new HashSet<string>(StringComparer.Ordinal);
            if (values != null) foreach (string value in values)
                if (!string.IsNullOrWhiteSpace(value) && seen.Add(value)) result.Add(value);
            return result.ToArray();
        }

        // Harita parametresi deneme haritasını da destekler; kayıt kaynak nesnesi değiştirilmez.
        public static GameRoot.SaveData ForWorld(GameRoot.SaveData source, RoomMap map)
        {
            var data = Normalize(source);
            if (map == null)
            {
                if (data.room.Length != 0) throw new FormatException("Bu bölümde kayıtlı oda bulunamaz: " + data.room);
                if (data.checkpoint < -5 || data.checkpoint > 58.6f) throw new FormatException("Kontrol noktası bölümün dışında.");
                data.checkpoint = Mathf.Clamp(data.checkpoint, 1.7f, 39); data.checkpointY = 0;
                return data;
            }
            if (data.room.Length == 0)
            { data.room = map.start; data.checkpoint = map.startAt.x; data.checkpointY = map.startAt.y; }
            var room = map.Find(data.room);
            if (room == null) throw new FormatException("Kayıtlı oda bulunamadı: " + data.room);
            var at = new Vector2(data.checkpoint, data.checkpointY);
            if (!SafePoint(room, at, data.fallen)) throw new FormatException("Kontrol noktası güvenli zeminde değil: " + data.room);
            return data;
        }

        static bool SafePoint(Room room, Vector2 at, string[] fallen)
        {
            return RoomMap.CheckpointSafe(room, at, fallen);
        }
    }

    public sealed class SaveVersionException : Exception
    {
        public SaveVersionException(int version) : base("Kayıt daha yeni bir oyun sürümüne ait (" + version + "). Dosya korundu.") { }
    }
}
