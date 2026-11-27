using System;
using System.Collections.Generic;
using UnityEngine;

namespace KaramaniReborn.Editor
{
    // Domuz Binicisi Çatal ve domuzunun (Docs/specs/2026-10-12-goblin-part2-design.md §4.2, plan Görev 7) otomatik denetimi:
    // boydan boya hücum (gidiş ve dönüş, çukura inmez), binekli duruş, yarı canda binekten atlayış, yaya mızrak kombosu,
    // ayrı doğan kolay domuz, bölge kapısı (yalnız Çatal'ın ölümü açar)
    static class CatalTests
    {
        const float Dt = 1f / 120;
        const int Forest = 5;   // doğrusal deneme alanı: zemin parçaları -8..11.8, 14.4..27.5, 30..61

        public static void Verify(GameRoot root)
        {
            Values();
            ChargeGoesAndReturns(root);
            ChargeNeverEndsInPit(root);
            ChargeHits(root);
            Mounted(root);
            Dismount(root);
            OnFoot(root);
            Boar(root);
            BoarAttacks(root);
            RoomAndGate(root);
            Debug.Log("KARAMANI_GOBLIN_CATAL_PASS · Çatal 180 / 80 / 1.15 (on foot .72, speed 1.6 x 1.5 = 2.4), mounted charge runs to 1 u past the player, turns and returns once (24 red, push 6, never ends over a pit, uses the whole room), lance 16 reach 2.8, rear shock r2 for 20, mounted poise only breaks with his guard, at 50% he dismounts (1 s untouchable, lands 1.5 u from the boar, no poise, spear combo 3 x 10 .45 s apart, backstep), exactly one boar (45 / 20, speed 2.6, size .8, no poise, charge 16 push 5, gore 10, dies to 3 light hits, heavy knocks it down 1.5 s, not healed by the blood bond), the region 1 gate opens only after Çatal dies");
        }

        static void Assert(bool ok, string message) => EnemyTests.Assert(ok, message);

        static void Step(GameWorld w, float seconds, Action each = null)
        {
            int steps = Mathf.RoundToInt(seconds * 120);
            for (int i = 0; i < steps; i++) { each?.Invoke(); w.Simulate(Dt, new InputFrame(), true); }
        }

        // Deneme alanı: Sisli Koru'nun düşmanları uzağa, oyuncu x'te sağa bakar, Çatal cx'te oyuncuya döner; kendiliğinden saldırmaz (intentTime 99)
        static GameWorld Arena(GameRoot root, float playerX, float catalX, out Actor e)
        {
            root.LoadZone(Forest, true); var w = root.world;
            foreach (var other in w.enemies) { other.position.x = 90; other.bait = false; other.intentTime = 99; }
            var pl = w.player; pl.maxHealth = pl.health = 9999; pl.position = new Vector2(playerX, w.zone.floor); pl.face = 1; pl.view.ResetContacts();
            e = w.Spawn(catalX, w.zone.floor, EnemyRole.Catal); e.face = catalX > playerX ? -1 : 1; e.intentTime = 99; e.view.ResetContacts();
            return w;
        }

        static bool OnSurface(ZoneDefinition z, Vector2 p)
        {
            foreach (var s in z.surfaces) if (!s.oneWay && p.x >= s.left + .3f - 1e-3f && p.x <= s.right - .3f + 1e-3f && Mathf.Abs(s.y - p.y) < .02f) return true;
            return false;
        }

        static int Count(GameWorld w, EnemyRole role) => w.enemies.FindAll(a => a.role == role && !a.Dead).Count;

