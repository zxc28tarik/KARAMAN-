using System;
using System.Collections.Generic;
using UnityEngine;

namespace KaramaniReborn.Editor
{
    // Oda sisteminin (Docs/specs/2026-10-12-goblin-part2-design.md §8.2, plan Görev 4) otomatik denetimi.
    // Deneme haritası (RoomMap.Test): start (1x1, yol taşı) -> corridor (2x1) -> shaft (1x2, yukarı) -> keeper (1x1, Kırçıl).
    // Bölüm 5'in görünüşüyle kurulur; bitince harita geçersiz kılınır (sonraki denetimler doğrusal bölümleri kullanır).
    static class RoomTests
    {
        const float S = RoomMap.ScreenWidth, H = RoomMap.ScreenHeight, Dt = 1f / 120;

        public static void Verify(GameRoot root)
        {
            try
            {
                Data();
                Transition(root);
                Walls(root);
                Camera(root);
                Shaft(root);
                Persistence(root);
                SaveAndDeath(root);
                Rope(root);
                Crumble(root);
                CrumbleHang(root);
                AbyssFall(root);
                Keeper(root);
                RegionGate(root);
                Shrine(root);
                OldSave(root);
                Maps(root);
                Shots(root);
                Linear(root);
            }
            finally { root.roomMapOverride = null; root.roomProgress = new RoomProgress(); }
            Debug.Log("KARAMANI_ROOMS_PASS · test map valid (4 rooms 1x1 / 2x1 / 1x2 / 1x1), exit -> arrival point with a 0.25 s fade that freezes enemies, walls and ceiling outside exit spans, camera inside room bounds (1x1 = one screen), shaft climbed with real jumps + double jump through an up exit, killed ordinary + keeper stay dead and a damaged survivor keeps its health, kills survive save/load and death, rope grab / climb 2.2 u/s / jump off, crumbling ledge falls after 0.6 s and stays fallen (room, save/load, death), abyss 25 damage + last safe ground, keeper room sealed until the keeper dies, region gate opens after the region keeper, shrine checkpoint (room, x, y) for save and respawn, old save loads as before, visited rooms on the minimap and the pause map, zones 0-5 linear, zone 6 the cave map");
        }

        static void Assert(bool ok, string message) => EnemyTests.Assert(ok, message);

        // Deneme haritasıyla bölüm 5 (yeni ilerleme): oyuncu haritanın başında
        static GameWorld Rooms(GameRoot root, RoomMap map = null)
        {
            root.roomMapOverride = map ?? RoomMap.Test(); root.roomProgress = new RoomProgress();
            root.LoadZone(5, true); root.chapterTime = 0;
            return root.world;
        }

        static void Step(GameWorld w, float seconds, Func<int, InputFrame> input = null, bool ai = false)
        {
            int steps = Mathf.RoundToInt(seconds * 120);
            for (int i = 0; i < steps; i++) w.Simulate(Dt, input?.Invoke(i) ?? new InputFrame(), ai);
        }

        // Oyuncuyu bir noktaya koyar: zemindeyse ayakta, değilse havada
        static void Place(GameWorld w, Vector2 at, bool grounded = true)
        {
            var p = w.player; p.Enter(ActionState.Idle); p.position = at; p.velocity = Vector2.zero; p.grounded = grounded; p.rope = -1; p.view.ResetContacts();
        }

        static void Go(GameWorld w, string room, Vector2 at, bool grounded = true) { w.MoveToRoom(room, at); Place(w, at, grounded); }

        // Gerçek girdiyle bir geçitten geçer: oda değişip kararma bitene dek; varış anındaki konumu döner
        static Vector2 Cross(GameWorld w, string target, Func<int, InputFrame> input, float max = 6, bool ai = false)
        {
            Vector2 arrived = new Vector2(float.NaN, float.NaN); string from = w.room.id;
            for (int i = 0; i < max * 120 && !(w.room.id == target && w.transition <= 0); i++)
            {
                w.Simulate(Dt, input(i), ai);
                if (float.IsNaN(arrived.x) && w.room.id == target) arrived = w.player.position;
            }
            Assert(w.room.id == target && w.transition <= 0, "Did not cross from " + from + " to " + target + ", now in " + w.room.id + " at " + w.player.position);
            return arrived;
        }

        static bool HasCrumble(GameWorld w) => Array.Exists(w.zone.surfaces, s => s.crumble);

        // Yapı: harita denetimi temiz, oda boyları, bayraklar; doğrusal bölümlerde oda yok
        static void Data()
        {
            var map = RoomMap.Test(); var errors = map.Validate();
            Assert(errors.Count == 0, "Test room map is invalid: " + string.Join("; ", errors));
            Assert(map.rooms.Length == 4, "Test map has 4 rooms");
            Vector2 Size(string id) { var b = map.Find(id).bounds; return new Vector2(b.width / S, b.height / H); }
            Assert(Size("start") == new Vector2(1, 1) && Size("corridor") == new Vector2(2, 1) && Size("shaft") == new Vector2(1, 2) && Size("keeper") == new Vector2(1, 1), "Room sizes 1x1, 2x1, 1x2, 1x1");
            Assert(map.Find("start").shrine && map.Find("keeper").keeper && map.Find("keeper").spawns[0].keeper && map.Find("keeper").spawns[0].id == "keeper.0", "Shrine and keeper flags, spawn ids");
            // Bozuk haritayı yakalar
            var broken = RoomMap.Test(); broken.Find("corridor").exits[1].target = "nowhere"; broken.Find("start").surfaces[3].y = 14;
            Assert(broken.Validate().Count >= 2, "Validate must catch a missing exit target and an unreachable ledge");
            Hardened();
            Cave();
        }

