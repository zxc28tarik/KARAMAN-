using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KaramaniReborn.Editor
{
    // Gerçek dosya sistemi ve gerçek oda yüklemesi; oyuncunun kayıt dizini kullanılmaz.
    static class SaveSafetyTests
    {
        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Save safety verification").AddComponent<GameRoot>(); root.Initialize(true);
            try { Verify(root); }
            finally { UnityEngine.Object.DestroyImmediate(root.gameObject); }
        }

        public static void Verify(GameRoot root)
        {
            string directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "KaramaniSaveTests-" + Guid.NewGuid().ToString("N"));
            var failures = new List<string>(); var report = new List<string>(); int count = 0;
            void Check(string name, Action<string> test)
            {
                string area = System.IO.Path.Combine(directory, (++count).ToString("D2")); Directory.CreateDirectory(area);
                try { test(area); report.Add("PASS " + name); Debug.Log("KARAMANI_SAVE_CASE_PASS " + name); }
                catch (Exception e) { failures.Add(name + ": " + e.Message); report.Add("FAIL " + name + ": " + e); }
            }
            try
            {
                Check("legacy and missing optional fields", Legacy);
                Check("invalid headers, zones and non-finite points", InvalidFields);
                Check("progress arrays normalized without mutating source", Arrays);
                Check("first save and full progress round trip", RoundTrip);
                Check("backup contains previous successful save", PreviousBackup);
                Check("broken primary recovers backup without modifying files", Recovery);
                Check("recovery write preserves last healthy backup", RecoveryWrite);
                Check("missing primary recovers backup", MissingPrimary);
                Check("healthy primary wins over damaged backup", PrimaryWins);
                Check("both damaged files preserved with fresh safe state", BothDamaged);
                Check("interrupted temporary file never counts as committed", Interrupted);
                Check("failed atomic replacement preserves files and removes staging", LockedDestination);
                Check("future primary version cannot be overwritten", FuturePrimary);
                Check("future backup version cannot be overwritten", FutureBackup);
                Check("invalid room or unsafe point falls back to backup", InvalidLocation);
                Check("old cave save starts at map entry", OldCave);
                Check("actual checkpoint, boss gate, crumble and completion survive disk reload", area => WorldRoundTrip(root, area));
            }
            finally
            {
                // Yalnız bu çağrının oluşturduğu, doğrudan TEMP altındaki benzersiz dizin silinir.
                string absolute = System.IO.Path.GetFullPath(directory);
                string parent = System.IO.Path.GetFullPath(System.IO.Path.GetTempPath()).TrimEnd(System.IO.Path.DirectorySeparatorChar);
                if (string.Equals(System.IO.Path.GetDirectoryName(absolute), parent, StringComparison.OrdinalIgnoreCase) &&
                    System.IO.Path.GetFileName(absolute).StartsWith("KaramaniSaveTests-", StringComparison.Ordinal) && Directory.Exists(absolute))
                    Directory.Delete(absolute, true);
            }
            string evidence = System.IO.Path.Combine(Application.dataPath, "../Review/save-safety/cases.txt");
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(evidence)); ReviewOutput.WriteText(evidence, string.Join("\n", report));
            Assert(failures.Count == 0, string.Join(" | ", failures));
            Debug.Log("KARAMANI_SAVE_SAFETY_PASS · " + count + " cases, isolated disk files, actual world reload; player save untouched");
        }

        static void Assert(bool condition, string message) => ArtValidation.Assert(condition, "Save safety: " + message);
        static GameRoot.SaveData Data(float checkpoint = 21) => new GameRoot.SaveData { zone = 2, checkpoint = checkpoint };
        static void Reject(Action action, bool future = false)
        {
            try { action(); }
            catch (SaveVersionException) { Assert(future, "Unexpected future-version rejection"); return; }
            catch (Exception e) when (e is FormatException || e is ArgumentException || e is IOException || e is UnauthorizedAccessException)
            { Assert(!future, "Future format must have its specific diagnostic"); return; }
            throw new InvalidOperationException("Invalid operation was accepted");
        }
        static void Legacy(string area)
        {
            var old = GameRoot.ParseSave("{\"version\":1,\"zone\":2,\"checkpoint\":21}");
            Assert(old.zone == 2 && old.checkpoint == 21 && old.room == "" && old.killed.Length == 0 && !old.complete, "Version 1 remains compatible");
            var minimal = GameRoot.ParseSave("{\"zone\":1,\"checkpoint\":2}");
            Assert(minimal.version == 1 && minimal.fallen.Length == 0 && minimal.visited.Length == 0, "Pre-version and optional fields supported");
            var zoneOnly = GameRoot.ParseSave("{\"zone\":6}");
            Assert(zoneOnly.checkpoint == 1.7f && !zoneOnly.complete, "Legacy zone-only save keeps original default point");
        }
        static void InvalidFields(string area)
        {
            foreach (string json in new[] { "", "null", "[]", "{}", "{\"version\":2,\"zone\":0}", "{\"checkpoint\":2}",
                "{\"zone\":0,", "{\"version\":0,\"zone\":0,\"checkpoint\":2}", "{\"zone\":99,\"checkpoint\":2}" }) Reject(() => GameRoot.ParseSave(json));
            foreach (float value in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                var data = Data(); data.checkpoint = value; Reject(() => JourneySaveStore.Normalize(data));
                data = Data(); data.checkpointY = value; Reject(() => JourneySaveStore.Normalize(data));
            }
        }
        static void Arrays(string area)
        {
            var source = Data(); source.killed = new[] { "a", null, "a", "", "b" }; source.fallen = null;
            var result = JourneySaveStore.Normalize(source);
            Assert(result.killed.Length == 2 && result.killed[1] == "b" && result.fallen.Length == 0, "Invalid and repeated IDs cleaned");
            result.killed[0] = "changed";
            Assert(source.killed.Length == 5 && source.killed[0] == "a" && source.fallen == null, "Input and arrays not aliased");
        }
        static void RoundTrip(string area)
        {
            var store = new JourneySaveStore(area); var data = Data();
            data.killed = new[] { "enemy.a" }; data.fallen = new[] { "room#rock" }; data.visited = new[] { "room" };
            store.Write(data); var loaded = store.Read(out string notice);
            Assert(loaded.version == 2 && loaded.zone == 2 && loaded.checkpoint == 21 && loaded.killed[0] == "enemy.a" &&
                loaded.fallen[0] == "room#rock" && loaded.visited[0] == "room" && notice == null, "Every progress field survives a real disk write");
            Assert(!File.Exists(store.BackupPath), "First save has no invented previous state");
        }
        static void PreviousBackup(string area)
        {
            var store = new JourneySaveStore(area); store.Write(Data(2)); store.Write(Data(21)); store.Write(Data(39));
            Assert(store.Read(out _).checkpoint == 39 && GameRoot.ParseSave(File.ReadAllText(store.BackupPath)).checkpoint == 21, "Backup is previous successful commit");
            Assert(Directory.GetFiles(area, "*.tmp").Length == 0, "No staging remains after success");
        }
        static void Recovery(string area)
        {
            var store = new JourneySaveStore(area); store.Write(Data(2)); store.Write(Data(21));
            File.WriteAllText(store.Path, "{broken"); string backup = File.ReadAllText(store.BackupPath);
            var loaded = store.Read(out string notice);
            Assert(loaded.checkpoint == 2 && !string.IsNullOrEmpty(notice), "Backup recovered with notice");
            Assert(File.ReadAllText(store.Path) == "{broken" && File.ReadAllText(store.BackupPath) == backup, "Reading changes neither original");
        }
        static void RecoveryWrite(string area)
        {
            Recovery(area); var store = new JourneySaveStore(area); string backup = File.ReadAllText(store.BackupPath); store.Write(Data(39));
            Assert(store.Read(out _).checkpoint == 39 && File.ReadAllText(store.BackupPath) == backup, "Bad primary never replaces healthy backup");
            store.Write(Data(21)); Assert(GameRoot.ParseSave(File.ReadAllText(store.BackupPath)).checkpoint == 39, "Normal backup rotation resumes");
        }
        static void MissingPrimary(string area)
        {
            var store = new JourneySaveStore(area); store.Write(Data(2)); store.Write(Data(21)); File.Delete(store.Path);
            Assert(store.Read(out string notice).checkpoint == 2 && notice != null, "Backup works with no primary");
            store.Write(Data(39)); Assert(store.Read(out _).checkpoint == 39, "New primary commits after recovery");
        }
        static void PrimaryWins(string area)
        {
            var store = new JourneySaveStore(area); store.Write(Data()); File.WriteAllText(store.BackupPath, "broken");
            Assert(store.Read(out string notice).checkpoint == 21 && notice == null, "Bad backup cannot hide valid primary");
        }
        static void BothDamaged(string area)
        {
            var store = new JourneySaveStore(area); File.WriteAllText(store.Path, "broken-primary"); File.WriteAllText(store.BackupPath, "broken-backup");
            var data = store.Read(out string notice);
            Assert(data.zone == 0 && data.checkpoint == 1.7f && notice != null, "No unusable state reaches gameplay");
            Assert(!notice.Contains("broken-primary") && !notice.Contains(store.Path), "Player notice contains no file paths or parser details");
            Assert(File.ReadAllText(store.Path) == "broken-primary" && File.ReadAllText(store.BackupPath) == "broken-backup", "Damaged originals not deleted on read");
        }
        static void Interrupted(string area)
        {
            var store = new JourneySaveStore(area); string orphan = store.Path + ".interrupted.tmp"; File.WriteAllText(orphan, JsonUtility.ToJson(Data(39)));
            Assert(store.Read(out _).zone == 0 && !File.Exists(store.Path), "Uncommitted first write ignored");
            store.Write(Data(21)); Assert(store.Read(out _).checkpoint == 21 && File.Exists(orphan), "Orphan cannot override committed state");
        }
        static void LockedDestination(string area)
        {
            var store = new JourneySaveStore(area); store.Write(Data(2)); store.Write(Data(21));
            string before = File.ReadAllText(store.Path), backup = File.ReadAllText(store.BackupPath);
            // Okumaya izin var; değiştirmeye yok. Hata geçici dosya tamamlandıktan sonra oluşur.
            using (var locked = new FileStream(store.Path, FileMode.Open, FileAccess.Read, FileShare.Read)) Reject(() => store.Write(Data(39)));
            Assert(File.ReadAllText(store.Path) == before && File.ReadAllText(store.BackupPath) == backup, "Failed replace retains both commits");
            Assert(Directory.GetFiles(area, "*.tmp").Length == 0, "Failed commit cleans its staging file");
            store.Write(Data(39)); Assert(store.Read(out _).checkpoint == 39, "Saving resumes when lock is released");
        }
        static void FuturePrimary(string area)
        {
            var store = new JourneySaveStore(area); store.Write(Data(2)); store.Write(Data(21));
            string future = "{\"version\":999,\"zone\":2,\"checkpoint\":39}"; File.WriteAllText(store.Path, future); string backup = File.ReadAllText(store.BackupPath);
            Reject(() => store.Read(out _), true); Reject(() => store.Write(Data()), true);
            Assert(File.ReadAllText(store.Path) == future && File.ReadAllText(store.BackupPath) == backup, "Future primary and old backup untouched");
        }
        static void FutureBackup(string area)
        {
            var store = new JourneySaveStore(area); store.Write(Data());
            string future = "{\"version\":999,\"zone\":2,\"checkpoint\":39}"; File.WriteAllText(store.BackupPath, future);
            Assert(store.Read(out _).checkpoint == 21, "Compatible primary remains readable"); Reject(() => store.Write(Data(39)), true);
            Assert(store.Read(out _).checkpoint == 21 && File.ReadAllText(store.BackupPath) == future, "Future backup not overwritten");
        }
        static void InvalidLocation(string area)
        {
            var store = new JourneySaveStore(area); store.Write(Data(2)); File.Copy(store.Path, store.BackupPath); var cave = RoomMapData.Cave();
            foreach (var bad in new[] {
                new GameRoot.SaveData { zone = 6, room = "missing", checkpoint = 3, checkpointY = 3 },
                new GameRoot.SaveData { zone = 6, room = cave.start, checkpoint = cave.startAt.x, checkpointY = cave.startAt.y + 2 },
                new GameRoot.SaveData { zone = 6, room = cave.start, checkpoint = -999, checkpointY = 3 },
                new GameRoot.SaveData { zone = 2, room = cave.start, checkpoint = 21 }, new GameRoot.SaveData { zone = 2, checkpoint = 999 } })
            {
                File.WriteAllText(store.Path, JsonUtility.ToJson(bad));
                Assert(store.Read(out string notice).checkpoint == 2 && notice != null, "Unsafe location rejected in favour of backup");
            }
        }
        static void OldCave(string area)
        {
            var store = new JourneySaveStore(area); File.WriteAllText(store.Path, "{\"version\":1,\"zone\":6,\"checkpoint\":21}");
            var map = RoomMapData.Cave(); var data = store.Read(out _);
            Assert(data.room == map.start && data.checkpoint == map.startAt.x && data.checkpointY == map.startAt.y, "Old cave save resolves to map entry");
        }
        static void WorldRoundTrip(GameRoot root, string area)
        {
            var previousSave = root.CurrentSave; var previousMap = root.roomMapOverride;
            try
            {
                root.roomMapOverride = null; root.roomProgress = new RoomProgress();
                var map = RoomMapData.Cave(); Room shrine = null, keeper = null, crumble = null; int crumbleIndex = -1;
                foreach (var room in map.rooms)
                {
                    if (room.shrine && shrine == null) shrine = room;
                    if (room.keeper && room.region == 0) keeper = room;
                    for (int i = 0; i < room.surfaces.Length; i++) if (room.surfaces[i].crumble) { crumble = room; crumbleIndex = i; }
                }
                Assert(shrine != null && keeper != null && crumble != null, "Real map has test fixtures");
                root.LoadZone(6, true, shrine.rest.x, shrine.id, shrine.rest.y); var w = root.world;
                w.MoveToRoom(keeper.id, keeper.spawns[0].position); Assert(w.Sealed, "Living keeper seals room before save");
                foreach (var actor in w.enemies.ToArray()) if (actor.boss) w.Damage(actor, 100000, 1, true, true);
                Assert(!w.Sealed && w.RegionCleared(0), "Actual keeper death opens region");
                string fallen = crumble.SurfaceKey(crumbleIndex); w.progress.fallen.Add(fallen);
                w.progressChanged(); var store = new JourneySaveStore(area); store.Write(root.CurrentSave);
                root.LoadFromSave(store.Read(out _)); w = root.world;
                Assert(w.room.id == shrine.id && Vector2.Distance(w.player.position, shrine.rest) < .001f, "Disk load restores exact shrine point");
                Assert(w.RegionCleared(0) && w.progress.fallen.Contains(fallen) && w.progress.visited.Contains(keeper.id), "Boss, crumble and visited progress retained");
                w.MoveToRoom(keeper.id, keeper.spawns[0].position); Assert(!w.Sealed, "Keeper gate stays open after restart");
                foreach (var actor in w.enemies) Assert(!actor.boss, "Dead keeper does not respawn");
                w.MoveToRoom(crumble.id, new Vector2(crumble.bounds.center.x, crumble.bounds.yMin + 3)); var removed = crumble.surfaces[crumbleIndex];
                foreach (var surface in w.zone.surfaces)
                    Assert(surface.left != removed.left || surface.right != removed.right || surface.y != removed.y, "Fallen surface has no collision after reload");
                root.journeyComplete = true; w.progressChanged(); store.Write(root.CurrentSave); root.LoadFromSave(store.Read(out _));
                Assert(root.journeyComplete && root.hud.root.Find("SINIRDAKİ SİS DAĞILDI").gameObject.activeInHierarchy, "Completion panel survives disk reload");
            }
            finally { root.roomMapOverride = previousMap; root.LoadFromSave(previousSave); root.ReturnToMenu(); }
        }
    }
}
