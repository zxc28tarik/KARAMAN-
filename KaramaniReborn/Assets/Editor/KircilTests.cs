using System;
using System.Collections.Generic;
using UnityEngine;

namespace KaramaniReborn.Editor
{
    // Kan Şamanı Kırçıl'ın (Docs/specs/2026-10-12-goblin-part2-design.md §4.1, plan Görev 6) otomatik denetimi:
    // kara lanet (gecikme, yarıçap, ikinci evrede çift), ruh kurtları, kan bağı, itme dalgası (yalnız köşede), bölge kapısı
    static class KircilTests
    {
        const float Dt = 1f / 120, CurseDelay = GameWorld.CurseDelay;
        const int Forest = 5;   // doğrusal deneme alanı: zemin parçaları -8..11.8, 14.4..27.5, 30..61

        public static void Verify(GameRoot root)
        {
            Values();
            Curse(root);
            DoubleCurse(root);
            Wolves(root);
            Bond(root);
            Repel(root);
            Fog(root);
            Gate(root);
            Debug.Log("KARAMANI_GOBLIN_KIRCIL_PASS · Kırçıl 200 / 50 / .9, keeps 4-8, curse ring r1.5 rises .8 s after its mark for 18 (red; 1.4 u hit, 1.6 u safe), phase 2 curses in pairs .6 s apart with the second at the player's new spot, 2 spirit wolves (1 hp, size .6, speed 3, 6 s then dissipate, x1.3 and once more in phase 2, once per phase), blood bond heals goblins within 6 u by 25% and never himself or wolves (preferred under 50%), repel only when cornered (edge / pit behind, player within 1.2), fog step lands far away, region 0 gate opens only after he dies");
        }

        static void Assert(bool ok, string message) => EnemyTests.Assert(ok, message);

        static void Step(GameWorld w, float seconds, Action each = null)
        {
            int steps = Mathf.RoundToInt(seconds * 120);
            for (int i = 0; i < steps; i++) { each?.Invoke(); w.Simulate(Dt, new InputFrame(), true); }
        }

        // Deneme alanı: Sisli Koru'nun düşmanları uzağa, oyuncu x'te sağa bakar, Kırçıl ex'te oyuncuya döner; kendiliğinden saldırmaz (intentTime 99)
        static GameWorld Arena(GameRoot root, float playerX, float kircilX, out Actor e)
        {
            root.LoadZone(Forest, true); var w = root.world;
            foreach (var other in w.enemies) { other.position.x = 90; other.bait = false; other.intentTime = 99; }
            var pl = w.player; pl.maxHealth = pl.health = 9999; pl.position = new Vector2(playerX, w.zone.floor); pl.face = 1; pl.view.ResetContacts();
            e = w.Spawn(kircilX, w.zone.floor, EnemyRole.Kircil); e.face = kircilX > playerX ? -1 : 1; e.intentTime = 99; e.view.ResetContacts();
            return w;
        }

        static List<GameWorld.Projectile> Shots(GameWorld w, GameWorld.ShotKind kind) => w.projectiles.FindAll(s => s.kind == kind && s.life > 0);

        static void Values()
        {
            var p = EnemyProfile.For(EnemyRole.Kircil);
            Assert(p.health == 200 && p.guard == 50 && p.halfBoss && p.keepMin == 4 && p.keepMax == 8 && Mathf.Approximately(p.size, .9f) && p.title == "Kan Şamanı Kırçıl" && p.phaseAt == .5f && p.phaseShift == "bloodritual", "Kırçıl values 200 / 50 / half-boss / keeps 4-8 / .9");
            var curse = p.Find("curse");
            Assert(curse.red && curse.damage == 18 && curse.radius == 1.5f && curse.kind == AttackKind.Curse, "curse: red, 18, radius 1.5");
            var staff = p.Find("staff");
            Assert(!staff.red && staff.damage == 12 && staff.hits == 2 && staff.hitGap >= .42f, "staff: white 2-hit combo for 12, hits >= 0.42 s apart");
            var repel = p.Find("repel");
            Assert(repel.red && repel.damage == 14 && repel.push == 6 && repel.cornered && repel.kind == AttackKind.Slam, "repel: red slam, 14, push 6, only cornered");
            Assert(p.Find("bloodbond").cooldown == 8 && p.Find("fogstep").kind == AttackKind.Teleport && p.Find("wolves").summonCount == 2 && p.Find("wolves").summon == EnemyRole.RuhKurdu, "bloodbond cooldown 8, fogstep teleports, wolves summons 2 spirit wolves");
            var wolf = EnemyProfile.For(EnemyRole.RuhKurdu); var bite = wolf.Find("bite");
            Assert(wolf.health == 1 && wolf.speed == 3 && Mathf.Approximately(wolf.size, .6f) && bite.damage == 8 && !bite.red, "Ruh Kurdu: 1 hp, speed 3, size .6, white bite 8");
        }