        // Görev 5'te sıkılaşan denetim: her kural bozuk bir deneme haritasında yakalanır
        static void Hardened()
        {
            bool Caught(Action<RoomMap> breakIt, string text)
            {
                var m = RoomMap.Test(); breakIt(m); var errors = m.Validate();
                return errors.Exists(e => e.Contains(text));
            }
            Assert(Caught(m => m.Find("shaft").exits[1].arrival = new Vector2(100, 2 * H + 3), "shaft: arrival"), "An up-exit arrival over the hole (no ground) is caught");
            Assert(Caught(m => { m.Find("keeper").exits[0].arrival = new Vector2(91, 41.5f); m.Find("shaft").surfaces[0].left = 95; }, "keeper: arrival"), "A down-exit arrival with no ground below is caught");
            Assert(Caught(m => m.Find("start").surfaces[1].y = 3 + 2.2f, "out of reach"), "A 2.2 rise without a double-jump mark is caught");
            Assert(!Caught(m => { m.Find("start").surfaces[1].y = 3 + 2.2f; m.Find("start").surfaces[1].doubleJump = true; m.Find("start").surfaces[2].y = 3 + 2.2f + 1.7f; m.Find("start").surfaces[3].y = 3 + 2.2f + 3.4f; }, "out of reach"),
                "A 2.2 rise marked as a double-jump spot is allowed");
            Assert(Caught(m => m.Find("shaft").surfaces[11].doubleJump = false, "out of reach"), "The shaft's 2.8 step needs its double-jump mark");
            Assert(Caught(m => m.Find("corridor").surfaces[2].oneWay = false, "must be one-way"), "A solid crumbling surface is caught");
            Assert(Caught(m => m.Find("shaft").ropes[0].top = 2 * H - .5f, "rope 0 must lie inside"), "A rope ending under the ceiling line is caught");
            Assert(Caught(m => m.Find("shaft").ropes[0].x = 3 * S - 1, "rope 0 must lie inside"), "A rope outside its room is caught");
            Assert(Caught(m => m.Find("shaft").ropes[0].bottom = 7, "rope 0 bottom"), "A rope hanging out of reach is caught");
            Assert(Caught(m => m.Find("corridor").spawns[1].id = "corridor.0", "duplicate"), "A duplicate spawn id is caught");
            Assert(Caught(m => m.Find("corridor").exits[1].from = 20, "matching return exit"), "An exit whose span misses the return exit is caught");
            Assert(Caught(m => m.Find("keeper").bounds = RoomMap.Cell(3, 1, 1, 1), "overlaps"), "Overlapping rooms are caught");
            // Kalıcı kimlik: key verilmiş yüzey sıradan bağımsızdır; deneme haritası sırayla devam eder
            var t = RoomMap.Test(); Assert(t.Find("corridor").SurfaceKey(2) == "corridor#2", "Test map keys stay index based");
            t.Find("corridor").surfaces[2].key = "k"; Assert(t.Find("corridor").SurfaceKey(2) == "corridor#k", "A keyed surface uses its key");
            var all = RoomMap.Test().Reachable("start", new Vector2(4, 3), false);
            Assert(all.Count == 4, "Every test room is reachable: " + string.Join(",", all));
        }

        // Mağara haritası (Resources/Maps/cave.json, Görev 5): denetim temiz, bütün odalara giriş odasından ve ufalanan
        // kayalar düşmüşken de varılır, bölge düşman sayıları spec §8.3, kimlikler kalıcı
        static void Cave()
        {
            var cave = RoomMapData.Cave(); var errors = cave.Validate();
            Assert(errors.Count == 0, "Cave map is invalid: " + string.Join("; ", errors));
            Assert(cave.rooms.Length == 19 && cave.regions.Length == 3 && cave.finale == "r2_taht.karadis", "Cave map: 19 rooms, 3 regions, Kara Diş is the finale");
            foreach (var withoutCrumbles in new[] { false, true })
                foreach (var g in cave.regions)
                {
                    var reached = cave.Reachable(g.entry, g.at, withoutCrumbles); var missing = new List<string>();
                    foreach (var r in cave.rooms) if (!reached.Contains(r.id)) missing.Add(r.id);
                    Assert(missing.Count == 0, "From " + g.entry + (withoutCrumbles ? " with every crumbling ledge fallen" : "") + " unreachable: " + string.Join(",", missing));
                }
            int crumbles = 0; foreach (var r in cave.rooms) foreach (var s in r.surfaces) if (s.crumble) crumbles++;
            Assert(crumbles >= 3 && cave.Find("r0_ucurum").SurfaceKey(2) == "r0_ucurum#k1", "Crumbling ledges have stable keys: " + crumbles);
            Assert(cave.Find("r0_inler").spawns[3].id == "r0_inler.pusucu" && cave.Find("r0_inler").spawns[3].perch == 0, "Spawn ids are stable names; a Pusucu is bound to its perch");
            var expected = new[]
            {
                new Dictionary<EnemyRole, int> { [EnemyRole.Bicakci] = 3, [EnemyRole.Pusucu] = 2, [EnemyRole.GoblinKalkanli] = 2, [EnemyRole.Comlekci] = 1, [EnemyRole.Kaba] = 1, [EnemyRole.Kircil] = 1 },
                new Dictionary<EnemyRole, int> { [EnemyRole.Bicakci] = 3, [EnemyRole.GoblinKalkanli] = 2, [EnemyRole.ZehirliOkcu] = 1, [EnemyRole.Comlekci] = 2, [EnemyRole.Kaba] = 1, [EnemyRole.Catal] = 1 },
                new Dictionary<EnemyRole, int> { [EnemyRole.Pusucu] = 2, [EnemyRole.Kaba] = 1, [EnemyRole.KaraDis] = 1 },
            };
            for (int g = 0; g < 3; g++)
            {
                var census = cave.Census(g); bool same = census.Count == expected[g].Count;
                foreach (var kv in expected[g]) same &= census.TryGetValue(kv.Key, out var c) && c == kv.Value;
                Assert(same, "Region " + g + " enemy counts differ from spec 8.3");
                foreach (var k in cave.KeepersOf(g)) Assert(cave.Find(k.id.Split('.')[0]).keeper, "Region " + g + " keeper " + k.id + " stands in a keeper room");
            }
        }