        static void Values()
        {
            var p = EnemyProfile.For(EnemyRole.Catal);
            Assert(p.health == 180 && p.guard == 80 && p.halfBoss && p.title == "Domuz Binicisi Çatal" && Mathf.Approximately(p.size, 1.15f) && p.phaseAt == .5f && p.phaseShift == "dismount", "Çatal values 180 / 80 / half-boss / 1.15 / dismount at 50%");
            Assert(p.poise && p.poiseAlways && p.phase2NoPoise && Mathf.Approximately(p.phase2Size, .72f) && Mathf.Approximately(p.speed * p.phase2Speed, 2.4f), "Çatal: mounted poise, no poise and size .72 on foot, speed 2.4 on foot");
            var charge = p.Find("charge"); var back = p.Find("chargeback");
            Assert(charge.kind == AttackKind.Charge && charge.red && charge.damage == 24 && charge.push == 6 && charge.phase == 1 && charge.then == "chargeback", "charge: red, 24, push 6, then a return charge");
            Assert(back.kind == AttackKind.Charge && back.red && back.damage == 24 && back.push == 6 && back.reach == 0 && back.then == null, "the return charge is the same hit, chosen only as a follow-up, once");
            var lance = p.Find("lance");
            Assert(!lance.red && lance.damage == 16 && lance.reach == 2.8f && lance.phase == 1, "lance: white, 16, reach 2.8");
            var rear = p.Find("rear");
            Assert(rear.red && rear.damage == 20 && rear.reach == 2 && rear.kind == AttackKind.Slam && rear.phase == 1, "rear: red shock, radius 2, 20");
            var dis = p.Find("dismount");
            Assert(dis.kind == AttackKind.Dismount && Mathf.Approximately(dis.Duration, 1f) && dis.clip == "dismount", "dismount: 1 s, its own clip");
            var combo = p.Find("spearcombo");
            Assert(!combo.red && combo.hits == 3 && combo.hitGap >= .42f && Mathf.Approximately(combo.hitGap, .45f) && combo.damage == 10 && combo.phase == 2 && p.Find("backstep").phase == 2, "spearcombo: white, 3 x 10, .45 s apart, phase 2 with a backstep");

            var b = EnemyProfile.For(EnemyRole.Domuz);
            Assert(b.health == 45 && b.guard == 20 && b.speed == 2.6f && b.goblin && Mathf.Approximately(b.size, .8f) && b.bulk == 1.6f && !b.halfBoss && !b.poise && !b.poiseAlways && b.heavyKnockdown == 1.5f, "Domuz: 45 / 20, speed 2.6, goblin, size .8, bulk 1.6, no poise, heavy knockdown 1.5");
            var bc = b.Find("charge"); var gore = b.Find("gore");
            Assert(bc.red && bc.dash == 5 && bc.damage == 16 && bc.push == 5 && bc.cooldown == 3, "boar charge: red, dash 5, 16, push 5, cooldown 3");
            Assert(!gore.red && gore.reach == 1.3f && gore.damage == 10, "boar gore: white, reach 1.3, 10");
        }

        // Hücum: oyuncunun 1 birim ötesine, döner, bir kez daha geri; oyuncu dokunulmaz tutulur ki yerinde dursun
        static void ChargeGoesAndReturns(GameRoot root)
        {
            var w = Arena(root, 36, 50, out var e); var pl = w.player;
            w.StartAttack(e, "charge");
            Assert(Mathf.Abs(e.chargeTo - 35) < .01f && e.face == -1, "The charge aims 1 u past the player: " + e.chargeTo);
            float minX = e.position.x, turnX = float.NaN, to2 = float.NaN, endX = float.NaN; bool second = false; int faceBack = 0;
            Step(w, 7f, () =>
            {
                pl.invincible = 99; minX = Mathf.Min(minX, e.position.x);
                if (!second && e.attack?.name == "chargeback") { second = true; turnX = e.position.x; to2 = e.chargeTo; faceBack = e.face; }
                if (second && e.attack == null && float.IsNaN(endX)) endX = e.position.x;
            });
            Assert(Mathf.Abs(minX - 35) < .1f, "He ran across to 1 u past the player: " + minX);
            Assert(second && Mathf.Abs(turnX - 35) < .15f && faceBack == 1, "He turns and starts the return charge from there: " + turnX + " / face " + faceBack);
            Assert(Mathf.Abs(to2 - 37) < .01f && Mathf.Abs(endX - 37) < .1f, "The return charge ends 1 u past the player on the other side: " + to2 + " / " + endX);
            // Yalnız bir geri dönüş: ikinci bir geri hücum başlamaz
            w = Arena(root, 36, 50, out e); pl = w.player; var names = new List<string>();
            w.StartAttack(e, "charge");
            Step(w, 7f, () => { pl.invincible = 99; if (e.attack != null && (names.Count == 0 || names[^1] != e.attack.name)) names.Add(e.attack.name); });
            Assert(string.Join(",", names) == "charge,chargeback", "A charge is exactly out and back: " + string.Join(",", names));
        }