        // Lanet: işaret yarıçap genişliğinde, halka .8 sn sonra yükselir ve 18 kırmızı hasar verir; yarıçap 1.5
        static (float elapsed, float damage) CurseOnce(GameRoot root, float offset, bool block = false)
        {
            var w = Arena(root, 35, 41, out var e); var pl = w.player; var k = EnemyProfile.For(EnemyRole.Kircil).Find("curse");
            w.StartAttack(e, "curse");
            float t0 = -1, t1 = -1; float x0 = pl.position.x;
            for (int i = 0; i < 400 && t1 < 0; i++)
            {
                var marks = Shots(w, GameWorld.ShotKind.VolleyMark);
                if (t0 < 0 && marks.Count > 0)
                {
                    t0 = w.clock; Assert(Mathf.Abs(marks[0].renderer.transform.localScale.x - 3) < .01f && Mathf.Abs(marks[0].position.x - x0) < .01f, "The ground mark lies under the player and is 3 wide (radius 1.5)");
                    pl.position.x = x0 + offset; pl.view.ResetContacts();
                }
                w.Simulate(Dt, new InputFrame { block = block }, true);
                if (t0 >= 0 && pl.health < pl.maxHealth) t1 = w.clock;
                if (t0 >= 0 && w.clock - t0 > 1.3f) break;
            }
            Assert(t0 > 0 && k.windup > 0, "The curse leaves a mark");
            return (t1 < 0 ? -1 : t1 - t0, t1 < 0 ? 0 : pl.maxHealth - pl.health);
        }

        static void Curse(GameRoot root)
        {
            var hit = CurseOnce(root, 0);
            Assert(Mathf.Abs(hit.elapsed - .8f) < .03f && hit.damage == 18, "The ring rises .8 s after the mark for 18: " + hit.elapsed + " / " + hit.damage);
            var edge = CurseOnce(root, 1.4f);
            Assert(edge.damage == 18, "1.4 u from the centre is inside the ring");
            var out_ = CurseOnce(root, 1.6f);
            Assert(out_.damage == 0, "1.6 u from the centre is outside the ring");
            var blocked = CurseOnce(root, 0, true);
            Assert(blocked.damage == 18, "The curse is red: blocking does not stop it");
            // Zıplayan oyuncu halkanın üstünden geçer
            var w = Arena(root, 35, 41, out var e); var pl = w.player;
            w.StartAttack(e, "curse");
            for (int i = 0; i < 400 && Shots(w, GameWorld.ShotKind.Thorn).Count == 0; i++) w.Simulate(Dt, new InputFrame(), true);
            // Oyuncu havada asılı tutulur; .8 sn'lik lanet gecikmesi ve halkanın yükselişi geçtikten sonra hâlâ sağlam olmalı
            float air = w.zone.floor + 1.3f; bool risen = false;
            Step(w, CurseDelay + .5f, () =>
            {
                pl.position.y = air; pl.velocity = Vector2.zero; pl.grounded = false;
                foreach (var t in Shots(w, GameWorld.ShotKind.Thorn)) if (t.delay <= 0) risen = true;
            });
            Assert(risen, "The ring rose while the player hung above it");
            Assert(pl.health == pl.maxHealth, "A player above the ring (feet > .9 up) is not hit");
        }