        // Sağa yürüyünce sonraki odanın varış noktasına geçer; .25 sn kararma, ortasında oda değişir, bu sürede düşmanlar donar
        static void Transition(GameRoot root)
        {
            var w = Rooms(root);
            Assert(w.room.id == "start" && w.player.position == new Vector2(4, 3) && w.room.bounds == RoomMap.Cell(0, 0, 1, 1), "Starts in the start room at the start point: " + w.room.id + " " + w.player.position);
            Place(w, new Vector2(26, 3));
            var exit = w.room.exits[0];
            int frame = 0, began = -1, swapped = -1, ended = -1; Vector2 arrived = Vector2.zero; float darkest = 0, hudDark = 0;
            Actor watched = null; Vector2 watchedAt = Vector2.zero; float watchedTime = 0; bool frozen = true;
            for (; frame < 600 && ended < 0; frame++)
            {
                w.Simulate(Dt, new InputFrame { move = 1 }, true);
                if (began < 0 && w.transition > 0) began = frame;
                if (swapped < 0 && w.room.id == "corridor")
                {
                    swapped = frame; arrived = w.player.position; watched = w.enemies[0]; watchedAt = watched.position; watchedTime = watched.stateTime;
                    root.hud.Tick(0); hudDark = root.hud.FadeAlpha;
                }
                else if (watched != null && w.transition > 0) frozen &= watched.position == watchedAt && watched.stateTime == watchedTime && w.player.position == arrived;
                darkest = Mathf.Max(darkest, w.FadeAlpha);
                if (began >= 0 && w.transition <= 0) ended = frame;
            }
            Assert(swapped >= 0 && (arrived - exit.arrival).sqrMagnitude < 1e-6f, "Walking right through the exit must arrive at " + exit.arrival + ", arrived " + arrived + " in " + w.room.id);
            Assert(Mathf.Abs(ended - began - GameWorld.RoomFade * 120) <= 1.5f && Mathf.Abs(swapped - began - GameWorld.RoomFade * 60) <= 1.5f, "Fade 0.25 s, room swap at its middle: began " + began + ", swapped " + swapped + ", ended " + ended);
            Assert(darkest > .9f && hudDark > .9f, "The screen fades out and in: world " + darkest + ", HUD " + hudDark);
            Assert(frozen, "Enemies and the player must not move during the transition");
            Assert(w.player.grounded && w.player.velocity.x > 3, "Walking continues after the transition: grounded " + w.player.grounded + ", vx " + w.player.velocity.x);
            Assert(w.enemies.Count == 2 && w.enemies.TrueForAll(e => e.spawnId != null && e.spawnId.StartsWith("corridor.")), "The corridor's enemies spawn on entry");
            Step(w, .1f, null, true);
            Assert(watched.stateTime > watchedTime, "Enemies resume after the fade");
            // Geri: eski odanın düşmanları kalkar (start'ta düşman yok)
            Cross(w, "start", i => new InputFrame { move = -1 });
            Assert(w.enemies.Count == 0 && w.room.id == "start", "Leaving despawns the corridor's enemies: " + w.enemies.Count);
        }