        // Çukurlu zeminde hücum: yarıçap boyunca zeminde kalır, hiçbir bacağı çukurda bitmez
        static void ChargeNeverEndsInPit(GameRoot root)
        {
            // Çatal 14.4-27.5 parçasında, oyuncu çukurun ötesinde (x 8)
            var w = Arena(root, 8, 20, out var e); var pl = w.player; float floor = w.zone.floor;
            w.StartAttack(e, "charge");
            Assert(e.chargeTo >= 14.7f - 1e-3f, "The charge stops at the pit edge, not over it: " + e.chargeTo);
            float minY = e.position.y; float end = float.NaN; bool second = false;
            Step(w, 6f, () =>
            {
                pl.invincible = 99; if (e.attack != null) minY = Mathf.Min(minY, e.position.y);   // yalnız saldırı sürerken (sonrası olağan yürüyüş)
                if (e.attack?.name == "chargeback") second = true;
                if (second && e.attack == null && float.IsNaN(end)) end = e.position.x;
            });
            Assert(second && minY > floor - .02f && OnSurface(w.zone, new Vector2(end + .02f, floor)) && end >= 14.7f - .02f, "Both legs end on the ground (x " + end + ", lowest y " + minY + ")");

            // Ters yön: Çatal sol parçada, oyuncu çukurun sağında
            w = Arena(root, 20, 5, out e); pl = w.player; floor = w.zone.floor;
            w.StartAttack(e, "charge");
            Assert(e.chargeTo <= 11.5f + 1e-3f, "Charging right stops at the pit edge: " + e.chargeTo);
            minY = e.position.y; end = float.NaN; second = false;
            Step(w, 6f, () =>
            {
                pl.invincible = 99; if (e.attack != null) minY = Mathf.Min(minY, e.position.y);   // yalnız saldırı sürerken (sonrası olağan yürüyüş)
                if (e.attack?.name == "chargeback") second = true;
                if (second && e.attack == null && float.IsNaN(end)) end = e.position.x;
            });
            Assert(second && minY > floor - .02f && OnSurface(w.zone, new Vector2(end - .02f, floor)) && end <= 11.5f + .02f, "Charging toward a far player stays over the ground (x " + end + ", lowest y " + minY + ")");

            // Yön değişince de: gerçek yapay zekâ ile ortada bırakılan oyuncuya hücum (çukurlu parçalar arasında)
            w = Arena(root, 25, 14.8f, out e); pl = w.player; floor = w.zone.floor; minY = e.position.y;
            e.intentTime = 0; e.cooldown = 0; var used = new HashSet<string>();
            Step(w, 10f, () => { pl.invincible = 99; if (e.attack != null) { minY = Mathf.Min(minY, e.position.y); used.Add(e.attack.name); } });
            Assert(minY > floor - .02f && e.grounded && OnSurface(w.zone, e.position), "Çatal never ends up in a pit while fighting (lowest y " + minY + ", used " + string.Join(",", used) + ")");
        }