        // Evre 1: tek lanet. Evre 2: ikinci lanet .6 sn sonra, o anki oyuncu yerinde
        static void DoubleCurse(GameRoot root)
        {
            var w = Arena(root, 35, 41, out var e); var pl = w.player;
            w.StartAttack(e, "curse"); Step(w, 2.5f);
            Assert(Shots(w, GameWorld.ShotKind.CurseCall).Count == 0 && pl.maxHealth - pl.health == 18, "Phase 1: one curse only");

            w = Arena(root, 35, 41, out e); pl = w.player; e.phase = 2;
            w.StartAttack(e, "curse");
            var times = new List<float>(); var xs = new List<float>(); var seen = new HashSet<GameWorld.Projectile>(); bool moved = false; float release = -1;
            for (int i = 0; i < 400; i++)
            {
                foreach (var m in Shots(w, GameWorld.ShotKind.VolleyMark)) if (seen.Add(m)) { times.Add(w.clock); xs.Add(m.position.x); if (release < 0) release = w.clock; }
                if (!moved && release > 0 && w.clock - release > .3f) { pl.position.x = 44; pl.view.ResetContacts(); moved = true; }
                w.Simulate(Dt, new InputFrame(), true);
                if (times.Count == 2 && w.clock - times[1] > 1.1f) break;
            }
            Assert(times.Count == 2 && Mathf.Abs(times[1] - times[0] - .6f) < .03f, "Phase 2: the second curse comes .6 s after the first: " + times.Count + " marks");
            Assert(Mathf.Abs(xs[0] - 35) < .01f && Mathf.Abs(xs[1] - 44) < .01f, "The second mark is at the player's new spot: " + xs[0] + ", " + xs[1]);
            Assert(pl.maxHealth - pl.health == 18, "The player who left the first ring but stands in the second takes one 18: " + (pl.maxHealth - pl.health));
        }

        static void Wolves(GameRoot root)
        {
            var w = Arena(root, 35, 41, out var e); var pl = w.player; var k = EnemyProfile.For(EnemyRole.Kircil).Find("wolves");
            w.StartAttack(e, "wolves"); Step(w, k.windup + .1f);
            var wolves = w.enemies.FindAll(a => a.role == EnemyRole.RuhKurdu);
            Assert(wolves.Count == 2, "Two spirit wolves are summoned: " + wolves.Count);
            foreach (var wolf in wolves)
                Assert(wolf.health == 1 && Mathf.Approximately(wolf.size, .6f) && wolf.lifeTime > 5.7f && wolf.lifeTime <= 6 && wolf.speedMul == 1, "Wolf: 1 hp, size .6, 6 s life, normal speed");
            Assert(e.attackReady["wolves"] > w.clock + 100, "Wolves are once per phase");
            // Isırık: ısıran kurt 8 (beyaz) verir
            var wolfA = wolves[0]; pl.position.x = 35; wolfA.position.x = 35.9f; wolfA.face = -1; wolfA.view.ResetContacts();
            float before = pl.health; w.StartAttack(wolfA, "bite"); Step(w, .5f);
            Assert(before - pl.health == 8, "A wolf bite costs 8: " + (before - pl.health));
            int kills = w.kills;
            Step(w, 6f);
            Assert(w.enemies.FindAll(a => a.role == EnemyRole.RuhKurdu).Count == 0, "The wolves dissipate after 6 s");
            Assert(w.kills == kills, "Dissipating is not a kill");

            // Kılıçla tek vuruşta düşer
            w = Arena(root, 35, 41, out e); w.StartAttack(e, "wolves"); Step(w, k.windup + .1f);
            var one = w.enemies.Find(a => a.role == EnemyRole.RuhKurdu); w.Damage(one, 20, 1, false, false, w.player);
            Assert(one.Dead, "A wolf dies to one hit");

            // Evre 2: kurtlar x1.3 ve bir kez daha
            w = Arena(root, 35, 41, out e); e.health = e.maxHealth * .4f; e.invincible = 0;
            w.StartAttack(e, "wolves"); e.attackReady["wolves"] = w.clock + 999;
            e.Enter(ActionState.Idle); Step(w, .1f);
            Assert(e.phase == 2 && e.attack?.name == "bloodritual" && !e.attackReady.ContainsKey("wolves"), "Crossing 50% starts the blood ritual and re-opens the wolves");
            Step(w, 1.5f);
            w.StartAttack(e, "wolves"); Step(w, k.windup + .1f);
            wolves = w.enemies.FindAll(a => a.role == EnemyRole.RuhKurdu);
            Assert(wolves.Count == 2 && Mathf.Approximately(wolves[0].speedMul, 1.3f), "Phase 2 wolves run x1.3");
        }