        // Duvarlar ve tavan: geçit aralıklarının dışında geçilmez
        static void Walls(GameRoot root)
        {
            var w = Rooms(root); var b = w.room.bounds; float inside = RoomMap.WallInset + KinematicMotor.BodyHalf;
            Place(w, new Vector2(3, 3));
            Step(w, 1.5f, i => new InputFrame { move = -1 });
            Assert(w.room.id == "start" && Mathf.Abs(w.player.position.x - (b.xMin + inside)) < .02f, "Left wall (no exit) must stop the player at " + (b.xMin + inside) + ": " + w.player.position);
            // Sağ duvar, geçidin (y 3-8) üstünde: 8.1'deki çıkıntıda sağa yürümek odadan çıkarmaz
            Place(w, new Vector2(25, 8.1f));
            Step(w, 1.5f, i => new InputFrame { move = 1 });
            Assert(w.room.id == "start" && w.transition <= 0 && Mathf.Abs(w.player.position.x - (b.xMax - inside)) < .02f && Mathf.Abs(w.player.position.y - 8.1f) < .01f,
                "Right wall above the exit span must block: " + w.player.position + " in " + w.room.id);
            // Tavan: zıplayan baş tavana çarpar
            Place(w, new Vector2(6, 18), false); w.player.velocity.y = 9;
            float head = 0;
            Step(w, .4f, i => { head = Mathf.Max(head, w.player.position.y + KinematicMotor.BodyHeight(w.player)); return new InputFrame { jumpHeld = true }; });
            Assert(head <= b.yMax - RoomMap.WallInset + .01f && head > b.yMax - RoomMap.WallInset - .05f, "The ceiling must stop the head at " + (b.yMax - RoomMap.WallInset) + ", reached " + head);
            // Düşman da duvardan geçemez
            Go(w, "corridor", new Vector2(70, 3));
            var e = w.enemies.Find(a => a.spawnId == "corridor.1"); e.position = new Vector2(85.5f, 3); e.velocity = new Vector2(6, 0); e.view.ResetContacts();
            Step(w, .5f, null, true);
            Assert(e.position.x <= w.room.bounds.xMax - inside + .01f, "An enemy must stay in the room: " + e.position);
        }

        // Kamera: görüş 28.8 x 21.6, oda sınırları içinde (köşeler); 1x1 oda tam bir ekran
        static void Camera(GameRoot root)
        {
            var w = Rooms(root); var cam = root.gameCamera;
            void Check(string room, Vector2 at, string label)
            {
                if (w.room.id != room) w.MoveToRoom(room, at);
                Place(w, at); root.TickCamera(0, true);
                var b = w.room.bounds; float hh = cam.orthographicSize, hw = hh * cam.aspect; Vector3 c = cam.transform.position;
                var view = Rect.MinMaxRect(c.x - hw, c.y - hh, c.x + hw, c.y + hh);
                Assert(Mathf.Abs(view.width - S) < .001f && Mathf.Abs(view.height - H) < .001f, "View must be one screen 28.8 x 21.6: " + view.size);
                Assert(view.xMin >= b.xMin - .001f && view.xMax <= b.xMax + .001f && view.yMin >= b.yMin - .001f && view.yMax <= b.yMax + .001f, label + ": camera view " + view + " leaves room " + b);
            }
            Check("start", new Vector2(4, 3), "start left"); Check("start", new Vector2(27.9f, 8.1f), "start top right");
            Assert(root.gameCamera.transform.position.x == S * .5f && root.gameCamera.transform.position.y == H * .5f, "A 1x1 room shows exactly one screen (camera fixed at its center)");
            Check("corridor", new Vector2(S + 1, 3), "corridor left"); Assert(Mathf.Abs(cam.transform.position.x - (S + S * .5f)) < .001f, "Corridor camera clamps at the left bound");
            Check("corridor", new Vector2(3 * S - 1, 3), "corridor right"); Assert(Mathf.Abs(cam.transform.position.x - (3 * S - S * .5f)) < .001f, "Corridor camera clamps at the right bound");
            Check("shaft", new Vector2(100, 3), "shaft bottom"); Assert(Mathf.Abs(cam.transform.position.y - H * .5f) < .001f, "Shaft camera clamps at the bottom");
            Check("shaft", new Vector2(100, 41.5f), "shaft top"); Assert(Mathf.Abs(cam.transform.position.y - (2 * H - H * .5f)) < .001f, "Shaft camera clamps at the top");
            Check("shaft", new Vector2(100, 22.3f), "shaft middle"); Assert(cam.transform.position.y > H * .5f + 1 && cam.transform.position.y < 1.5f * H - 1, "Shaft camera follows the player vertically");
            Check("keeper", new Vector2(106, 2 * H + 3), "keeper");
            // Yürürken (yumuşak takip) her karede içeride
            Go(w, "corridor", new Vector2(S + 2, 3)); root.TickCamera(0, true);
            bool inside = true;
            for (int i = 0; i < 480; i++)
            {
                w.Simulate(Dt, new InputFrame { move = i < 400 ? 1 : -1 }, false);
                if (i % 2 == 1) root.TickCamera(1f / 60);
                Vector3 c = cam.transform.position; var b = w.room.bounds;
                inside &= c.x - S * .5f >= b.xMin - .001f && c.x + S * .5f <= b.xMax + .001f && c.y - H * .5f >= b.yMin - .001f && c.y + H * .5f <= b.yMax + .001f;
            }
            Assert(inside, "The following camera left the corridor bounds");
        }