        // Hücum vuruşu: 24 kırmızı, 6 savurur, bloklanmaz; zıplayan oyuncunun altından geçer
        static void ChargeHits(GameRoot root)
        {
            var w = Arena(root, 36, 50, out var e); var pl = w.player;
            pl.health = pl.maxHealth;
            float knock = float.NaN;
            w.StartAttack(e, "charge");
            int steps = 0;
            for (; steps < 600 && pl.health == pl.maxHealth; steps++) w.Simulate(Dt, new InputFrame { block = true }, true);
            knock = pl.knockback;
            Assert(pl.maxHealth - pl.health == 24 && pl.state == ActionState.Hurt, "The charge hits for 24 through a held block: " + (pl.maxHealth - pl.health));
            Assert(Mathf.Approximately(knock, -6), "and throws the player at 6 in the charge direction: " + knock);
            // Tek vuruş: aynı koşuda ikinci kez vurmaz
            float afterFirst = pl.health; Step(w, .6f);
            Assert(pl.health == afterFirst, "One charge leg hits only once");

            // Zıplayan oyuncu (ayakları > 1.2 yukarıda) koşunun altında kalır
            w = Arena(root, 36, 50, out e); pl = w.player; float air = w.zone.floor + 1.5f;
            w.StartAttack(e, "charge");
            Step(w, 2.4f, () => { pl.position.y = air; pl.velocity = Vector2.zero; pl.grounded = false; });
            Assert(pl.health == pl.maxHealth, "A player in the air over the run is not hit");
            // Kaçışın dokunulmazlığı da atlatır
            w = Arena(root, 36, 50, out e); pl = w.player;
            w.StartAttack(e, "charge");
            Step(w, 2.4f, () => { pl.invincible = 5; });
            Assert(pl.health == pl.maxHealth, "Dodge invulnerability avoids the charge");
        }

        // Binekli saldırılar ve duruş
        static void Mounted(GameRoot root)
        {
            // Mızrak dürtüşü: 16 beyaz, erim 2.8
            var w = Arena(root, 36, 38.5f, out var e); var pl = w.player;
            w.StartAttack(e, "lance"); Step(w, EnemyProfile.For(EnemyRole.Catal).Find("lance").Duration + .1f);
            Assert(pl.maxHealth - pl.health == 16, "Lance hits for 16 at 2.5 u: " + (pl.maxHealth - pl.health));
            w = Arena(root, 36, 39.4f, out e); pl = w.player;
            w.StartAttack(e, "lance"); Step(w, 1f);
            Assert(pl.health == pl.maxHealth, "Lance does not reach 3.4 u");
            // Şahlanma: yarıçap 2'de 20 kırmızı (blok durdurmaz), 2.6'da vurmaz
            w = Arena(root, 36, 37.8f, out e); pl = w.player;
            w.StartAttack(e, "rear");
            for (int i = 0; i < 360 && pl.health == pl.maxHealth; i++) w.Simulate(Dt, new InputFrame { block = true }, true);
            Assert(pl.maxHealth - pl.health == 20, "Rear shock hits for 20 inside radius 2, red through a block: " + (pl.maxHealth - pl.health));
            w = Arena(root, 36, 38.6f, out e); pl = w.player;
            w.StartAttack(e, "rear"); Step(w, 1.6f);
            Assert(pl.health == pl.maxHealth, "Rear shock stops at radius 2");
            // Şok her yöne yayılır: oyuncu arkasında olsa da vurur
            w = Arena(root, 36, 34.4f, out e); pl = w.player; e.face = -1;
            w.StartAttack(e, "rear"); Step(w, 1.6f);
            Assert(pl.maxHealth - pl.health == 20, "The shock rings all round him: " + (pl.maxHealth - pl.health));

            // Duruş: hafif ve ağır vuruş binekliyi sendeletmez; yalnız dengesi (80) kırılınca sendeler
            w = Arena(root, 36, 38, out e); pl = w.player; w.Damage(e, 20, -1, false, false, pl);
            Assert(e.state != ActionState.Hurt && e.health == 160, "A light hit does not stagger the mounted Çatal: " + e.state);
            w = Arena(root, 36, 38, out e); pl = w.player; w.Damage(e, 44, -1, true, false, pl);
            Assert(e.state != ActionState.Hurt && e.health == 136, "A heavy hit does not stagger him either: " + e.state);
            Step(w, .3f); w.Damage(e, 20, -1, false, false, pl);
            Assert(e.state == ActionState.Hurt, "His guard breaking (66 + 20 > 80) does stagger him");
            // Hafif vuruşlar yeterince çok olursa denge de kırılır (denge arada biraz dolar)
            w = Arena(root, 36, 38, out e); pl = w.player; int light = 0; e.maxHealth = e.health = 9999;   // evre geçişi (yarı can) araya girmesin
            for (int i = 0; i < 8 && e.state != ActionState.Hurt; i++) { w.Damage(e, 20, -1, false, false, pl); light++; Step(w, .15f); }
            Assert(e.state == ActionState.Hurt && light >= 4, "Repeated light hits eventually break his guard and stagger him: " + light);
        }