        static void Bond(GameRoot root)
        {
            var w = Arena(root, 35, 41, out var e); float floor = w.zone.floor; e.health = 120;
            Actor G(float x, EnemyRole role, float hp) { var g = w.Spawn(x, floor, role); g.intentTime = 99; g.health = hp; g.view.ResetContacts(); return g; }
            var shield = G(43, EnemyRole.GoblinKalkanli, 30); var knife = G(38, EnemyRole.Bicakci, 10); var far = G(48.5f, EnemyRole.Bicakci, 10);
            var human = w.Spawn(40, floor, EnemyRole.Nefer); human.intentTime = 99; human.health = 10;
            w.StartAttack(e, "bloodbond"); Step(w, EnemyProfile.For(EnemyRole.Kircil).Find("bloodbond").windup + .1f);
            Assert(Mathf.Abs(shield.health - 47.5f) < .01f && Mathf.Abs(knife.health - 17.5f) < .01f, "Blood bond heals 25% of max: " + shield.health + ", " + knife.health);
            Assert(far.health == 10 && human.health == 10, "Beyond 6 u (and humans) are untouched");
            Assert(e.health == 120, "He does not heal himself: " + e.health);
            Assert(e.attackReady["bloodbond"] > w.clock + 7, "Cooldown 8");
            // Kendiliğinden: canı yarıdan az goblin varsa ilk seçim kan bağı
            w = Arena(root, 35, 41, out e); e.intentTime = 0; e.health = 150; floor = w.zone.floor;
            var hurt = w.Spawn(43, floor, EnemyRole.GoblinKalkanli); hurt.intentTime = 99; hurt.health = 20; hurt.view.ResetContacts();
            string first = null; Step(w, 3f, () => { if (first == null && e.attack != null) first = e.attack.name; });
            Assert(first == "bloodbond", "A goblin under 50% nearby makes the bond his first choice: " + first);
            // Yaralı goblin yoksa seçilmez
            w = Arena(root, 35, 41, out e); e.intentTime = 0; var used = new HashSet<string>();
            var healthy = w.Spawn(43, w.zone.floor, EnemyRole.GoblinKalkanli); healthy.intentTime = 99; healthy.view.ResetContacts();
            Step(w, 8f, () => { if (e.attack != null) used.Add(e.attack.name); });
            Assert(!used.Contains("bloodbond"), "No bond when nobody is hurt: " + string.Join(",", used));
        }