        // Kuyu: gerçek zıplama girdisiyle (tek ve çift zıplama) basamaklardan çıkılır, üst geçitten bekçi odasına
        static void Shaft(GameRoot root)
        {
            var w = Rooms(root); Go(w, "shaft", new Vector2(100, 3));
            var pl = w.player; float takeoff = 3; int still = 0, jumps = 0; bool doubled = false; Vector2 arrived = new Vector2(float.NaN, 0);
            float NextAbove(float y)
            {
                float best = float.PositiveInfinity;
                foreach (var s in w.zone.surfaces) if (pl.position.x >= s.left && pl.position.x <= s.right && s.y > y + .05f) best = Mathf.Min(best, s.y);
                return best;
            }
            for (int i = 0; i < 120 * 90 && (w.room.id != "keeper" || w.transition > 0); i++)
            {
                bool jump = false;
                if (pl.grounded) { if (++still > 6) { jump = true; takeoff = pl.position.y; still = 0; jumps++; } }
                else { still = 0; if (pl.velocity.y < 0 && pl.airJumps > 0 && NextAbove(takeoff) > pl.position.y + .1f) { jump = true; doubled = true; } }
                w.Simulate(Dt, new InputFrame { jump = jump, jumpHeld = true }, false);
                if (float.IsNaN(arrived.x) && w.room.id == "keeper") arrived = pl.position;
            }
            var up = w.zone.rooms.Find("shaft").exits[1];
            Assert(w.room.id == "keeper" && (arrived - up.arrival).sqrMagnitude < 1e-6f, "Climbing the shaft must reach the keeper room through the up exit: room " + w.room.id + ", arrived " + arrived + ", player " + pl.position + ", jumps " + jumps);
            Assert(doubled && jumps >= 20, "The climb used single jumps and a double jump: jumps " + jumps + ", double " + doubled);
            Step(w, 1.5f);
            Assert(pl.grounded && Mathf.Abs(pl.position.y - (2 * H + 3)) < .01f && w.Sealed, "Lands on the keeper room floor, room sealed: " + pl.position);
        }

        // Ölen (sıradan ve bekçi) bir daha doğmaz; yaralı sağ kalan canını korur
        static void Persistence(GameRoot root)
        {
            var w = Rooms(root); Go(w, "corridor", new Vector2(31, 3));
            var a = w.enemies.Find(e => e.spawnId == "corridor.0"); var b = w.enemies.Find(e => e.spawnId == "corridor.1");
            w.Damage(a, 1000, 1, true, true, w.player); w.Damage(b, 12, 1, false, true, w.player);
            float hp = b.health;
            Assert(a.Dead && w.progress.killed.Contains("corridor.0") && hp == b.maxHealth - 12, "Setup: one killed and recorded, one damaged to " + hp);
            Place(w, new Vector2(30, 3));
            Cross(w, "start", i => new InputFrame { move = -1 });
            Place(w, new Vector2(27, 3));
            Cross(w, "corridor", i => new InputFrame { move = 1 });
            Assert(w.enemies.Count == 1 && w.enemies[0].spawnId == "corridor.1", "The killed Bıçakçı must not respawn: " + w.enemies.Count);
            Assert(w.enemies[0].health == hp && w.enemies[0].maxHealth == b.maxHealth, "The damaged survivor keeps its health: " + w.enemies[0].health + " (expected " + hp + ")");
            // Bekçi: öldü, odadan çıkıp dönünce yok ve oda mühürsüz
            Go(w, "keeper", new Vector2(106, 2 * H + 3));
            var keeper = w.enemies.Find(e => e.boss);
            Assert(keeper != null && keeper.role == EnemyRole.Kircil && w.Sealed, "Setup: the keeper waits in its sealed room");
            w.Damage(keeper, 5000, 1, true, true, w.player);
            Go(w, "shaft", new Vector2(100, 3)); Go(w, "keeper", new Vector2(106, 2 * H + 3));
            Assert(w.enemies.Count == 0 && !w.Sealed, "The killed keeper must stay dead and the room unsealed");
        }

        // Ölümler kayıtla ve oyuncunun ölümüyle korunur
        static void SaveAndDeath(GameRoot root)
        {
            var w = Rooms(root); Go(w, "corridor", new Vector2(31, 3));
            w.Damage(w.enemies.Find(e => e.spawnId == "corridor.0"), 1000, 1, true, true, w.player);
            Assert(Array.IndexOf(root.CurrentSave.killed, "corridor.0") >= 0, "A kill is written to the save at once");
            string json = JsonUtility.ToJson(root.CurrentSave);
            // Ölüm: yol taşından (henüz dinlenilmedi: haritanın başı) yeniden doğar; öldürülen ölü kalır
            w.Damage(w.player, 1000, 1, true, true); root.Respawn(); w = root.world;
            Assert(!w.player.Dead && w.room.id == "start", "Respawn after death: " + w.room.id);
            Go(w, "corridor", new Vector2(31, 3));
            Assert(w.enemies.Count == 1 && w.enemies[0].spawnId == "corridor.1", "A kill must survive the player's death");
            // Kayıttan (yeni açılış gibi): öldürülen ölü kalır
            root.roomProgress = new RoomProgress();
            root.LoadFromSave(GameRoot.ParseSave(json)); w = root.world;
            Assert(w.room != null && w.progress.killed.Contains("corridor.0"), "Kills load from the save");
            Go(w, "corridor", new Vector2(31, 3));
            Assert(w.enemies.Count == 1 && w.enemies[0].spawnId == "corridor.1", "A kill must survive save and load");
        }