        // Yarı canda binekten atlar
        static void Dismount(GameRoot root)
        {
            var w = Arena(root, 36, 50, out var e); var pl = w.player; float floor = w.zone.floor;
            Assert(e.phase == 1 && Mathf.Approximately(e.size, 1.15f) && Count(w, EnemyRole.Domuz) == 0, "Starts mounted, no boar yet");
            e.health = 85;   // 50%'nin (90) altı
            Step(w, .02f);
            Assert(e.phase == 2 && e.attack?.name == "dismount" && e.invincible > .9f, "Crossing 50% starts the dismount and he is untouchable: " + e.attack?.name + " / " + e.invincible);
            Step(w, .5f);
            Assert(e.invincible > .3f, "Still untouchable half-way");
            w.Damage(e, 50, 1, true, false, pl);
            Assert(e.health == 85, "Hits during the dismount do nothing: " + e.health);
            Step(w, .43f);
            Assert(e.invincible > 0 && e.attack?.name == "dismount", "Untouchable until the 1 s are over: " + e.invincible);
            Step(w, .1f);
            Assert(e.invincible <= 0 && e.attack == null && e.grounded, "After 1 s he is on his feet and hittable");
            var boars = w.enemies.FindAll(a => a.role == EnemyRole.Domuz);
            Assert(boars.Count == 1, "Exactly one boar spawns: " + boars.Count);
            var boar = boars[0];
            Assert(Mathf.Abs(boar.position.x - 50) < .1f && OnSurface(w.zone, boar.position) && boar.maxHealth == 45 && boar.maxGuard == 20, "The boar stands where he rode, on solid ground, 45 / 20: " + boar.position);
            Assert(Mathf.Abs(Mathf.Abs(e.position.x - boar.position.x) - 1.5f) < .05f && Mathf.Abs(e.position.y - floor) < .01f && OnSurface(w.zone, e.position), "Çatal lands 1.5 u from the boar on solid ground: " + e.position + " vs " + boar.position);
            Assert(Mathf.Approximately(e.size, .72f) && e.phase == 2, "On foot he is .72");
            Step(w, 4f);
            Assert(Count(w, EnemyRole.Domuz) == 1, "No second boar ever appears");
            // Yaya: hafif vuruş sendeletir (duruş yok)
            e.invincible = 0; e.Enter(ActionState.Idle); w.Damage(e, 20, 1, false, false, pl);
            Assert(e.state == ActionState.Hurt, "On foot, a light hit staggers him: " + e.state);
        }

