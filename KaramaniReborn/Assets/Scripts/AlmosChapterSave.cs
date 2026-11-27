using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace KaramaniReborn
{
    [Serializable] public sealed class AlmosChapterData
    {
        public int version = 1;
        public string chapter = "almos-01";
        public int checkpoint, investigation, keepsakes;
        public string[] killed = Array.Empty<string>();
        public bool complete;
    }

    // Ayrı dosya: Karamani'nin journey.json biçimine ve ilerlemesine dokunmaz.
    public sealed class AlmosChapterSave
    {
        public readonly string Path, BackupPath;
        public AlmosChapterSave(string directory)
        { Path = System.IO.Path.Combine(directory, "almos-01.json"); BackupPath = Path + ".bak"; }

        public static AlmosChapterData Validate(AlmosChapterData data)
        {
            if (data == null) throw new FormatException("Álmos kaydı boş.");
            if (data.version > 1) throw new SaveVersionException(data.version);
            if (data.version != 1 || data.chapter != "almos-01" || data.checkpoint < 0 || data.checkpoint > 3 ||
                data.investigation < 0 || data.investigation > 3 || data.keepsakes < 0 || data.keepsakes > 15 ||
                data.investigation < Math.Max(0, data.checkpoint - 1) || data.complete && data.investigation != 3 || data.killed == null)
                throw new FormatException("Álmos kayıt alanları geçersiz.");
            foreach (var id in data.killed)
                if (!AlmosChapterLayout.Enemies.Any(e => e.id == id)) throw new FormatException("Bilinmeyen yağmacı kaydı.");
            return new AlmosChapterData { checkpoint = data.checkpoint, investigation = data.investigation,
                keepsakes = data.keepsakes, complete = data.complete, killed = data.killed.Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray() };
        }

        public static AlmosChapterData Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json) || !json.TrimStart().StartsWith("{") || !json.TrimEnd().EndsWith("}"))
                throw new FormatException("Álmos kaydı JSON nesnesi olmalı.");
            // Eksik alanları sınıf varsayılanlarıyla sağlam kayıt diye kabul etme.
            var data = new AlmosChapterData { version = -1, chapter = null, checkpoint = -1, investigation = -1, keepsakes = -1, killed = null };
            JsonUtility.FromJsonOverwrite(json, data); return Validate(data);
        }
        AlmosChapterData Candidate(string path) => Parse(File.ReadAllText(path));
        bool Healthy(string path)
        {
            if (!File.Exists(path)) return false;
            try { Candidate(path); return true; }
            catch (FormatException) { return false; }
            catch (ArgumentException) { return false; }
        }
        public AlmosChapterData Read(out string notice)
        {
            notice = null;
            foreach (var path in new[] { Path, BackupPath })
            {
                if (!File.Exists(path)) continue;
                try { var data = Candidate(path); if (path == BackupPath) notice = "ÁLMOS KAYDI · Sağlam yedekten devam edildi."; return data; }
                catch (SaveVersionException) { throw; }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is FormatException || e is ArgumentException)
                { notice = "ÁLMOS KAYDI AÇILAMADI · Önceki dosyalar korundu."; }
            }
            return new AlmosChapterData();
        }
        public void Write(AlmosChapterData source)
        {
            var data = Validate(source); bool healthy = Healthy(Path); Healthy(BackupPath);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
            string temporary = Path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                var bytes = new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(data, true));
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                { stream.Write(bytes, 0, bytes.Length); stream.Flush(true); }
                if (File.Exists(Path)) File.Replace(temporary, Path, healthy ? BackupPath : null); else File.Move(temporary, Path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
