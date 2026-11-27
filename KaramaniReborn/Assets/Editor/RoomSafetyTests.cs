using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace KaramaniReborn.Editor
{
    static class RoomSafetyTests
    {
        const float Dt = 1f / 120;
        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Room safety verification").AddComponent<GameRoot>(); root.Initialize(true);
            try { Verify(root, true); }
            finally { UnityEngine.Object.DestroyImmediate(root.gameObject); }
        }
        public static void Verify(GameRoot root, bool includeLegacy = false)
        {
            var saved = root.CurrentSave; var overrideMap = root.roomMapOverride;
            var failures = new List<string>(); var report = new List<string>();
            void Check(string name, Action test)
            {
                try { test(); report.Add("PASS " + name); Debug.Log("KARAMANI_ROOM_SAFETY_CASE_PASS " + name); }
                catch (Exception e) { failures.Add(name + ": " + e.Message); report.Add("FAIL " + name + ": " + e); }
            }
            try
            {
                Check("invalid target preserves current room and enemy views", () => InvalidTarget(root));
                Check("old hanging state released on room change", () => OldLedge(root, ActionState.Hang));
                Check("old climbing state released on room change", () => OldLedge(root, ActionState.Climb));
                Check("fallen platform cannot be an abyss return point", () => FallenReturn(root));
                Check("map schema and field errors name their source", LoaderErrors);
                Check("map cache returns independent copies and invalidates changed data", Cache);
                Check("invalid region card preserves world and save and reports error", () => InvalidCard(root));
                Check("HUD handles a custom cave without menu regions", () => CustomCave(root));
                Check("spawn safety checks complete body and permanent ground", BodySafety);
                Check("room graph cannot walk through an interior wall", ObstacleGraph);
                Check("low ceiling blocks a geometrically reachable jump", CeilingJump);
                Check("all real cave exits transition with frozen simulation", () => AllExits(root));
                Check("all four crumble bridge stones crossed with real jump input in both directions", () => CrumbleJumps(root));
                Check("all cave entries and shrines remain safe after every crumble falls", CaveSafety);
                if (includeLegacy)
                {
                    Check("original room and persistent progress regression suite", () => RoomTests.Verify(root));
                    Check("real cave gates, waves and finale regression suite", () => StructureTests.Verify(root));
                }
            }
            finally { root.roomMapOverride = overrideMap; root.LoadFromSave(saved); root.ReturnToMenu(); }
            string output = Path.Combine(Application.dataPath, "../Review/room-safety/cases.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(output)); ReviewOutput.WriteText(output, string.Join("\n", report));
            Assert(failures.Count == 0, string.Join(" | ", failures));
            Debug.Log("KARAMANI_ROOM_SAFETY_PASS · " + report.Count + " cases");
        }
        static void Assert(bool value, string message) => ArtValidation.Assert(value, "Room safety: " + message);
        static GameWorld World(GameRoot root, RoomMap map = null)
        {
            root.roomMapOverride = map ?? RoomMap.Test(); root.roomProgress = new RoomProgress();
            root.LoadZone(5, true, 40, "corridor", 3); return root.world;
        }
        static void InvalidTarget(GameRoot root)
        {
            var w = World(root); var room = w.room; var enemies = w.enemies.ToArray(); var at = w.player.position;
            bool rejected = false; try { w.MoveToRoom("missing-room", Vector2.zero); } catch (ArgumentException) { rejected = true; }
            Assert(rejected && w.room == room && w.player.position == at && w.enemies.Count == enemies.Length, "Rejected move must retain the live room");
            foreach (var enemy in enemies) Assert(w.enemies.Contains(enemy) && enemy.view.root, "Rejected move retains enemy identity and view");
        }
        static void OldLedge(GameRoot root, ActionState state)
        {
            var w = World(root); w.player.Enter(state, .4f); w.player.ledge = new Vector2(70, 8); w.player.climbFrom = new Vector2(70, 6);
            w.MoveToRoom("start", new Vector2(4, 3));
            Assert(w.player.state != state && w.player.rope == -1, "Old room attachment must be released");
            for (int i = 0; i < 12; i++) w.Simulate(Dt, default, false);
            Assert(Vector2.Distance(w.player.position, new Vector2(4, 3)) < .05f, "Old ledge cannot pull player back after arrival");
        }
        static void FallenReturn(GameRoot root)
        {
            var map = RoomMap.Test(); var corridor = map.Find("corridor"); var surfaces = new List<Surface>(corridor.surfaces);
            surfaces.Add(new Surface(50.2f, 52.4f, 3, .4f, true) { crumble = true, key = "fallen" }); corridor.surfaces = surfaces.ToArray();
            var w = World(root, map); w.progress.fallen.Add("corridor#fallen"); w.MoveToRoom("corridor", new Vector2(51.3f, 3));
            Assert(w.safeGround.x <= 49.7f || w.safeGround.x >= 52.9f, "Return point must avoid the fallen bridge over the pit");
            w.player.Enter(ActionState.Fall); w.player.position = new Vector2(51.3f, -1); w.player.velocity = Vector2.down; w.player.grounded = false;
            float before = w.player.health;
            for (int i = 0; i < 240; i++) w.Simulate(Dt, default, false);
            Assert(w.player.health == before - GameWorld.AbyssDamage && w.player.grounded, "One abyss fall causes one loss then stable recovery");
        }

        static string CaveJson => Resources.Load<TextAsset>(RoomMapData.CavePath).text;
        static void Rejected(string json, string field)
        {
            try { RoomMapData.FromJson(json, "test-cave.json"); }
            catch (RoomMapLoadException e)
            { Assert(e.Message.Contains("test-cave.json") && e.Message.Contains(field), "Diagnostic must name source and field: " + e.Message); return; }
            throw new InvalidOperationException("Bad map accepted: " + field);
        }
        static void LoaderErrors()
        {
            Rejected("null", "JSON"); Rejected("{}", "rooms"); Rejected("{\"rooms\":[null],\"start\":\"x\",\"startAt\":[1,3]}", "rooms.id");
            string json = CaveJson;
            Rejected(json.Replace("\"role\": \"Bicakci\"", "\"role\": \"NotARole\""), "spawns.role");
            Rejected(json.Replace("\"side\": \"L\"", "\"side\": \"999\""), "exits.side");
            Rejected(json.Replace("\"target\": \"r0_inler\"", "\"target\": \"missing\""), "exits.target");
            Rejected(json.Replace("\"finale\": \"r2_taht.karadis\"", "\"finale\": \"missing.boss\""), "finale");
            Rejected(json.Replace("\"region\": 2", "\"region\": 9"), "region");
        }
        static void Cache()
        {
            string source = "cache-test-" + Guid.NewGuid().ToString("N"), json = CaveJson; int before = RoomMapData.ParseCount;
            var a = RoomMapData.LoadCached(json, source); var b = RoomMapData.LoadCached(json, source);
            Assert(RoomMapData.ParseCount == before + 1 && !ReferenceEquals(a.rooms[0], b.rooms[0]), "Same source parsed once, callers own room objects");
            a.rooms[0].surfaces[0].y = -99; a.rooms[0].exits[0].target = "broken"; a.rooms[1].spawns[0].position = Vector2.zero;
            Assert(b.rooms[0].surfaces[0].y != -99 && b.rooms[0].exits[0].target != "broken" && b.rooms[1].spawns[0].position != Vector2.zero,
                "Surface, exit and spawn arrays not shared");
            var clean = RoomMapData.LoadCached(json, source); Assert(clean.Validate().Count == 0, "Mutated caller cannot poison template");
            for (int i = 0; i < 2; i++)
            {
                bool rejected = false; try { RoomMapData.LoadCached("{bad", source); } catch (RoomMapLoadException) { rejected = true; }
                Assert(rejected, "New invalid data must not silently reuse old valid template");
            }
            Assert(RoomMapData.ParseCount == before + 2, "Same invalid source is not parsed repeatedly");
            Assert(RoomMapData.LoadCached(json, source).rooms.Length == 19 && RoomMapData.ParseCount == before + 3, "Fixed source is reparsed and recovers");
        }
        static void InvalidCard(GameRoot root)
        {
            var w = World(root); var saved = root.CurrentSave; var progress = root.roomProgress;
            root.selectedCard = 8; root.ReturnToMenu(); root.PlaySelected();
            Assert(root.world == w && ReferenceEquals(saved, root.CurrentSave) && ReferenceEquals(progress, root.roomProgress), "Failed card start preserves world, save and progress");
            Assert(root.menu && root.hud.LoadErrorText.Length > 0, "Failed load leaves working menu with visible error");
            root.roomMapOverride = null; Assert(root.LoadCard(0, true) && root.hud.LoadErrorText.Length == 0, "A valid card still starts and clears error");
        }
        static void CustomCave(GameRoot root)
        {
            root.roomMapOverride = RoomMap.Test(); root.roomProgress = new RoomProgress();
            Assert(root.LoadZone(6, true), "Custom cave without regions remains supported"); root.hud.Tick(0);
            Assert(root.world.room.id == "start" && root.hud.MinimapRooms == 1, "HUD binds custom cave without indexing missing regions");
        }
        static void BodySafety()
        {
            var map = RoomMap.Test(); var room = map.Find("start"); var at = new Vector2(4, 3);
            Assert(RoomMap.Standable(room, at), "Control point valid");
            room.walls = new[] { new Rect(3, 4, 2, 2) };
            Assert(!RoomMap.Standable(room, at), "Feet on ground cannot hide head inside wall");
            bool rejected = false;
            try { JourneySaveStore.ForWorld(new GameRoot.SaveData { zone = 5, room = "start", checkpoint = at.x, checkpointY = at.y }, map); }
            catch (FormatException) { rejected = true; }
            Assert(rejected, "Save loading and room entry reject the same blocked body");
            room.walls = Array.Empty<Rect>();
            Assert(!RoomMap.Standable(room, new Vector2(.1f, 3)), "Whole body must fit inside room edges");
            Assert(!RoomMap.TrySafeGround(room, new Vector2(float.NaN, 3), null, true, out _), "Non-finite coordinate rejected");
            room.surfaces = new[] { new Surface(-1, 30, 19.5f) };
            room.exits = new[] { new RoomExit(ExitSide.U, 2, 8, "other", new Vector2(4, 3)) };
            var portal = new Vector2(4, 19.5f);
            Assert(RoomMap.Standable(room, portal) && !RoomMap.CheckpointSafe(room, portal),
                "Open portal can fit arrival head, but checkpoint must stay entirely inside room");
        }
        static void ObstacleGraph()
        {
            var map = RoomMap.Test(); map.Find("start").walls = new[] { new Rect(10, 3, 1, RoomMap.ScreenHeight) };
            Assert(!map.Reachable("start", new Vector2(4, 3), false).Contains("corridor"), "Full-height wall partitions a single floor node");
            map.Find("start").walls = Array.Empty<Rect>();
            Assert(map.Reachable("start", new Vector2(4, 3), false).Contains("corridor"), "Removing wall restores route");
        }
        static void CeilingJump()
        {
            Surface a = new Surface(2, 5, 3), b = new Surface(7, 10, 3);
            var r = new Room { id = "ceiling-test", bounds = RoomMap.Cell(0, 0, 1, 1), surfaces = new[] { a, b }, walls = new[] { new Rect(0, 4.8f, 12, 1) } };
            Assert(RoomMap.CanJump(a, b) && !RoomMap.CanJump(r, a, b), "Actual motor blocks arc under low ceiling despite analytic range");
            r.walls = Array.Empty<Rect>(); Assert(RoomMap.CanJump(r, a, b), "Open control gap is reachable");
            var map = new RoomMap { start = "lower", startAt = new Vector2(4, 18.5f), rooms = new[] {
                new Room { id = "lower", bounds = RoomMap.Cell(0, 0, 1, 1), surfaces = new[] { new Surface(0, 29, 18.5f) },
                    walls = new[] { new Rect(2, 20.3f, 8, .3f) }, exits = new[] { new RoomExit(ExitSide.U, 3, 8, "upper", new Vector2(4, 24.6f)) } },
                new Room { id = "upper", bounds = RoomMap.Cell(0, 1, 1, 1), surfaces = new[] { new Surface(0, 29, 24.6f) } }
            } };
            Assert(!map.Reachable("lower", map.startAt, false).Contains("upper"), "Up exit cannot bypass an interior ceiling");
            map.rooms[0].walls = Array.Empty<Rect>();
            Assert(map.Reachable("lower", map.startAt, false).Contains("upper"), "Open up-exit route restores reachability");
        }
        static void CaveSafety()
        {
            var map = RoomMapData.Cave(); var fallen = new HashSet<string>();
            foreach (var r in map.rooms) for (int i = 0; i < r.surfaces.Length; i++) if (r.surfaces[i].crumble) fallen.Add(r.SurfaceKey(i));
            foreach (var r in map.rooms)
            {
                foreach (var e in r.exits)
                    Assert(RoomMap.BodyClear(map.Find(e.target), e.arrival) && RoomMap.TrySafeGround(map.Find(e.target), e.arrival, fallen, false, out _), r.id + " arrival stays safe without crumbles");
                if (r.shrine) Assert(RoomMap.TrySafeGround(r, r.rest, fallen, true, out _), r.id + " shrine remains safe");
            }
            foreach (bool without in new[] { false, true }) foreach (var g in map.regions)
                Assert(map.Reachable(g.entry, g.at, without).Count == 19, "Every region reaches all 19 rooms; fallen=" + without);
        }
        static void AllExits(GameRoot root)
        {
            root.roomMapOverride = null; root.roomProgress = new RoomProgress(); root.LoadZone(6, true); var w = root.world; int count = 0;
            // Bekçiler ölü kabul edilir; final bekçisi yaşamaya devam eder ki final odasının kilidi ayrı sınansın.
            foreach (var r in w.zone.rooms.rooms) foreach (var spawn in r.spawns) if (spawn.keeper && spawn.id != w.zone.rooms.finale) w.progress.killed.Add(spawn.id);
            foreach (var r in w.zone.rooms.rooms) foreach (var e in r.exits)
            {
                w.MoveToRoom(r.id, RoomMap.FindSafeGround(r, r.bounds.center, w.progress.fallen, out var safe) ? safe : w.zone.rooms.startAt);
                // Final bekçisi bu testte odada kalır, kapısı ayrı bir mevcut regresyonda sınanır.
                if (r.id == "r2_taht")
                {
                    Assert(w.Sealed && !w.ExitOpen(e), "Living final keeper seals the down exit");
                    foreach (var actor in w.enemies.ToArray()) if (actor.boss) w.Damage(actor, 100000, 1, true, true);
                    Assert(!w.ExitOpen(e), "Final room exit stays closed during completion");
                    continue;
                }
                var bounds = r.bounds; float mid = (e.from + e.to) * .5f;
                w.player.Enter(ActionState.Fall); w.player.grounded = false;
                w.player.position = e.side switch {
                    ExitSide.L => new Vector2(bounds.xMin + .01f, e.from + .1f),
                    ExitSide.R => new Vector2(bounds.xMax - .01f, e.from + .1f),
                    ExitSide.U => new Vector2(mid, bounds.yMax - RoomMap.UpExitDepth - .01f),
                    _ => new Vector2(mid, bounds.yMin + .01f)
                };
                w.player.velocity = e.side switch { ExitSide.U => new Vector2(0, 5), ExitSide.D => new Vector2(0, -5), _ => Vector2.zero };
                int direction = e.side == ExitSide.L ? -1 : e.side == ExitSide.R ? 1 : 0;
                for (int i = 0; i < 10 && w.transition <= 0; i++) w.Simulate(Dt, new InputFrame { move = direction, jumpHeld = true }, false);
                Assert(w.transition > 0, r.id + " " + e.side + " starts transition to " + e.target);
                float clock = w.clock; int version = w.roomVersion;
                for (int i = 0; i < 10; i++) { var at = w.player.position; w.Simulate(Dt, default, false); Assert(w.clock == clock && w.player.position == at, "Before-swap simulation frozen"); }
                while (w.roomVersion == version) w.Simulate(Dt, default, false);
                Assert(w.room.id == e.target && Vector2.Distance(w.player.position, e.arrival) < .001f, r.id + " exact arrival in " + e.target);
                if (e.side == ExitSide.U) Assert(w.player.velocity.y >= 4, "Upward velocity carried");
                if (e.side == ExitSide.D) Assert(w.player.velocity.y <= 0, "Downward velocity carried");
                while (w.transition > 0) { var at = w.player.position; w.Simulate(Dt, default, false); Assert(w.clock == clock && w.player.position == at, "After-swap simulation frozen"); }
                Assert(w.roomVersion == version + 1, "Exactly one swap per fade"); count++;
            }
            int expected = 0; foreach (var r in w.zone.rooms.rooms) expected += r.exits.Length;
            Assert(count == expected - 1, "Every directed exit except sealed finale tested: " + count + "/" + expected);
            Debug.Log("KARAMANI_ROOM_EXITS_PASS · " + count + " real directed exits; final keeper exit remains sealed by existing finale tests");
        }

        static void CrumbleJumps(GameRoot root)
        {
            int jumps = 0;
            foreach (int direction in new[] { 1, -1 })
            {
                root.roomMapOverride = null; root.roomProgress = new RoomProgress(); root.LoadZone(6, true); var w = root.world;
                var r = w.zone.rooms.Find("r0_ucurum"); w.MoveToRoom(r.id, new Vector2(r.bounds.xMin + 10, r.bounds.yMin + 3));
                var route = new List<Surface>(); foreach (var s in r.surfaces) if (Mathf.Abs(s.y - (r.bounds.yMin + 3)) < .01f) route.Add(s);
                route.Sort((a, b) => a.left.CompareTo(b.left)); if (direction < 0) route.Reverse();
                Assert(route.Count == 6, "Two banks plus all four floor-level crumble stones");
                for (int k = 0; k < route.Count - 1; k++)
                {
                    var from = route[k]; var to = route[k + 1]; var p = w.player;
                    p.Enter(ActionState.Idle); p.position = new Vector2(direction > 0 ? from.right - .3f : from.left + .3f, from.y);
                    p.velocity = new Vector2(direction * RoomMap.RunSpeed, 0); p.grounded = true; p.dropTimer = 0; p.grabCooldown = 1; p.view.ResetContacts();
                    bool landed = false;
                    for (int frame = 0; frame < 180; frame++)
                    {
                        w.Simulate(Dt, new InputFrame { move = direction, jump = frame == 0, jumpHeld = true }, false);
                        if (frame > 5 && p.grounded)
                        { landed = Mathf.Abs(p.position.y - to.y) < .05f && p.position.x >= to.left && p.position.x <= to.right; break; }
                    }
                    Assert(landed && p.health == p.maxHealth, "Real jump " + direction + ": " + from.left + " -> " + to.left + " lands at " + p.position);
                    jumps++;
                }
            }
            Assert(jumps == 10, "Five real jumps per direction"); Debug.Log("KARAMANI_CRUMBLE_JUMPS_PASS · 10 actual-input jumps, 4 floor-level stones, both directions");
        }
    }
}