        // Yaya: mızrak kombosu (3 vuruş, .45 sn arayla, 10'ar), geri adım
        static void OnFoot(GameRoot root)
        {
            var w = Arena(root, 36, 37.6f, out var e); var pl = w.player;
            e.phase = 2; e.size = .72f; e.face = -1;
            var times = new List<float>(); float last = pl.health;
            w.StartAttack(e, "spearcombo");
            string chained = null; float x0 = e.position.x;
            Step(w, 2.2f, () =>
            {
                if (pl.health < last) { times.Add(w.clock); Assert(last - pl.health == 10, "Each spear hit costs 10: " + (last - pl.health)); }
                last = pl.health;
                if (chained == null && e.attack?.name == "backstep") chained = "backstep";
            });
            Assert(times.Count == 3, "The spear combo lands 3 hits: " + times.Count);
            Assert(times.Count == 3 && times[1] - times[0] >= .42f && times[2] - times[1] >= .42f, "The hits are at least .42 s apart");
            Assert(chained == "backstep", "The combo ends with a backstep");
            // Beyaz: bloklanır
            w = Arena(root, 36, 37.6f, out e); pl = w.player; e.phase = 2; e.face = -1;
            w.StartAttack(e, "spearcombo");
            for (int i = 0; i < 300; i++) w.Simulate(Dt, new InputFrame { block = true }, true);
            Assert(pl.health == pl.maxHealth, "The spear combo is white: a held block stops it");
            // Hız: yayada 2.4
            w = Arena(root, 30, 40, out e); pl = w.player; e.phase = 2; e.intentTime = 99; float start = e.position.x;
            Step(w, 1f, () => pl.invincible = 99);
            Assert(Mathf.Abs((start - e.position.x) - 2.4f) < .25f, "On foot he walks at 2.4: " + (start - e.position.x));
        }

        // Domuz: kolay, kısa ömürlü, ayrı bir düşman
        static void Boar(GameRoot root)
        {
            var w = Arena(root, 36, 50, out var e); var pl = w.player; float floor = w.zone.floor;
            var boar = w.Spawn(42, floor, EnemyRole.Domuz); boar.intentTime = 99; boar.view.ResetContacts();
            Assert(boar.health == 45 && Mathf.Approximately(boar.size, .8f), "Boar spawned with 45 hp, size .8");
            w.Damage(boar, 20, -1, false, false, pl); Assert(boar.health == 25 && !boar.Dead, "One light hit leaves 25");
            Step(w, .3f); w.Damage(boar, 20, -1, false, false, pl); Assert(boar.health == 5 && !boar.Dead, "Two leave 5");
            Step(w, .3f); w.Damage(boar, 20, -1, false, false, pl);
            Assert(boar.Dead, "Three light hits kill the boar (45 hp vs 20 per hit)");
            Assert(!e.Dead && w.enemies.Contains(e), "Çatal is unaffected by the boar's death");
            // Ağır vuruş yere serer (1.5 sn); duruşu yok
            w = Arena(root, 36, 50, out e); pl = w.player; boar = w.Spawn(42, w.zone.floor, EnemyRole.Domuz); boar.intentTime = 99; boar.view.ResetContacts();
            boar.Enter(ActionState.Idle); w.Damage(boar, 44, -1, true, false, pl);
            Assert(!boar.Dead && boar.state == ActionState.Hurt && Mathf.Approximately(boar.duration, 1.5f), "A heavy hit knocks the boar down for 1.5 s: " + boar.state + " / " + boar.duration);
            // Hafif vuruş saldırısını kesen: duruşsuz
            w = Arena(root, 36, 50, out e); pl = w.player; boar = w.Spawn(40, w.zone.floor, EnemyRole.Domuz); boar.intentTime = 99; boar.view.ResetContacts();
            w.StartAttack(boar, "gore"); Step(w, .1f); w.Damage(boar, 20, -1, false, false, pl);
            Assert(boar.state == ActionState.Hurt, "The boar has no poise: a hit in mid-attack staggers it");
            // Kan bağı domuzu iyileştirmez, Çatal'ı iyileştirir; domuz liderden cesaret almaz, lider değildir
            w = Arena(root, 36, 50, out e);
            var kircil = w.Spawn(44, w.zone.floor, EnemyRole.Kircil); kircil.intentTime = 99; kircil.view.ResetContacts();
            boar = w.Spawn(42, w.zone.floor, EnemyRole.Domuz); boar.intentTime = 99; boar.health = 10; boar.view.ResetContacts();
            w.StartAttack(kircil, "bloodbond"); Step(w, EnemyProfile.For(EnemyRole.Kircil).Find("bloodbond").windup + .1f);
            Assert(boar.health == 10, "Blood bond does not heal the boar: " + boar.health);
            Assert(!w.Emboldened(boar), "The boar is not part of the pack");
            w.Damage(kircil, 5000, 1, true, true);
            Assert(w.enemies.TrueForAll(a => a.Dead || a.regroup <= 0 || a.role != EnemyRole.Domuz), "A dead leader does not make the boar regroup");
        }