        static void Repel(GameRoot root)
        {
            // Köşe: 14.4'te biten zeminin kenarı arkasında (sağa dönük, arkası sol)
            var w = Arena(root, 16f, 15.2f, out var e); var pl = w.player;
            e.face = 1; e.velocity = Vector2.zero; Step(w, .05f, () => { e.position = new Vector2(15.2f, w.zone.floor); e.face = 1; pl.position.x = 16f; });
            Assert(w.Cornered(e), "Back to a pit edge with the player within 1.2 u is cornered");
            pl.position.x = 16.6f; Assert(!w.Cornered(e), "Player 1.4 u away: not cornered");
            pl.position.x = 16f;
            var k = EnemyProfile.For(EnemyRole.Kircil).Find("repel");
            e.intentTime = 0; string first = null; float before = pl.health;
            Step(w, 2f, () => { if (first == null && e.attack != null) first = e.attack.name; if (e.state != ActionState.Light) { e.position.x = 15.2f; pl.position.x = Mathf.Min(pl.position.x, 16f); } });
            Assert(first == "repel", "Cornered with the player on him, repel is the first choice: " + first);
            Assert(before - pl.health >= 14, "Repel hits for 14: " + (before - pl.health));

            // Düz zeminde aynı yakınlık: itme dalgası yok
            w = Arena(root, 40.8f, 40f, out e); pl = w.player; e.intentTime = 0; var used = new HashSet<string>();
            Assert(!w.Cornered(e), "Mid-ground is never cornered");
            Step(w, 8f, () => { if (e.attack != null) used.Add(e.attack.name); pl.position.x = Mathf.Clamp(pl.position.x, 38, 44); });
            Assert(!used.Contains("repel") && used.Count > 0, "Not cornered: no repel, used " + string.Join(",", used));

            // İtme dalgası kırmızıdır: kalkan tutan oyuncuya da 14 vurur ve 6 hızla savurur
            w = Arena(root, 16f, 15.2f, out e); pl = w.player; e.face = 1; w.StartAttack(e, "repel");
            float x0 = pl.position.x; bool blocking = false;
            for (int i = 0; i < 240 && pl.health == pl.maxHealth; i++)
            {
                w.Simulate(Dt, new InputFrame { block = true }, true);
                blocking |= pl.state == ActionState.Block;
            }
            Assert(blocking, "The player was holding a block when the wave landed");
            Assert(pl.health == pl.maxHealth - 14, "Repel is red: it lands for 14 through a held block: " + pl.health);
            Assert(pl.state == ActionState.Hurt && Mathf.Approximately(pl.knockback, 6), "Repel throws the blocking player back at 6: " + pl.state + " / " + pl.knockback);
            Step(w, .2f); Assert(pl.position.x > x0 + .3f, "The thrown player actually moves away from the shaman: " + (pl.position.x - x0));
        }

        static void Fog(GameRoot root)
        {
            var w = Arena(root, 20.8f, 20f, out var e); var pl = w.player; var k = EnemyProfile.For(EnemyRole.Kircil).Find("fogstep");
            e.face = 1; w.StartAttack(e, "fogstep"); Step(w, k.windup + .1f);
            Assert(Mathf.Abs(e.position.x - pl.position.x) >= 3.5f && Mathf.Abs(e.position.y - w.zone.floor) < .01f && e.invincible > 0, "Fog step lands far from the player on the floor and is untouchable: " + e.position + " vs " + pl.position);
        }

        static void Gate(GameRoot root)
        {
            root.roomMapOverride = null; root.roomProgress = new RoomProgress(); root.LoadZone(6, true); var w = root.world; var map = w.zone.rooms;
            var rituel = map.Find("r0_rituel"); var down = Array.Find(rituel.exits, x => x.target == "r1_giris");
            w.MoveToRoom("r0_rituel", rituel.bounds.position + new Vector2(3, 3));
            var kircil = w.enemies.Find(a => a.role == EnemyRole.Kircil);
            Assert(kircil != null && kircil.boss && w.Sealed && !w.ExitOpen(down) && !w.RegionCleared(0), "The ritual room and region 0 gate are shut while Kırçıl lives");
            Assert(w.BarTarget == kircil && EnemyProfile.For(kircil.role).title == "Kan Şamanı Kırçıl", "His bar names Kan Şamanı Kırçıl");
            foreach (var g in w.enemies.FindAll(a => a.role == EnemyRole.GoblinKalkanli)) { g.perched = false; w.Damage(g, 5000, 1, true, true); }
            Assert(w.Sealed && !w.ExitOpen(down), "Killing his guards does not open the gate");
            w.Damage(kircil, 5000, 1, true, true);
            Assert(!w.Sealed && w.ExitOpen(down) && w.RegionCleared(0), "His death opens the region 0 gate");
            root.roomProgress = new RoomProgress(); root.LoadZone(0, true);
        }
    }
}