        // İp: yukarıya basınca tutunur, 2.2 birim/sn tırmanır ve iner, zıplayınca normal zıplamayla bırakır
        static void Rope(GameRoot root)
        {
            var w = Rooms(root); Go(w, "shaft", new Vector2(110.2f, 3)); var pl = w.player;
            w.Simulate(Dt, new InputFrame { up = true }, false);
            Assert(pl.state == ActionState.Rope && pl.rope == 0 && pl.position.x == 110, "Pressing up near the rope grabs it: " + pl.state + " " + pl.position);
            Step(w, 1f, i => new InputFrame { up = true });
            Assert(Mathf.Abs(pl.position.y - (3 + GameWorld.RopeSpeed)) < .03f && pl.view.Clip == "climb", "Climbs up 2.2 u/s with the climb clip: y " + pl.position.y + ", clip " + pl.view.Clip);
            Step(w, .5f, i => new InputFrame { down = true });
            Assert(Mathf.Abs(pl.position.y - (3 + GameWorld.RopeSpeed * .5f)) < .03f && pl.state == ActionState.Rope, "Climbs down 2.2 u/s: y " + pl.position.y);
            Step(w, 7f, i => new InputFrame { up = true });
            Assert(Mathf.Abs(pl.position.y - (16 - GameWorld.RopeHands)) < .01f, "The rope top holds the hands: y " + pl.position.y);
            w.Simulate(Dt, new InputFrame { jump = true, jumpHeld = true, move = 1 }, false);
            Assert(pl.state != ActionState.Rope && pl.rope < 0 && pl.velocity.y > 8, "Jump leaves the rope with a normal jump: " + pl.state + " vy " + pl.velocity.y);
            Step(w, 1.5f, i => new InputFrame { move = 1, jumpHeld = true });
            Assert(pl.grounded && Mathf.Abs(pl.position.y - 14.6f) < .01f && pl.position.x > 111, "Jumping off the rope top reaches the scaffold: " + pl.position);
            // Alt uçta aşağı basmak bırakır
            Place(w, new Vector2(110, 3));
            w.Simulate(Dt, new InputFrame { up = true }, false);
            Step(w, .2f, i => new InputFrame { down = true });
            Assert(pl.state != ActionState.Rope && pl.grounded && pl.position.y == 3, "Down at the rope bottom lets go: " + pl.state);
            // İpteyken oda değişirse ip bırakılır: Rope durumunda ip -1 kalmaz (bırakıştan sonraki .3 sn tutunma beklemesi geçer)
            Step(w, .4f); Place(w, new Vector2(110, 3));
            w.Simulate(Dt, new InputFrame { up = true }, false);
            Assert(pl.state == ActionState.Rope, "Setup: on the rope again");
            w.MoveToRoom("corridor", new Vector2(80, 3));
            Assert(pl.state == ActionState.Fall && pl.rope < 0, "A room change leaves the rope state: " + pl.state + " rope " + pl.rope);
            Step(w, .5f);
            Assert(pl.grounded && pl.state != ActionState.Rope, "After the room change the player lands normally: " + pl.state);
        }

        // Ufalanan kaya: .6 sn titrer, düşer; bir daha gelmez: odadan çıkıp dönünce, kayıttan yükleyince ve ölünce de düşmüş
        static void Crumble(GameRoot root)
        {
            var w = Rooms(root); Go(w, "corridor", new Vector2(63.5f, 4.6f)); var pl = w.player;
            const string key = "corridor#2";
            Assert(HasCrumble(w), "Setup: the crumbling ledge is there");
            Step(w, .5f);
            Assert(HasCrumble(w) && pl.grounded && Mathf.Abs(pl.position.y - 4.6f) < .01f, "The ledge still holds at 0.5 s");
            Step(w, .15f);
            Assert(!HasCrumble(w) && w.progress.fallen.Contains(key), "The ledge falls after 0.6 s");
            Step(w, 1f);
            Assert(pl.grounded && Mathf.Abs(pl.position.y - 3) < .01f, "The player drops to the floor: " + pl.position);
            Step(w, 5f);
            Assert(!HasCrumble(w), "A fallen ledge never returns");
            Go(w, "start", new Vector2(27, 3)); Go(w, "corridor", new Vector2(31, 3));
            Assert(!HasCrumble(w), "The ledge stays fallen after leaving and re-entering the room");
            Assert(Array.IndexOf(root.CurrentSave.fallen, key) >= 0, "The fallen ledge is written to the save");
            string json = JsonUtility.ToJson(root.CurrentSave);
            w.Damage(pl, 1000, 1, true, true); root.Respawn(); w = root.world;
            Go(w, "corridor", new Vector2(31, 3));
            Assert(!HasCrumble(w), "The ledge stays fallen after the player's death");
            root.roomProgress = new RoomProgress(); root.LoadFromSave(GameRoot.ParseSave(json)); w = root.world;
            Go(w, "corridor", new Vector2(31, 3));
            Assert(!HasCrumble(w), "The ledge stays fallen after save and load");
            // Düşmemiş kaya başka ilerlemede yerinde
            w = Rooms(root); Go(w, "corridor", new Vector2(31, 3));
            Assert(HasCrumble(w), "A fresh journey has the ledge");
        }

        // Ufalanan kayanın kenarında asılıyken kaya düşerse oyuncu bırakır ve düşer (havada asılı kalmaz)
        static void CrumbleHang(GameRoot root)
        {
            var w = Rooms(root); Go(w, "corridor", new Vector2(31, 3)); var pl = w.player;
            const int index = 2; var s = w.room.surfaces[index];
            Assert(s.crumble, "Setup: surface 2 of the corridor is the crumbling ledge");
            pl.Enter(ActionState.Hang); pl.ledge = new Vector2(s.left, s.y); pl.face = 1;
            pl.position = new Vector2(s.left - .3f, s.y - 1.78f); pl.velocity = Vector2.zero; pl.grounded = false; pl.view.ResetContacts();
            Step(w, .3f);
            Assert(pl.state == ActionState.Hang, "Setup: he hangs from a held ledge: " + pl.state);
            w.progress.fallen.Add(w.room.SurfaceKey(index)); w.RefreshRoom();
            Step(w, .1f);
            Assert(pl.state != ActionState.Hang, "He lets go when the held ledge falls: " + pl.state);
            Step(w, 1.5f);
            Assert(pl.grounded && pl.position.y < s.y - 1, "He drops to the floor below: " + pl.position);
        }