        // Domuzun iki saldırısı da hasarını verir; kendi başına saldırır
        static void BoarAttacks(GameRoot root)
        {
            // Hücum: 5 birim, 16 kırmızı, 5 savurur
            var w = Arena(root, 36, 50, out var e); var pl = w.player; float floor = w.zone.floor;
            var boar = w.Spawn(40, floor, EnemyRole.Domuz); boar.face = -1; boar.intentTime = 99; boar.view.ResetContacts();
            float x0 = boar.position.x;
            w.StartAttack(boar, "charge");
            for (int i = 0; i < 400 && pl.health == pl.maxHealth; i++) w.Simulate(Dt, new InputFrame { block = true }, true);
            Assert(pl.maxHealth - pl.health == 16 && pl.state == ActionState.Hurt && Mathf.Approximately(pl.knockback, -5), "Boar charge: 16 red through a block, push 5: " + (pl.maxHealth - pl.health) + " / " + pl.knockback);
            Step(w, 1.4f);
            Assert(x0 - boar.position.x > 3.5f && x0 - boar.position.x < 5.3f && OnSurface(w.zone, boar.position), "The dash covers about 5 u and ends on the ground: " + (x0 - boar.position.x));
            // Dişle savurma: 10 beyaz, erim 1.3
            w = Arena(root, 36, 50, out e); pl = w.player;
            boar = w.Spawn(37.1f, floor, EnemyRole.Domuz); boar.face = -1; boar.intentTime = 99; boar.view.ResetContacts();
            w.StartAttack(boar, "gore"); Step(w, 1f);
            Assert(pl.maxHealth - pl.health == 10, "Boar gore hits for 10: " + (pl.maxHealth - pl.health));
            w = Arena(root, 36, 50, out e); pl = w.player;
            boar = w.Spawn(37.1f, floor, EnemyRole.Domuz); boar.face = -1; boar.intentTime = 99; boar.view.ResetContacts();
            w.StartAttack(boar, "gore");
            for (int i = 0; i < 240; i++) w.Simulate(Dt, new InputFrame { block = true }, true);
            Assert(pl.health == pl.maxHealth, "Gore is white: a held block stops it");
            // Kendiliğinden: domuz oyuncuya yürür ve saldırır
            w = Arena(root, 36, 50, out e); pl = w.player; e.position.x = 90;
            boar = w.Spawn(44, floor, EnemyRole.Domuz); boar.face = -1; boar.intentTime = 0; boar.view.ResetContacts(); var used = new HashSet<string>();
            Step(w, 10f, () => { if (boar.attack != null) used.Add(boar.attack.name); });
            Assert(used.Count > 0 && pl.health < pl.maxHealth, "The boar attacks on its own: " + string.Join(",", used));
        }

