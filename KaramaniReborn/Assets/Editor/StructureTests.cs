using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KaramaniReborn.Editor
{
    // 2. kısmın beş bölüm yapısının (spec §8.1-8.3, plan Görev 5) otomatik denetimi: Yağma Yolu dalgaları, Sisli Koru'nun yem
    // Bıçakçıları, mağara haritası (erişim, dönüş geçitleri, varış noktaları, zıplama erimi, hiç kilitlenmeme, bölge kapıları,
    // düşman sayıları), 9 bölüm kartı ve 3 -> 4 -> 5 -> 6 -> Kara Diş -> tamam yolculuğu
    static class StructureTests
    {
        const float Dt = 1f / 120;

        public static void Verify(GameRoot root)
        {
            try
            {
                root.roomMapOverride = null;
                Waves(root);
                Bait(root);
                CaveMap(root);
                CaveRooms(root);
                RegionGates(root);
                Cards(root);
                Journey(root);
                FinaleSurvives(root);
                FinaleOverGate(root);
                CompletedSave(root);
                HudDespawn(root);
                Shots(root);
            }
            finally { root.roomMapOverride = null; root.roomProgress = new RoomProgress(); root.LoadZone(0, true); root.ReturnToMenu(); }
            Debug.Log("KARAMANI_GOBLIN_STRUCTURE_PASS · Yağma Yolu wave 2 only after wave 1 dies, at both screen edges on ground, exit after the last wave; Sisli Koru bait Bıçakçı strike, lead 7-9 u and wait, run again within 4 u, killable while waiting, vanish at the cave mouth; cave map: 19 rooms reachable from the region 0 entry, matching return exits, standable arrivals, jumps within single / marked double reach, ropes between standable points, never locked with every crumbling ledge fallen, region gates open only after the keeper dies, enemy counts per spec 8.3; 9 cards (6-8 = region entry rooms) inside 1920x1080; journey 3 -> 4 -> 5 -> 6 -> Kara Diş killed by damage -> complete, and the end survives a death or a continue in the finale window; Kara Diş dying over the down-exit span keeps player and corpse in the throne hall until the end; a completed journey is saved and Continue shows the completion screen; a despawning enemy (spirit wolf, bait) leaves the HUD health bar and pending damage numbers untouched");
        }

        static void Assert(bool ok, string message) => EnemyTests.Assert(ok, message);

        static void Step(GameWorld w, float seconds, Func<int, InputFrame> input = null, bool ai = false)
        {
            int steps = Mathf.RoundToInt(seconds * 120);
            for (int i = 0; i < steps; i++) w.Simulate(Dt, input?.Invoke(i) ?? new InputFrame(), ai);
        }

        static void Kill(GameWorld w, Actor a) { a.perched = false; w.Damage(a, 5000, 1, true, true); }

        static bool OnGround(ZoneDefinition z, Vector2 p)
        {
            foreach (var s in z.surfaces) if (!s.oneWay && p.x >= s.left && p.x <= s.right && Mathf.Abs(s.y - p.y) < .02f) return true;
            return false;
        }

        // ---------- Yağma Yolu ----------
        static void Waves(GameRoot root)
        {
            root.LoadZone(4, true); var w = root.world; var pl = w.player;
            var first = new List<Actor>(w.waveMembers);
            Assert(w.WaveZone && w.WaveCount == 2 && first.Count == 4 && w.enemies.Count == 4, "Yağma Yolu starts with its first wave of 4");
            pl.position = new Vector2(28, w.zone.floor); pl.face = 1; pl.view.ResetContacts();
            for (int i = 0; i < 3; i++) Kill(w, first[i]);
            Step(w, 3);
            Assert(w.enemies.Count == 4 && w.wave == 0 && !w.cleared, "Wave 2 must not come while one goblin of wave 1 lives (" + w.enemies.Count + " enemies)");
            Kill(w, first[3]);
            Step(w, GameWorld.WaveDelay - .2f);
            Assert(w.enemies.Count == 4 && w.wave == 0, "Wave 2 comes after a short pause, not at once");
            Step(w, .4f);
            var second = w.enemies.FindAll(a => !first.Contains(a));
            Assert(w.wave == 1 && second.Count == 4 && w.waveMembers.Count == 4, "Wave 2 spawned after wave 1 died: " + second.Count);
            int bicakci = second.FindAll(a => a.role == EnemyRole.Bicakci).Count;
            Assert(bicakci == 2 && second.Exists(a => a.role == EnemyRole.Comlekci) && second.Exists(a => a.role == EnemyRole.Kaba), "Wave 2: Bıçakçı x2, Çömlekçi x1, Kaba x1");
            Assert(second.FindAll(a => a.position.x < pl.position.x - 10).Count == 2 && second.FindAll(a => a.position.x > pl.position.x + 10).Count == 2, "Wave 2 comes from both screen edges");
            foreach (var a in second) Assert(OnGround(w.zone, a.position) && a.position.x > -7 && a.position.x < 60, "Wave 2 spawns on standable ground: " + a.position);
            Assert(w.notification.StartsWith("SON DALGA"), "The last wave is announced: " + w.notification);
            pl.position.x = 55; w.Simulate(Dt, new InputFrame { interact = true }, false);
            Assert(!w.cleared && !w.transitionRequested, "The road stays shut while wave 2 lives");
            foreach (var a in second.GetRange(0, 3)) Kill(w, a);
            w.Simulate(Dt, new InputFrame { interact = true }, false);
            Assert(!w.cleared && !w.transitionRequested, "One goblin of the last wave still holds the road");
            Kill(w, second[3]);
            Step(w, 3);
            Assert(w.cleared && w.wave == 1 && w.enemies.Count == 8, "The exit opens after the last wave, and no third wave comes");
            w.Simulate(Dt, new InputFrame { interact = true }, false);
            Assert(w.transitionRequested && w.InteractionHint == "E · İç kapıdan ilerle", "Yağma Yolu's exit works after the last wave");
        }

        // ---------- Sisli Koru: yem Bıçakçılar ----------
        static void Bait(GameRoot root)
        {
            root.LoadZone(5, true); var w = root.world; var pl = w.player;
            pl.maxHealth = pl.health = 99999;
            var baits = w.enemies.FindAll(a => a.bait);
            Assert(baits.Count == 2 && baits.TrueForAll(a => a.role == EnemyRole.Bicakci), "Two bait Bıçakçı");
            foreach (var a in w.enemies) if (!a.bait) a.despawn = true;   // yalnız yemler kalsın
            w.Simulate(Dt, new InputFrame(), true);
            Assert(w.enemies.Count == 2, "Setup: only the bait goblins remain");
            // Bir kez vurur: oyuncu yerinde blokta bekler
            bool struck = false;
            for (int i = 0; i < 120 * 10 && !baits.TrueForAll(a => a.baitStage > 0); i++)
            {
                w.Simulate(Dt, new InputFrame { block = true }, true);
                struck |= baits.Exists(a => a.attack != null);
            }
            Assert(struck && baits.TrueForAll(a => a.baitStage > 0), "The bait goblins strike, then break off (stages " + baits[0].baitStage + "," + baits[1].baitStage + ")");
            // Öne geçer ve bekler: oyuncu dururken 7-9 birim önde durur, koşarken önüne, beklerken oyuncuya bakar
            bool ranForward = true;
            for (int i = 0; i < 120 * 6; i++)
            {
                w.Simulate(Dt, new InputFrame(), true);
                foreach (var a in baits) if (a.baitStage == 1 && !a.Locked) ranForward &= a.face == 1 && a.state == ActionState.Move;
            }
            foreach (var a in baits)
            {
                float ahead = a.position.x - pl.position.x;
                Assert(a.baitStage == 2 && ahead >= 7 && ahead <= 9 && Mathf.Abs(a.velocity.x) < .01f, "A bait goblin waits 7-9 u ahead: " + ahead + " stage " + a.baitStage);
                Assert(a.face == -1 && a.state == ActionState.Idle && a.attack == null, "It waits facing the player, weapon ready, without attacking");
            }
            Assert(ranForward, "Bait goblins run facing forward (no panic turn)");
            float waitX = baits[0].position.x; Step(w, 2, null, true);
            Assert(Mathf.Abs(baits[0].position.x - waitX) < .05f, "It keeps waiting while the player stays away");

            // Oyuncu 4 birime gelince yeniden koşar; yürüyen oyuncunun önünde mağara ağzına kadar; ağızda kaybolur
            bool reran = false, waitedAgain = false; float lastX = 0;
            for (int i = 0; i < 120 * 60 && w.enemies.Count > 0; i++)
            {
                float x = pl.position.x;
                bool edge = true; foreach (var s in w.zone.surfaces) if (!s.oneWay && x + .9f >= s.left && x + .9f <= s.right) edge = false;
                w.Simulate(Dt, new InputFrame { move = 1, jump = edge && pl.grounded, jumpHeld = true }, true);
                foreach (var a in baits)
                {
                    lastX = Mathf.Max(lastX, a.position.x);
                    if (a.despawn || a.Dead) continue;
                    float ahead = a.position.x - pl.position.x;
                    if (a.baitStage == 1 && ahead < GameWorld.BaitFlee + .5f && ahead > 0) reran = true;
                    if (reran && a.baitStage == 2) waitedAgain = true;
                }
                Assert(!pl.Dead, "The chasing player fell: " + pl.position);
            }
            Assert(reran && waitedAgain, "The bait runs again when the player comes within 4 u and waits again ahead");
            Assert(w.enemies.Count == 0 && baits.TrueForAll(a => a.despawn && !a.Dead) && lastX >= GameWorld.BaitMouth, "Both bait goblins vanish into the cave mouth at x >= 54 (last x " + lastX + ")");
            Assert(root.hud != null, "HUD");
            root.hud.Tick(.1f);
            Assert(root.hud.EnemyMarkers == 0, "The vanished goblins leave the minimap");

            // Beklerken öldürülebilir
            root.LoadZone(5, true); w = root.world; pl = w.player; pl.maxHealth = pl.health = 99999;
            var b = w.enemies.Find(a => a.bait);
            foreach (var a in w.enemies) if (a != b) a.despawn = true;
            b.baitStage = 1;
            for (int i = 0; i < 120 * 6 && b.baitStage != 2; i++) w.Simulate(Dt, new InputFrame(), true);
            Assert(b.baitStage == 2, "Setup: the bait waits");
            w.Damage(b, 30, 1, false, false, pl);
            Step(w, .5f, null, true);
            Assert(b.Dead && w.kills == 1, "A waiting bait goblin can be killed");
        }

        // ---------- Mağara haritası: veri ----------
        static void CaveMap(GameRoot root)
        {
            var map = ZoneDefinition.Create(6).rooms;
            Assert(map != null && map.Validate().Count == 0, "The cave map validates: " + (map == null ? "missing" : string.Join("; ", map.Validate())));
            var entry = map.regions[0];
            // Erişim: bölge 0'ın girişinden bütün odalar; ufalanan kayalar düşmüşken de (hiç kilitlenmez)
            foreach (bool fallen in new[] { false, true })
            {
                var reached = map.Reachable(entry.entry, entry.at, fallen); var missing = new List<string>();
                foreach (var r in map.rooms) if (!reached.Contains(r.id)) missing.Add(r.id);
                Assert(missing.Count == 0, (fallen ? "With every crumbling ledge fallen, " : "") + "unreachable from the region 0 entry: " + string.Join(",", missing));
                // Her bölge geçidinin iki yanı da erişilir
                foreach (var r in map.rooms)
                    foreach (var e in r.exits)
                        if (map.Find(e.target).region > r.region) Assert(reached.Contains(r.id) && reached.Contains(e.target), "Region exit " + r.id + " -> " + e.target + " unreachable" + (fallen ? " without crumbling ledges" : ""));
            }
            int crumbles = 0; foreach (var r in map.rooms) foreach (var s in r.surfaces) if (s.crumble) crumbles++;
            Assert(crumbles > 0, "The never-locked check needs crumbling ledges to remove");
            // Her geçidin karşılığı: hedef odada bu odaya dönen, karşı kenarda ve aralığı örtüşen bir geçit
            foreach (var r in map.rooms)
                foreach (var e in r.exits)
                {
                    var t = map.Find(e.target); var back = e.side switch { ExitSide.L => ExitSide.R, ExitSide.R => ExitSide.L, ExitSide.U => ExitSide.D, _ => ExitSide.U };
                    Assert(Array.Exists(t.exits, b => b.target == r.id && b.side == back && b.from < e.to && e.from < b.to), r.id + " exit " + e.side + " -> " + t.id + " has no matching return exit");
                    Assert(RoomMap.Standable(t, e.arrival), r.id + " -> " + t.id + " arrival " + e.arrival + " is not standable");
                }
            foreach (var g in map.regions) Assert(RoomMap.Standable(map.Find(g.entry), g.at), "Region entry " + g.name + " is not standable");
            // Zıplama erimi: her çıkıntı altından ya da yanından tek zıplamayla (<= 1.8), işaretliyse çift zıplamayla (<= 3.2) erişilir
            // (RoomMap.Validate); ip iki sağlam nokta arasında: alt ucu zeminde, üst ucundan bir yüzeye zıplanır
            foreach (var r in map.rooms)
            {
                var ledges = RoomMap.Ledges(r, false);
                foreach (var p in r.ropes)
                {
                    bool bottom = false, top = false;
                    foreach (var s in ledges)
                    {
                        if (s.crumble) continue;
                        bottom |= p.x >= s.left && p.x <= s.right && Mathf.Abs(p.bottom - s.y) < .05f;
                        top |= s.y > p.bottom + .5f && RoomMap.RopeReaches(p, s);
                    }
                    bool exitUp = Array.Exists(r.exits, e => e.side == ExitSide.U && p.x >= e.from && p.x <= e.to && r.bounds.yMax - RoomMap.UpExitDepth - (p.top - RoomMap.RopeHands) < RoomMap.JumpPeak(false));
                    Assert(bottom && (top || exitUp), r.id + " rope at x " + p.x + " must join two standable points (bottom " + bottom + ", top " + top + ", up exit " + exitUp + ")");
                }
                float lowest = float.MaxValue; foreach (var s in r.surfaces) lowest = Mathf.Min(lowest, s.y);
                foreach (var s in r.surfaces)
                {
                    if (s.y <= lowest + .01f) continue;
                    bool single = false, twice = false;
                    foreach (var o in ledges)
                    {
                        if (o.y > s.y + .01f || o.crumble && !s.crumble || o.left == s.left && o.right == s.right && o.y == s.y) continue;
                        float dy = s.y - o.y, gap = Mathf.Max(0, Mathf.Max(s.left - o.right, o.left - s.right));
                        single |= dy <= RoomMap.MaxStep && gap <= RoomMap.SingleReach(dy);
                        twice |= dy <= RoomMap.MaxDoubleStep && gap <= RoomMap.DoubleReach(dy);
                    }
                    foreach (var p in r.ropes) single |= RoomMap.RopeReaches(p, s);
                    Assert(single || s.doubleJump && twice, r.id + " ledge at " + s.left + ".." + s.right + " y " + s.y + " is out of jump reach");
                    if (!single) Assert(s.doubleJump, r.id + " ledge at y " + s.y + " needs a double jump and must be marked");
                }
            }
            // Düşman sayıları spec §8.3
            var expected = new[]
            {
                new Dictionary<EnemyRole, int> { [EnemyRole.Bicakci] = 3, [EnemyRole.Pusucu] = 2, [EnemyRole.GoblinKalkanli] = 2, [EnemyRole.Comlekci] = 1, [EnemyRole.Kaba] = 1, [EnemyRole.Kircil] = 1 },
                new Dictionary<EnemyRole, int> { [EnemyRole.Bicakci] = 3, [EnemyRole.GoblinKalkanli] = 2, [EnemyRole.ZehirliOkcu] = 1, [EnemyRole.Comlekci] = 2, [EnemyRole.Kaba] = 1, [EnemyRole.Catal] = 1 },
                new Dictionary<EnemyRole, int> { [EnemyRole.Pusucu] = 2, [EnemyRole.Kaba] = 1, [EnemyRole.KaraDis] = 1 },
            };
            EnemyRole[] keepers = { EnemyRole.Kircil, EnemyRole.Catal, EnemyRole.KaraDis };
            for (int g = 0; g < 3; g++)
            {
                var census = map.Census(g); bool same = census.Count == expected[g].Count;
                foreach (var kv in expected[g]) same &= census.TryGetValue(kv.Key, out var c) && c == kv.Value;
                Assert(same, "Region " + g + " enemy counts differ from spec 8.3");
                var list = new List<RoomSpawn>(map.KeepersOf(g));
                Assert(list.Count == 1 && list[0].role == keepers[g], "Region " + g + " keeper is " + keepers[g]);
            }
            Assert(map.finale == "r2_taht.karadis" && map.Find("r2_taht").spawns[0].role == EnemyRole.KaraDis, "Kara Diş is the finale");
            // Platform odalarında en çok bir okçu ya da pusucu
            foreach (var id in new[] { "r0_ucurum", "r0_kuyu", "r1_ipkuyu", "r1_kirisler", "r2_tirmanis" })
            {
                var r = map.Find(id);
                Assert(r.spawns.Length <= 1 && Array.TrueForAll(r.spawns, s => s.role is EnemyRole.ZehirliOkcu or EnemyRole.Pusucu), id + " is a platforming room: an archer or ambusher at most");
            }
            // Pusu noktaları: odadaki bir zeminin 2.2-3.2 üstünde
            foreach (var r in map.rooms)
                foreach (var s in r.spawns)
                {
                    if (s.role != EnemyRole.Pusucu) continue;
                    Assert(s.perch >= 0, r.id + " Pusucu must be bound to a perch");
                    var p = r.perches[s.perch]; float up = p.y - RoomMap.GroundUnder(r, p - Vector2.up * .1f);
                    Assert(up >= 2.2f && up <= 3.2f, r.id + " perch " + p + " is " + up + " above the ground below (2.2-3.2)");
                }
        }

        // ---------- Mağara: oyunda ----------
        static void CaveRooms(GameRoot root)
        {
            root.roomProgress = new RoomProgress(); root.LoadZone(6, true); var w = root.world;
            Assert(w.zone.rooms != null && w.room.id == "r0_agiz" && w.player.position == w.zone.rooms.startAt, "Zone 6 starts in the cave mouth room");
            Assert(w.enemies.Count == 1 && w.enemies[0].spawnId == "r0_agiz.bicakci", "The first room holds its Bıçakçı");
            w.MoveToRoom("r0_inler", new Vector2(2 * RoomMap.ScreenWidth + 2, 2 * RoomMap.ScreenHeight + 3));
            var pusucu = w.enemies.Find(a => a.role == EnemyRole.Pusucu);
            Assert(w.enemies.Count == 4 && pusucu != null && pusucu.perched && pusucu.perch == 0 && pusucu.position == w.room.perches[0], "Kemik İnleri: 4 goblins, the Pusucu waits at its ceiling perch");
            // Yürüyerek yan odaya: geçidin varış noktasına
            var pl = w.player; pl.position = new Vector2(w.room.bounds.xMax - 1, w.room.bounds.yMin + 3); pl.view.ResetContacts();
            foreach (var e in w.enemies) e.intentTime = 99;
            for (int i = 0; i < 240 && w.room.id != "r0_ucurum"; i++) w.Simulate(Dt, new InputFrame { move = 1 }, false);
            Step(w, .3f);
            Assert(w.room.id == "r0_ucurum", "Walking right leads into Uçurum, now in " + w.room.id);
            // Kayıt: yol taşında dinlenince oda ve nokta kayda geçer
            w.MoveToRoom("r0_yoltasi", w.zone.rooms.Find("r0_yoltasi").rest); pl.grounded = true;
            w.Simulate(Dt, new InputFrame { interact = true }, false);
            Assert(root.CurrentSave.zone == 6 && root.CurrentSave.room == "r0_yoltasi" && w.checkpointRoom == "r0_yoltasi", "Resting stores the cave room checkpoint: " + root.CurrentSave.room);
            root.LoadFromSave(root.CurrentSave);
            Assert(root.world.zone.index == 6 && root.world.room.id == "r0_yoltasi", "Continue loads the cave room checkpoint");
        }

        // Bölge kapıları yalnız bekçi ölünce açılır (Kırçıl: bölge 1'e inen delik; Çatal: Kemik Kapısı'na geçit)
        static void RegionGates(GameRoot root)
        {
            root.roomProgress = new RoomProgress(); root.LoadZone(6, true); var w = root.world; var map = w.zone.rooms;
            var rituel = map.Find("r0_rituel"); var down = Array.Find(rituel.exits, e => e.target == "r1_giris");
            w.MoveToRoom("r0_rituel", rituel.bounds.position + new Vector2(3, 3));
            var kircil = w.enemies.Find(a => a.boss);
            Assert(w.Sealed && kircil != null && kircil.role == EnemyRole.Kircil && !w.ExitOpen(down), "The ritual room is sealed and its region gate shut while Kırçıl lives");
            foreach (var k in w.enemies.FindAll(a => a.role == EnemyRole.GoblinKalkanli)) Kill(w, k);
            Assert(w.Sealed && !w.ExitOpen(down), "Killing his guards does not open the gate");
            Kill(w, kircil);
            Assert(!w.Sealed && w.ExitOpen(down) && w.RegionCleared(0), "Kırçıl's death opens the region gate");
            // Delikten düşünce bölge 1'in giriş odasına
            var pl = w.player; pl.position = new Vector2((down.from + down.to) * .5f, rituel.bounds.yMin + 3.2f); pl.velocity = Vector2.zero; pl.grounded = false; pl.view.ResetContacts();
            for (int i = 0; i < 240 && w.room.id != "r1_giris"; i++) w.Simulate(Dt, new InputFrame(), false);
            Assert(w.room.id == "r1_giris", "Falling through the opened floor leads to Galeri Ağzı, now in " + w.room.id);

            var catal = map.Find("r1_catal"); var left = Array.Find(catal.exits, e => e.target == "r2_kapi");
            w.MoveToRoom("r1_catal", catal.bounds.position + new Vector2(80, 3));
            Assert(w.Sealed && !w.ExitOpen(left) && !w.RegionCleared(1), "Hücum Meydanı is sealed and the way to Kemik Tahtı shut while Çatal lives");
            Kill(w, w.enemies.Find(a => a.role == EnemyRole.Catal));
            Assert(!w.Sealed && w.ExitOpen(left) && w.RegionCleared(1), "Çatal's death opens the way to Kemik Tahtı");
            // Geri dönüş her zaman açık
            Assert(w.ExitOpen(Array.Find(map.Find("r1_giris").exits, e => e.target == "r0_rituel")), "The way back to a lower region is always open");
        }

        // ---------- Bölüm kartları ----------
        static void Cards(GameRoot root)
        {
            root.ReturnToMenu();
            var corners = new Vector3[4];
            root.hud.root.GetWorldCorners(corners);
            var canvas = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            // 1920x1080 düzeni: 1920x1440 tuvalin ortadaki 1080'lik bandı
            float band = canvas.height * GameView.MiddleOffset / GameView.CanvasHeight;
            var visible = Rect.MinMaxRect(canvas.xMin, canvas.yMin + band, canvas.xMax, canvas.yMax - band);
            var cards = new List<Rect>();
            foreach (var image in root.hud.root.GetComponentsInChildren<Image>(true))
            {
                if (image.name != "Region painting") continue;
                image.rectTransform.GetWorldCorners(corners);
                var rect = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
                Assert(visible.Contains(new Vector2(rect.xMin, rect.yMin)) && visible.Contains(new Vector2(rect.xMax, rect.yMax)), "Card outside the 1920x1080 layout: " + rect);
                cards.Add(rect);
            }
            Assert(cards.Count == GameRoot.CardCount && GameRoot.CardCount == 9, "The menu lists " + cards.Count + " cards, expected 9");
            for (int i = 0; i < cards.Count; i++) for (int j = i + 1; j < cards.Count; j++) Assert(!cards[i].Overlaps(cards[j]), "Cards " + i + " and " + j + " overlap");
            var map = RoomMapData.Cave();
            var expect = new List<string>();
            for (int z = 0; z < 6; z++) expect.Add(ZoneDefinition.Create(z).title);
            foreach (var g in map.regions) expect.Add(g.name);
            var texts = new HashSet<string>(); foreach (var t in root.hud.root.GetComponentsInChildren<Text>(true)) texts.Add(t.text);
            for (int i = 0; i < 9; i++) Assert(GameRoot.CardTitle(i) == expect[i] && texts.Contains(expect[i]), "Card " + i + " title '" + GameRoot.CardTitle(i) + "'");
            Assert(expect[6] == "DERİN MAĞARALAR" && expect[7] == "ESKİ MADEN GALERİLERİ" && expect[8] == "KEMİK TAHTI", "Cards 6-8 carry the region names");
            for (int card = 0; card < 9; card++)
            {
                root.PreviewCard(card); var w = root.world;
                Assert(root.menu && root.selectedCard == card, "Previewing card " + card + " selects it (" + root.selectedCard + ")");
                if (card < 6) { Assert(w.zone.index == card && w.room == null, "Card " + card + " loads zone " + card); continue; }
                var g = map.regions[card - 6];
                Assert(w.zone.index == 6 && w.room.id == g.entry && w.room.region == card - 6 && Vector2.Distance(w.player.position, g.at) < .01f, "Card " + card + " loads " + g.entry + ", got " + w.room.id + " " + w.player.position);
            }
            root.PreviewCard(7); root.PlaySelected();
            Assert(!root.menu && root.world.zone.index == 6 && root.world.room.id == "r1_giris" && root.world.progress.killed.Count == 0, "Starting card 7 plays from Galeri Ağzı with a fresh journey");
            Assert(root.CurrentSave.zone == 6 && root.CurrentSave.room == "r1_giris", "The new journey saves the region entry room");
            root.ReturnToMenu();
        }

        // ---------- Yolculuk ----------
        // Bölümü bitirir: Yağma Yolu'nda dalgalar ölür, Sisli Koru açık, mağarada üç bekçi hasarla öldürülür (final)
        public static void ClearZone(GameRoot root)
        {
            var w = root.world;
            if (w.zone.index == 6)
            {
                foreach (var id in new[] { "r0_rituel", "r1_catal", "r2_taht" })
                {
                    var r = w.zone.rooms.Find(id); w.MoveToRoom(id, r.bounds.position + new Vector2(r.bounds.width - 4, 3));
                    var keeper = w.enemies.Find(a => a.boss);
                    Assert(keeper != null, "No keeper in " + id);
                    w.Damage(keeper, 5000, 1, true, true);
                    Assert(keeper.Dead && w.progress.killed.Contains(keeper.spawnId), id + " keeper killed by damage");
                }
                Assert(!w.transitionRequested, "The finale waits a moment after Kara Diş falls");
                for (int i = 0; i < Mathf.CeilToInt((GameWorld.FinaleDelay + .2f) * 120) && !w.transitionRequested; i++) w.Simulate(Dt, new InputFrame(), false);
                Assert(w.transitionRequested, "Kara Diş's death completes the cave");
                return;
            }
            if (w.zone.index == 4)
                for (int k = 0; k < w.WaveCount; k++)
                {
                    foreach (var a in new List<Actor>(w.waveMembers)) w.Damage(a, 5000, 1, true, true);
                    Step(w, GameWorld.WaveDelay + .2f);
                }
            else { var boss = w.enemies.Find(a => a.boss); if (boss != null) w.Damage(boss, 5000, 1, true, true); }
            w.player.position.x = 55; w.Simulate(Dt, new InputFrame { interact = true }, false);
            Assert(w.transitionRequested, "Zone " + w.zone.index + " exit did not open");
        }

        static void Journey(GameRoot root)
        {
            root.roomProgress = new RoomProgress(); root.LoadZone(3, true);
            Assert(string.IsNullOrEmpty(root.world.notification) || root.world.notificationTime <= 0, "Only the second part opens with a banner");
            ClearZone(root); root.AdvanceIfRequested();
            Assert(root.world.zone.index == 4 && !root.journeyComplete && !root.menu && root.selectedCard == 4, "Zone 3 -> zone 4");
            Assert(root.world.notification == "İKİNCİ KISIM · ÇATLAK KAYA" && root.world.notificationTime > 0, "Part banner missing: '" + root.world.notification + "'");
            Assert(ZoneDefinition.Create(4).banner == "İkinci Kısım · Çatlak Kaya".ToUpper(System.Globalization.CultureInfo.GetCultureInfo("tr-TR")), "Banner upper-cased in tr-TR");
            ClearZone(root); root.AdvanceIfRequested();
            Assert(root.world.zone.index == 5 && !root.journeyComplete, "Zone 4 -> zone 5, found " + root.world.zone.index);
            ClearZone(root); root.AdvanceIfRequested();
            Assert(root.world.zone.index == 6 && !root.journeyComplete && root.world.room.id == "r0_agiz", "Zone 5 -> the cave mouth room");
            Assert(root.world.notificationTime <= 0 || root.world.notification != root.world.zone.banner, "Banner repeated in zone 6");
            Assert(root.CurrentSave.zone == 6 && root.CurrentSave.room == "r0_agiz", "Entering the cave saves its first room: " + root.CurrentSave.room);
            ClearZone(root);
            Assert(!root.journeyComplete, "Setup");
            root.AdvanceIfRequested();
            Assert(root.journeyComplete && root.world.zone.index == 6, "Kara Diş's death completes the journey");
            root.ReturnToMenu();
            root.LoadZone(4, false);
            Assert(string.IsNullOrEmpty(root.world.notification) || root.world.notificationTime <= 0, "A menu preview must not show the banner");
        }

        // Kara Diş öldükten sonra, final beklemesi bitmeden ölüp yol taşından dönmek ya da kayıttan devam etmek yolculuğun
        // sonunu kaybettirmez (ölümü kayıtta; yeni dünya finali yeniden kurar)
        static void FinaleSurvives(GameRoot root)
        {
            foreach (bool fromSave in new[] { false, true })
            {
                root.roomProgress = new RoomProgress(); root.LoadZone(6, true); var w = root.world;
                var taht = w.zone.rooms.Find("r2_taht"); w.MoveToRoom("r2_taht", taht.bounds.position + new Vector2(54, 3));
                var karaDis = w.enemies.Find(a => a.role == EnemyRole.KaraDis);
                w.Damage(karaDis, 5000, 1, true, true);
                Assert(karaDis.Dead && Array.IndexOf(root.CurrentSave.killed, "r2_taht.karadis") >= 0, "Setup: Kara Diş's death is in the save");
                Step(w, GameWorld.FinaleDelay * .5f);
                Assert(!w.transitionRequested && !root.journeyComplete, "Setup: the finale is still waiting");
                if (fromSave) { root.ReturnToMenu(); root.LoadFromSave(root.CurrentSave); }
                else { w.Damage(w.player, 5000, 1, true, true); Assert(w.player.Dead, "Setup: the player died in the finale window"); root.Respawn(); }
                w = root.world;
                Assert(w.zone.index == 6 && !w.player.Dead && !root.journeyComplete, (fromSave ? "Continue" : "Respawn") + " is back in the cave");
                for (int i = 0; i < Mathf.CeilToInt((GameWorld.FinaleDelay + .2f) * 120) && !w.transitionRequested; i++) w.Simulate(Dt, new InputFrame(), false);
                root.AdvanceIfRequested();
                Assert(root.journeyComplete, "The journey still completes after " + (fromSave ? "continuing from the save" : "dying and respawning") + " in the finale window");
                root.ReturnToMenu();
            }
        }

        // Kara Diş alt geçidin üstünde ölürse: kapı zemini kalkmaz, oyuncu ve ceset salonda kalır, final yine salonda biter
        static void FinaleOverGate(GameRoot root)
        {
            root.roomProgress = new RoomProgress(); root.LoadZone(6, true); var w = root.world;
            var taht = w.zone.rooms.Find("r2_taht"); var b = taht.bounds;
            w.MoveToRoom("r2_taht", b.position + new Vector2(22, 3)); w.player.maxHealth = w.player.health = 9999;
            var kd = w.enemies.Find(a => a.role == EnemyRole.KaraDis); kd.position = b.position + new Vector2(21, 3); kd.intentTime = 99; kd.view.ResetContacts();
            w.player.view.ResetContacts();
            Step(w, .3f);
            Assert(w.player.grounded && Mathf.Abs(w.player.position.y - (b.yMin + 3)) < .05f, "Setup: the player stands on the gate floor over the down exit: " + w.player.position);
            w.Damage(kd, 5000, 1, true, true, w.player);
            Assert(kd.Dead && !w.Sealed, "Setup: Kara Diş is dead and the hall unsealed");
            Step(w, GameWorld.FinaleDelay + .2f);
            Assert(w.room.id == "r2_taht", "The player stays in the throne hall through the finale, found " + w.room.id);
            Assert(Mathf.Abs(w.player.position.y - (b.yMin + 3)) < .05f && Mathf.Abs(kd.position.y - (b.yMin + 3)) < .05f, "Player and corpse stay on the gate floor: " + w.player.position + " / " + kd.position);
            Assert(w.transitionRequested, "The finale fires in the throne hall");
            root.AdvanceIfRequested();
            Assert(root.journeyComplete, "The journey completes");
            root.ReturnToMenu();
        }

        // Tamamlanan yolculuk kayda geçer; "Kaldığın yerden" doğrudan tamamlanma ekranını açar ve final bir daha tetiklenmez;
        // yeni yolculuk bayrağı siler
        static void CompletedSave(GameRoot root)
        {
            root.roomProgress = new RoomProgress(); root.LoadZone(6, true);
            StructureTests.ClearZone(root); root.AdvanceIfRequested();
            Assert(root.journeyComplete && root.CurrentSave.complete, "The completed journey is written to the save");
            var json = JsonUtility.ToJson(root.CurrentSave);
            root.ReturnToMenu();
            Assert(!root.journeyComplete, "Setup: back in the menu");
            root.ContinueJourney();
            Assert(root.journeyComplete && !root.menu, "Continue on a completed save shows the completion screen");
            var ui = root.hud.root.GetComponentsInChildren<Text>(true); bool shown = false;
            foreach (var t in ui) if (t.text.Contains("Yolculuk tamamlandı") && t.gameObject.activeInHierarchy) shown = true;
            Assert(shown, "The completion panel is visible");
            Step(root.world, 3f);
            Assert(root.journeyComplete, "The ending is not re-armed");
            Assert(!GameRoot.ParseSave("{\"zone\":6}").complete && GameRoot.ParseSave(json).complete, "An old save has no completion flag; the new one keeps it");
            root.ReturnToMenu(); root.PlaySelected();
            Assert(!root.CurrentSave.complete && !root.journeyComplete, "A new journey clears the flag");
            root.ReturnToMenu();
        }

        // Çekilen düşman (ruh kurdu süresi doldu, yem mağaraya girdi) can çubuğunu doldurmaz, bekleyen hasar sayılarını silmez
        static void HudDespawn(GameRoot root)
        {
            root.roomProgress = new RoomProgress(); root.LoadZone(5, true); var w = root.world; var hud = root.hud;
            w.player.health = w.player.maxHealth * .4f;
            for (int i = 0; i < 30; i++) hud.Tick(.1f);
            Assert(Mathf.Abs(hud.HealthFill - .4f) < .02f, "Setup: the bar shows 40 percent: " + hud.HealthFill);
            var wolf = w.Spawn(w.player.position.x + 6, w.zone.floor, EnemyRole.RuhKurdu); hud.Tick(.01f);
            w.damageEvents.Add(new GameWorld.DamageEvent { position = w.player.position + Vector2.up * 2, amount = 7, toPlayer = true });
            int before = w.enemies.Count; wolf.despawn = true;
            w.Simulate(Dt, new InputFrame(), false);
            Assert(w.enemies.Count == before - 1, "Setup: the wolf despawned");
            hud.Tick(.01f);
            Assert(Mathf.Abs(hud.HealthFill - .4f) < .02f, "A despawn must not refill the health bar: " + hud.HealthFill);
            Assert(hud.NumberCount >= 1, "A despawn must not erase the pending damage numbers: " + hud.NumberCount);
            root.ReturnToMenu();
        }

        // ---------- İnceleme görüntüleri (Review/structure) ----------
        static void Shots(GameRoot root)
        {
            void Shot(string name)
            {
                root.TickCamera(0, true); root.stage.Tick(0, 1, root.gameCamera.transform.position);
                root.hud.Tick(.1f); root.hud.Follow(root.gameCamera);
                ArtValidation.Capture(root.gameCamera, "Review/structure/" + name + ".png");
            }
            root.LoadZone(4, true); root.chapterTime = 0; var w = root.world;
            w.player.position = new Vector2(28, w.zone.floor); w.player.view.ResetContacts();
            foreach (var a in new List<Actor>(w.waveMembers)) w.Damage(a, 5000, 1, true, true);
            Step(w, GameWorld.WaveDelay + .3f); Shot("yagma-yolu-wave2");
            root.LoadZone(5, true); root.chapterTime = 0; w = root.world; w.player.maxHealth = w.player.health = 9999;
            foreach (var b in w.enemies.FindAll(a => a.bait)) b.baitStage = 1;
            Step(w, 1.4f, null, true); Shot("sisli-koru-bait");
            root.roomProgress = new RoomProgress();
            foreach (var (id, at) in new[] { ("r0_ucurum", new Vector2(8, 3)), ("r0_kuyu", new Vector2(14, 21.9f)), ("r1_iskele", new Vector2(18, 10)), ("r1_kirisler", new Vector2(50, 3)), ("r2_tirmanis", new Vector2(14, 22.8f)), ("r2_taht", new Vector2(30, 3)) })
            {
                root.LoadZone(6, true); root.chapterTime = 0; w = root.world; var r = w.zone.rooms.Find(id);
                w.MoveToRoom(id, r.bounds.position + at); w.player.grounded = true; w.player.view.ResetContacts();
                Step(w, .05f); Shot("cave-" + id);
            }
            Debug.Log("KARAMANI_STRUCTURE_CAPTURES · Review/structure/yagma-yolu-wave2, sisli-koru-bait, cave-r0_ucurum, cave-r0_kuyu, cave-r1_iskele, cave-r1_kirisler, cave-r2_tirmanis, cave-r2_taht");
        }
    }
}