        // Uçurum: 25 hasar (geri itme yok), son sağlam zemine dönüş
        static void AbyssFall(GameRoot root)
        {
            var w = Rooms(root); Go(w, "corridor", new Vector2(46, 3)); var pl = w.player;
            Step(w, .5f);
            float before = pl.health; int frames = 0;
            while (pl.health == before && frames++ < 600) w.Simulate(Dt, new InputFrame { move = 1 }, false);
            Assert(pl.health == before - GameWorld.AbyssDamage && !pl.Dead, "The abyss costs 25 health: " + (before - pl.health));
            Assert(pl.knockback == 0 && pl.grounded && Mathf.Abs(pl.position.y - 3) < .01f && pl.position.x > 49 && pl.position.x <= 50 - .3f + .01f,
                "Returned to the last safe ground before the pit without knockback: " + pl.position + ", knockback " + pl.knockback);
            Assert(w.room.id == "corridor", "The abyss does not change the room");
        }

        // Bekçi odası: girince geçitler mühürlenir (kapı çizimi + fiziksel engel), bekçi ölünce açılır; can çubuğu bekçiyi gösterir
        static void Keeper(GameRoot root)
        {
            var w = Rooms(root); Go(w, "keeper", new Vector2(106, 2 * H + 3)); var pl = w.player;
            var keeper = w.enemies.Find(e => e.boss);
            Assert(w.Sealed && w.gateArt.Count > 0 && w.BarTarget == keeper && Mathf.Abs(keeper.position.x - pl.position.x) > 9, "Entering the keeper room seals it, gate drawn, boss bar on the keeper");
            root.hud.Tick(0);
            Place(w, new Vector2(100, 2 * H + 4), false);
            Step(w, 1f);
            Assert(w.room.id == "keeper" && pl.grounded && Mathf.Abs(pl.position.y - (2 * H + 3)) < .01f, "The sealed down exit holds the player: " + pl.position + " in " + w.room.id);
            Assert(w.InteractionHint.StartsWith("Geçit mühürlü"), "Sealed hint: " + w.InteractionHint);
            w.Damage(keeper, 5000, 1, true, true, w.player);
            Assert(!w.Sealed && w.gateArt.Count == 0, "The keeper's death unseals the room");
            Cross(w, "shaft", i => new InputFrame());
            Step(w, .5f);
            Assert(pl.grounded && Mathf.Abs(pl.position.y - 41.5f) < .01f, "Dropped through the opened exit onto the shaft's top step: " + pl.position);
        }

        // Bölge kapısı: sonraki bölgeye giden geçit o bölgenin bekçisi ölmeden açılmaz
        static void RegionGate(GameRoot root)
        {
            var map = RoomMap.Test(); map.Find("corridor").region = 1;
            var w = Rooms(root, map); var b = w.room.bounds;
            Place(w, new Vector2(26, 3));
            Step(w, 1.5f, i => new InputFrame { move = 1 });
            Assert(w.room.id == "start" && w.player.position.x <= b.xMax - RoomMap.WallInset - KinematicMotor.BodyHalf + .01f && w.gateArt.Count > 0, "The gate to region 1 is closed while the region 0 keeper lives: " + w.player.position);
            Assert(w.InteractionHint.StartsWith("Geçit kapalı"), "Closed gate hint: " + w.InteractionHint);
            w.progress.killed.Add("keeper.0"); w.RefreshRoom();
            Assert(w.gateArt.Count == 0, "The gate opens after the keeper of region 0 dies");
            Cross(w, "corridor", i => new InputFrame { move = 1 });
            // Geri dönüş (alt bölgeye) hep açık
            Place(w, new Vector2(31, 3));
            Cross(w, "start", i => new InputFrame { move = -1 });
        }

        // Yol taşı: (bölüm, oda, x, y) kayda geçer; ölünce ve kayıttan yükleyince o odada, o noktada
        static void Shrine(GameRoot root)
        {
            var w = Rooms(root);
            Assert(w.checkpointRoom == "start" && w.checkpoint == 4 && w.checkpointY == 3, "Before resting the checkpoint is the map start");
            Place(w, new Vector2(14.3f, 3)); w.player.health = 40;
            w.Simulate(Dt, new InputFrame { interact = true }, false);
            Assert(w.checkpointRoom == "start" && w.checkpoint == 14 && w.checkpointY == 3 && w.player.health == w.player.maxHealth, "Resting sets the checkpoint to the shrine's rest point and heals");
            var save = root.CurrentSave;
            Assert(save.zone == 5 && save.room == "start" && save.checkpoint == 14 && save.checkpointY == 3 && save.version == 2, "The save holds zone, room, x and y");
            Go(w, "corridor", new Vector2(40, 3));
            w.Damage(w.player, 1000, 1, true, true); root.Respawn(); w = root.world;
            Assert(w.room.id == "start" && w.player.position == new Vector2(14, 3) && !w.player.Dead, "Respawn lands at the shrine: " + w.room.id + " " + w.player.position);
            root.LoadFromSave(GameRoot.ParseSave(JsonUtility.ToJson(save))); w = root.world;
            Assert(w.zone.index == 5 && w.room.id == "start" && w.player.position == new Vector2(14, 3), "Loading the save lands at the shrine: " + w.player.position);
        }