        // Gerçek oda: hücum tüm genişliği kullanır; yalnız Çatal'ın ölümü kapıyı açar
        static void RoomAndGate(GameRoot root)
        {
            root.roomMapOverride = null; root.roomProgress = new RoomProgress(); root.LoadZone(6, true); var w = root.world; var map = w.zone.rooms;
            var room = map.Find("r1_catal"); var left = Array.Find(room.exits, x => x.target == "r2_kapi");
            w.MoveToRoom("r1_catal", room.bounds.position + new Vector2(20, 3));
            var catal = w.enemies.Find(a => a.role == EnemyRole.Catal); var pl = w.player;
            pl.maxHealth = pl.health = 9999;
            Assert(catal != null && catal.boss && w.Sealed && !w.ExitOpen(left) && !w.RegionCleared(1), "Hücum Meydanı is sealed and the gate shut while Çatal lives");
            Assert(w.BarTarget == catal && EnemyProfile.For(catal.role).title == "Domuz Binicisi Çatal", "His bar names Domuz Binicisi Çatal");
            // 40 birim ötedeki oyuncuya kendiliğinden ilk iş hücum eder
            string first = null; float startX = catal.position.x;
            Step(w, 3f, () => { pl.invincible = 99; if (first == null && catal.attack != null) first = catal.attack.name; });
            Assert(first == "charge", "From across the room his first move is the charge: " + first);
            // Tüm genişlik: hücumun kendisi ~40 birim koşar
            w = RoomAgain(root, out room, out catal, out pl);
            startX = catal.position.x;
            w.StartAttack(catal, "charge"); float target = catal.chargeTo;
            Assert(Mathf.Abs(startX - target) > 38f && OnSurface(w.zone, new Vector2(target, catal.position.y)), "The charge crosses the whole room (" + Mathf.Abs(startX - target) + " u) to solid ground");
            float floorY = catal.position.y, minY = floorY; bool second = false; float end = float.NaN;
            Step(w, 8f, () =>
            {
                pl.invincible = 99; minY = Mathf.Min(minY, catal.position.y);
                if (catal.attack?.name == "chargeback") second = true;
                if (second && catal.attack == null && float.IsNaN(end)) end = catal.position.x;
            });
            Assert(second && minY > floorY - .02f && OnSurface(w.zone, new Vector2(end, floorY)), "Out and back inside the room, ends on the floor: " + end);

            // Kapı: domuzu öldürmek açmaz, Çatal'ı öldürmek açar
            w = RoomAgain(root, out room, out catal, out pl);
            left = Array.Find(room.exits, x => x.target == "r2_kapi");
            catal.health = catal.maxHealth * .4f; catal.intentTime = 99;
            Step(w, 1.5f, () => pl.invincible = 99);
            var boar = w.enemies.Find(a => a.role == EnemyRole.Domuz);
            Assert(Count(w, EnemyRole.Domuz) == 1 && boar != null && boar.spawnId == null, "He dismounted in the real room and left one boar (not a map spawn)");
            Assert(OnSurface(w.zone, boar.position), "The boar stands on the room floor: " + boar.position);
            w.Damage(boar, 5000, 1, true, true);
            Assert(boar.Dead && w.Sealed && !w.ExitOpen(left) && !w.RegionCleared(1), "Killing the boar does not open the gate");
            Assert(w.BarTarget == catal, "The boss bar keeps showing Çatal");
            w.Damage(catal, 5000, 1, true, true);
            Assert(!w.Sealed && w.ExitOpen(left) && w.RegionCleared(1), "Çatal's death opens the way to Kemik Tahtı");
            root.roomProgress = new RoomProgress(); root.LoadZone(0, true);
        }

        static GameWorld RoomAgain(GameRoot root, out Room room, out Actor catal, out Actor pl)
        {
            root.roomMapOverride = null; root.roomProgress = new RoomProgress(); root.LoadZone(6, true); var w = root.world;
            room = w.zone.rooms.Find("r1_catal");
            w.MoveToRoom("r1_catal", room.bounds.position + new Vector2(20, 3));
            catal = w.enemies.Find(a => a.role == EnemyRole.Catal); pl = w.player; pl.maxHealth = pl.health = 9999;
            catal.intentTime = 99;
            return w;
        }
    }
}