        // Eski (odasız, 1. sürüm) kayıt eskisi gibi yüklenir
        static void OldSave(GameRoot root)
        {
            var old = GameRoot.ParseSave("{\"version\":1,\"zone\":2,\"checkpoint\":21.0}");
            Assert(old.zone == 2 && old.checkpoint == 21 && old.room == "" && old.killed.Length == 0 && old.fallen.Length == 0 && old.visited.Length == 0, "Old save fields");
            root.roomMapOverride = null;
            root.LoadFromSave(old); var w = root.world;
            Assert(w.zone.index == 2 && w.room == null && w.zone.rooms == null && w.player.position == new Vector2(21, w.zone.floor) && w.enemies.Count == 7, "An old save loads zone 2 at x 21 as before: " + w.player.position + ", enemies " + w.enemies.Count);
        }

        // Gezilen odalar kayda geçer; küçük harita onları (bulunulan oda parlak), duraklatmadaki harita ekranı hepsini çizer
        static void Maps(GameRoot root)
        {
            var w = Rooms(root); var hud = root.hud;
            hud.Tick(0);
            Assert(w.progress.visited.SetEquals(new[] { "start" }) && hud.MinimapRooms == 1 && hud.MinimapCurrent == "start", "Minimap shows the start room");
            Place(w, new Vector2(26, 3));
            Cross(w, "corridor", i => new InputFrame { move = 1 });
            hud.Tick(0);
            Assert(w.progress.visited.SetEquals(new[] { "start", "corridor" }) && hud.MinimapRooms == 2 && hud.MinimapCurrent == "corridor", "Minimap draws the visited rooms: " + hud.MinimapRooms + " " + hud.MinimapCurrent);
            Assert(Array.IndexOf(root.CurrentSave.visited, "corridor") >= 0, "Visited rooms are written to the save");
            root.TogglePause(); root.ToggleMap(); hud.Tick(0);
            Assert(hud.MapOpen && hud.MapRooms == 2, "The pause map shows the visited rooms: " + hud.MapRooms);
            root.ToggleMap(); Assert(!hud.MapOpen && root.paused, "Closing the map returns to the pause menu");
            root.TogglePause(); Assert(!root.paused && !hud.MapOpen, "Resume");
            // Doğrusal bölümde oda haritası yok, harita ekranı açılmaz
            root.roomMapOverride = null; root.LoadZone(0, true); hud.Tick(0);
            root.TogglePause(); root.ToggleMap();
            Assert(hud.MinimapRooms == 0 && !hud.MapOpen, "Linear zones keep the old minimap and have no map view");
            root.TogglePause();
        }

        // İnceleme görüntüleri (Review/rooms): koridor ve küçük harita, kuyuda ip, mühürlü bekçi odası, duraklatmadaki harita
        static void Shots(GameRoot root)
        {
            var w = Rooms(root);
            void Shot(string name)
            {
                root.TickCamera(0, true); root.stage.Tick(0, 1, root.gameCamera.transform.position);
                root.hud.Tick(.1f); root.hud.Follow(root.gameCamera);
                ArtValidation.Capture(root.gameCamera, "Review/rooms/" + name + ".png");
            }
            Place(w, new Vector2(26, 3));
            Cross(w, "corridor", i => new InputFrame { move = 1 });
            Place(w, new Vector2(36, 3)); Step(w, .05f); Shot("corridor");
            Go(w, "shaft", new Vector2(110, 3)); w.Simulate(Dt, new InputFrame { up = true }, false);
            Step(w, 1.5f, i => new InputFrame { up = true }); Shot("shaft-rope");
            Go(w, "keeper", new Vector2(106, 2 * H + 3)); Step(w, .05f); Shot("keeper-sealed");
            root.TogglePause(); root.ToggleMap(); Shot("pause-map"); root.ToggleMap(); root.TogglePause();
            Debug.Log("KARAMANI_ROOM_CAPTURES · Review/rooms/corridor, shaft-rope, keeper-sealed, pause-map");
        }

        // Doğrusal bölgeler (0-5) odasız ve duvarsız, eski sınır kuralı geçerli; 6 mağaranın oda haritası (Görev 5)
        static void Linear(GameRoot root)
        {
            root.roomMapOverride = null;
            for (int i = 0; i < ZoneDefinition.Count; i++)
            {
                root.LoadZone(i, true); var w = root.world;
                if (i == 6) { Assert(w.zone.rooms != null && w.room != null && w.zone.walls.Length > 0, "Zone 6 is the cave room map"); continue; }
                Assert(w.zone.rooms == null && w.room == null && w.zone.walls.Length == 0 && w.checkpointRoom == null, "Zone " + i + " must stay linear");
            }
            root.LoadZone(0, true);
            var pl = root.world.player; pl.position = new Vector2(-4.9f, root.world.zone.floor); pl.view.ResetContacts();
            Step(root.world, .5f, i => new InputFrame { move = -1 });
            Assert(Mathf.Abs(pl.position.x + 5) < .001f, "Linear zones keep the old -5 bound: " + pl.position.x);
        }
    }
}
