using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KaramaniReborn.Editor
{
    // Oymak Beyi Kara Diş'in birinci evresinin (Docs/specs/2026-10-12-goblin-part2-design.md §5.1-5.4, plan Görev 8) otomatik denetimi:
    // pala kombosu (dördüncü vuruşun savuşturulması), yatay kesik, X atılışı, yükselen kesik, geri ışınlanma, üçgen hava saldırısı,
    // kaya sekmesi, çekme büyüsü, gök ateşi, taht salonunda can çubuğu
    static class KaraDisTests
    {
        const float Dt = 1f / 120;
        const int Forest = 5;   // doğrusal deneme alanı: zemin parçaları -8..11.8, 14.4..27.5, 30..61

        public static void Verify(GameRoot root)
        {
            Values();
            Combo(root);
            Spin(root);
            XDash(root);
            RisingCut(root);
            Blink(root);
            Triangle(root);
            Pull(root);
            SkyFire(root);
            ThroneHall(root);
            DeathMidTriangle(root);
            Debug.Log("KARAMANI_GOBLIN_KARADIS_P1_PASS · Kara Diş 420 / 80 / speed 3.2 / 1.1; combo 4 x 12 .45 s apart, only a parried 4th hit staggers him 1.4 s; spin r2.2 for 20 (red, .35 s crouch; jump or dodge avoids; chosen within 1 u or after 2 hits in a row); xdash 4 u through the player, ends behind on solid ground (pit edge, wall), 16, a parry stumbles him 1 s; risingcut 16 only when the player is above; blink 3 u back to solid ground (shorter near a pit), cooldown 3, after a parry, then skyfire / xdash; triangle: back-up leap, two hangs with red glints, dive 18 at the player, bounce, slam 22 r1.2 at the player's new x, grounded and open 1.2 s, all landings standable; rock leap onto a throne-hall rock then the triangle; pull .6 s red-eyed windup, pulls up to 6 u then spin or combo, a dodge in the windup makes it fail and leaves him open .8 s; skyfire stands still 1 s, 3 balls .5 s apart, rings .7 s before impact at the player's spot of that moment, 16 each, a moving player takes 0; throne-hall bar reads Oymak Beyi Kara Diş and he wakes across the 2x1 hall; dying hanging in the triangle he falls to the hall floor, lies dead and the finale still fires");
        }

        static void Assert(bool ok, string message) => EnemyTests.Assert(ok, message);

        static void Step(GameWorld w, float seconds, Action each = null, Func<InputFrame> input = null)
        {
            int steps = Mathf.RoundToInt(seconds * 120);
            for (int i = 0; i < steps; i++) { each?.Invoke(); w.Simulate(Dt, input?.Invoke() ?? new InputFrame(), true); }
        }

        // Deneme alanı: Sisli Koru'nun düşmanları uzağa, oyuncu x'te sağa bakar, Kara Diş kx'te oyuncuya döner; kendiliğinden saldırmaz (intentTime 99)
        static GameWorld Arena(GameRoot root, float playerX, float kx, out Actor e)
        {
            root.LoadZone(Forest, true); var w = root.world;
            foreach (var other in w.enemies) { other.position.x = 90; other.bait = false; other.intentTime = 99; }
            var pl = w.player; pl.maxHealth = pl.health = 9999; pl.position = new Vector2(playerX, w.zone.floor); pl.face = 1; pl.view.ResetContacts();
            e = w.Spawn(kx, w.zone.floor, EnemyRole.KaraDis, true); e.face = kx > playerX ? -1 : 1; e.intentTime = 99; e.view.ResetContacts();
            return w;
        }

        static bool OnSurface(ZoneDefinition z, Vector2 p)
        {
            foreach (var s in z.surfaces) if (!s.oneWay && p.x >= s.left + .3f - 1e-3f && p.x <= s.right - .3f + 1e-3f && Mathf.Abs(s.y - p.y) < .02f) return true;
            return false;
        }

        static bool InWall(ZoneDefinition z, Vector2 p)
        {
            foreach (var r in z.walls) if (r.yMin < p.y + 1.5f && r.yMax > p.y + .05f && p.x + .25f > r.xMin + 1e-3f && p.x - .25f < r.xMax - 1e-3f) return true;
            return false;
        }

        static float Lost(Actor pl) => pl.maxHealth - pl.health;
        static EnemyAttack K(string name) => EnemyProfile.For(EnemyRole.KaraDis).Find(name);

        static void Values()
        {
            var p = EnemyProfile.For(EnemyRole.KaraDis);
            Assert(p.health == 420 && p.guard == 80 && p.speed == 3.2f && Mathf.Approximately(p.size, 1.1f) && p.title == "Oymak Beyi Kara Diş" && p.goblin && p.sheet == "captain" && p.phaseAt == .5f, "Kara Diş 420 / 80 / speed 3.2 / size 1.1, phase 2 at 50%");
            var combo = K("combo");
            Assert(!combo.red && combo.damage == 12 && combo.hits == 4 && combo.hitTimes.Length == 4 && combo.hitTimes[1] == .45f && combo.hitTimes[2] == .9f && combo.hitTimes[3] == 1.35f && combo.lastParry && combo.parryStagger == 1.4f, "combo: white 4 x 12 at 0 / .45 / .9 / 1.35, parried 4th staggers 1.4 s");
            var spin = K("spin");
            Assert(spin.red && spin.kind == AttackKind.Slam && spin.reach == 2.2f && spin.damage == 20 && spin.windup == .35f, "spin: red, radius 2.2, 20, .35 s crouch");
            var x = K("xdash");
            Assert(!x.red && x.dashThrough == 4 && x.damage == 16 && x.parryStagger == 1, "xdash: white, 4 u, 16, parry stumbles 1 s");
            var rc = K("risingcut");
            Assert(!rc.red && rc.above && rc.damage == 16, "risingcut: white, 16, only above");
            var blink = K("blink");
            Assert(blink.kind == AttackKind.Blink && blink.landGap == 3 && blink.cooldown == 3, "blink: 3 u back, cooldown 3");
            var tri = K("triangle");
            Assert(tri.red && tri.damage == 18 && tri.damage2 == 22 && tri.radius == 1.2f && tri.recovery == 1.2f && Mathf.Approximately(tri.active, GameWorld.TriEdges[^1]), "triangle: red, dive 18, slam 22 r1.2, open 1.2 s");
            var pull = K("pull");
            Assert(pull.red && pull.spell && pull.kind == AttackKind.Pull && pull.windup == .6f && pull.damage == 0, "pull: red spell, .6 s windup, no hit");
            var sky = K("skyfire");
            Assert(sky.red && sky.kind == AttackKind.SkyFire && sky.hits == 3 && sky.damage == 16 && Mathf.Approximately(sky.Duration, 1f), "skyfire: red, 3 balls, 16, stands 1 s");
            Assert(K("rockleap").then == "triangle", "rock leap goes into the triangle");
            foreach (var k in p.attacks) Assert(k.clip == k.name, "Every Kara Diş attack has its own clip: " + k.name + " -> " + k.clip);
            Assert(GameWorld.SkyFireGap == .5f && GameWorld.SkyFireWarn == .7f && GameWorld.PullMax == 6 && GameWorld.PullOpen == .8f, "skyfire .5 apart / ring .7, pull up to 6, open .8");
        }

        // Kombo: her vuruş ayrı savuşturulur; ilk üçü onu durdurmaz, dördüncüsü 1.4 sn sendeletir
        static void Combo(GameRoot root)
        {
            var k = K("combo");
            var w = Arena(root, 36, 37.6f, out var e); var pl = w.player;
            float start = w.clock; var hits = new List<float>(); float last = pl.health;
            w.StartAttack(e, "combo");
            Step(w, k.Duration + .1f, () => { if (pl.health < last) hits.Add(w.clock - start); last = pl.health; });
            Assert(hits.Count == 4 && Lost(pl) == 48, "The combo lands 4 hits of 12: " + hits.Count + " / " + Lost(pl));
            for (int i = 1; i < hits.Count; i++) Assert(hits[i] - hits[i - 1] >= .42f, "Combo hits at least .42 s apart");

            // Her vuruşu savuşturma: blok her vuruştan hemen önce basılır
            w = Arena(root, 36, 37.6f, out e); pl = w.player;
            w.StartAttack(e, "combo"); float t0 = w.clock;
            InputFrame ParryAll() { float t = w.clock - t0 - k.windup; foreach (float h in k.hitTimes) if (t >= h - .07f && t < h + .08f) return new InputFrame { block = true }; return new InputFrame(); }
            Step(w, k.windup + k.hitTimes[2] + .2f, null, ParryAll);
            Assert(Lost(pl) == 0 && e.state == ActionState.Light && e.attack?.name == "combo" && e.wasParried, "Parrying hits 1-3 deflects them but he keeps going: " + e.state + " / " + e.attack?.name);
            Step(w, k.hitTimes[3] - k.hitTimes[2] - .1f, null, ParryAll);
            Assert(Lost(pl) == 0 && e.state == ActionState.Hurt && Mathf.Approximately(e.duration, 1.4f), "Parrying the 4th hit staggers him for 1.4 s: " + e.state + " / " + e.duration);
            Assert(pl.riposte > 0 && pl.riposteTarget == e.id, "The 4th-hit parry opens the riposte");

            // Yalnız ilk vuruşu savuşturmak sendeletmez
            w = Arena(root, 36, 37.6f, out e); pl = w.player;
            w.StartAttack(e, "combo"); t0 = w.clock;
            Step(w, k.windup + .3f, null, () => { float t = w.clock - t0 - k.windup; return new InputFrame { block = t >= -.07f && t < .08f }; });
            Assert(e.state == ActionState.Light && e.attack?.name == "combo", "A parried first hit does not stagger him");
        }

        // Yatay kesik: yarıçap 2.2 (iki yanda), 20 kırmızı; zıplama ya da kaçış atlatır; dibine girince ya da iki vuruştan sonra seçilir
        static void Spin(GameRoot root)
        {
            var k = K("spin");
            var w = Arena(root, 36, 38.1f, out var e); var pl = w.player;
            w.StartAttack(e, "spin"); Step(w, k.windup - .02f, null, () => new InputFrame { block = true });
            Assert(Lost(pl) == 0, "No hit during the .35 s crouch");
            Step(w, .3f, null, () => new InputFrame { block = true });
            Assert(Lost(pl) == 20, "Spin hits for 20 at 2.1 u through a block (red): " + Lost(pl));
            w = Arena(root, 36, 38.4f, out e); pl = w.player;
            w.StartAttack(e, "spin"); Step(w, k.Duration);
            Assert(Lost(pl) == 0, "Spin stops at radius 2.2 (2.4 u is safe)");
            w = Arena(root, 36, 34.2f, out e); pl = w.player; e.face = -1;
            w.StartAttack(e, "spin"); Step(w, k.Duration);
            Assert(Lost(pl) == 20, "The spin cuts all round him (player behind)");
            // Zıplama: ayakları 1.2'den yukarıda olan atlatır
            w = Arena(root, 36, 37.5f, out e); pl = w.player; float air = w.zone.floor + 1.5f;
            w.StartAttack(e, "spin"); Step(w, k.Duration, () => { pl.position.y = air; pl.velocity = Vector2.zero; pl.grounded = false; });
            Assert(Lost(pl) == 0, "Jumping over the spin avoids it");
            w = Arena(root, 36, 37.5f, out e); pl = w.player;
            w.StartAttack(e, "spin"); Step(w, k.Duration, () => pl.invincible = .3f);
            Assert(Lost(pl) == 0, "Dodge invulnerability avoids it");
            // Seçim
            w = Arena(root, 36, 36.8f, out e);
            Assert(w.PickAttack(e)?.name == "spin", "Player within 1 u: spin");
            w = Arena(root, 36, 37.8f, out e); e.hitStreak = 2;
            Assert(w.PickAttack(e)?.name == "spin", "After 2 hits in a row: spin (1.8 u)");
            w = Arena(root, 36, 37.8f, out e); pl = w.player;
            w.Damage(e, 20, 1, false, false, pl); Step(w, .2f); w.Damage(e, 20, 1, false, false, pl);
            Assert(e.hitStreak == 2 && w.PickAttack(e)?.name == "spin", "Two real hits count as a streak: " + e.hitStreak);
            w.StartAttack(e, "combo");
            Assert(e.hitStreak == 0, "Starting an attack clears the streak");
        }

        // X atılışı: 4 birim, oyuncunun içinden arkasına, sağlam zemine; 16 beyaz; savuşturulursa 1 sn sürçer
        static void XDash(GameRoot root)
        {
            var w = Arena(root, 36, 38, out var e); var pl = w.player;
            w.StartAttack(e, "xdash");
            Assert(Mathf.Abs(e.chargeTo - 34) < .01f, "The X dash aims 4 u ahead, through the player: " + e.chargeTo);
            Vector2 end = Vector2.zero; bool ended = false;
            Step(w, 1.4f, () => { if (!ended && e.attack == null) { ended = true; end = e.position; } });
            Assert(Lost(pl) == 16 && Mathf.Abs(end.x - 34) < .1f && OnSurface(w.zone, end), "Passes through for 16 and ends behind the player on the ground: " + Lost(pl) + " at " + end);
            // Beyaz: blok durdurur
            w = Arena(root, 36, 38, out e); pl = w.player;
            w.StartAttack(e, "xdash"); Step(w, 1.4f, null, () => new InputFrame { block = true });
            Assert(Lost(pl) == 0, "A held block stops the X dash (white)");
            // Savuşturma: 1 sn sürçer, kaymaz
            w = Arena(root, 36, 38, out e); pl = w.player; float t0 = w.clock;
            w.StartAttack(e, "xdash");
            float hitAt = K("xdash").windup + (38 - 36.8f) / GameWorld.ChargeSpeed;
            for (int i = 0; i < 240 && e.state != ActionState.Hurt; i++) { float t = w.clock - t0; w.Simulate(Dt, new InputFrame { block = t >= hitAt - .12f }, true); }
            float stumbleX = e.position.x;
            Assert(Lost(pl) == 0 && e.state == ActionState.Hurt && Mathf.Approximately(e.duration, 1), "A parried X dash makes him stumble for 1 s: " + e.state + " / " + e.duration);
            Step(w, .5f);
            Assert(Mathf.Abs(e.position.x - stumbleX) < .2f, "and he stumbles in place, no slide: " + (e.position.x - stumbleX));
            // Çukur kenarı: zemin bitince durur (çukura inmez), yine oyuncunun arkasında
            w = Arena(root, 31.6f, 33.5f, out e); pl = w.player;
            w.StartAttack(e, "xdash"); ended = false;
            Step(w, 1.4f, () => { if (!ended && e.attack == null) { ended = true; end = e.position; } });
            Assert(OnSurface(w.zone, end) && end.x >= 30.3f - .02f && end.x < 31.6f - .8f && end.y > w.zone.floor - .02f, "At a pit edge the dash stops on the ground behind the player: " + end);
            // Atılış oyuncunun arkasına varamıyorsa (dibinde çukur) seçilmez
            w = Arena(root, 30.6f, 32.2f, out e);
            for (int i = 0; i < 60; i++) Assert(w.PickAttack(e)?.name != "xdash", "No X dash when it cannot end behind the player");
        }

        // Yükselen kesik: yalnız oyuncu üstündeyken
        static void RisingCut(GameRoot root)
        {
            var w = Arena(root, 36, 36.9f, out var e); var pl = w.player; float floor = w.zone.floor;
            pl.position.y = floor + 1.6f; pl.grounded = false;
            Assert(w.PickAttack(e)?.name == "risingcut", "Player above (1.6 up, .9 across): risingcut");
            pl.position.y = floor + 1.1f;
            Assert(w.PickAttack(e)?.name != "risingcut", "Feet only 1.1 up is not above");
            pl.position = new Vector2(33.5f, floor + 1.6f);
            Assert(w.PickAttack(e)?.name != "risingcut", "Above but 3.4 u across: no risingcut");
            // Yerdeki oyuncuya hiçbir mesafede seçilmez
            w = Arena(root, 36, 40, out e);
            for (float d = .4f; d < 10; d += .3f)
            {
                e.position.x = 36 + d;
                for (int i = 0; i < 6; i++) Assert(w.PickAttack(e)?.name != "risingcut", "No risingcut against a grounded player at " + d);
            }
            // Vuruş: havadaki oyuncuya 16
            w = Arena(root, 36, 37, out e); pl = w.player; float air = w.zone.floor + 1.7f;
            w.StartAttack(e, "risingcut"); Step(w, K("risingcut").Duration, () => { pl.position.y = air; pl.velocity = Vector2.zero; pl.grounded = false; });
            Assert(Lost(pl) == 16, "Risingcut hits a player above for 16: " + Lost(pl));
        }

        // Geri ışınlanma: 3 birim geriye, sağlam zemine; bekleme 3 sn; savuşturmadan sonra; ardından gök ateşi ya da X atılışı
        static void Blink(GameRoot root)
        {
            var k = K("blink");
            var w = Arena(root, 39.3f, 40, out var e); var pl = w.player;
            e.attackReady["spin"] = w.clock + 99;
            Assert(w.PickAttack(e)?.name == "blink", "Player closes in and the spin is not ready: blink");
            float begun = w.clock; w.StartAttack(e, "blink");
            Assert(e.invincible > 0, "Untouchable while blinking");
            Step(w, k.windup + .02f);
            Assert(Mathf.Abs(e.position.x - 43) < .01f && OnSurface(w.zone, e.position) && e.face == -1, "Blinks 3 u backwards onto solid ground: " + e.position);
            Assert(Mathf.Abs(e.attackReady["blink"] - begun - 3) < .02f, "Blink cooldown 3 s: " + (e.attackReady["blink"] - w.clock));
            Step(w, k.Duration);
            Assert(e.blinked, "Remembers that he blinked");
            pl.position.x = e.position.x - .7f; e.attackReady["spin"] = w.clock + 99;
            Assert(w.PickAttack(e)?.name != "blink", "Blink is on cooldown");
            // Çukur arkada: kısalır ama yine sağlam zemine
            w = Arena(root, 18, 17, out e);
            w.StartAttack(e, "blink"); Step(w, k.windup + .02f);
            Assert(OnSurface(w.zone, e.position) && Mathf.Abs(e.position.x - 15) < .01f, "With a pit 3 u back he blinks only 2 u, onto the ground: " + e.position);
            // Savuşturulduysa ışınlanır; ışınlanmadan sonra gök ateşi ya da X atılışı
            w = Arena(root, 36, 38, out e); e.wasParried = true;
            Assert(w.PickAttack(e)?.name == "blink", "After a parried attack: blink");
            w = Arena(root, 36, 38.6f, out e); e.blinked = true; var seen = new HashSet<string>();
            for (int i = 0; i < 40; i++) seen.Add(w.PickAttack(e)?.name);
            Assert(seen.SetEquals(new[] { "xdash", "skyfire" }), "After a blink: skyfire or xdash only: " + string.Join(",", seen));
            w = Arena(root, 36, 39.5f, out e); e.blinked = true;
            for (int i = 0; i < 20; i++) Assert(w.PickAttack(e)?.name == "skyfire", "After a blink, out of dash reach: skyfire");
            // Gerçek akış: savuşturulan son vuruştan sonra ışınlanır
            w = Arena(root, 36, 37.6f, out e); pl = w.player; var combo = K("combo");
            w.StartAttack(e, "combo"); float t0 = w.clock; e.intentTime = 0;
            string after = null;
            Step(w, 5f, () => { if (after == null && e.attack != null && e.attack.name != "combo") after = e.attack.name; }, () =>
            { float t = w.clock - t0 - combo.windup; foreach (float h in combo.hitTimes) if (t >= h - .07f && t < h + .08f) return new InputFrame { block = true }; return new InputFrame(); });
            Assert(after == "blink", "After his combo is parried, his next move is the blink: " + after);
        }

        // Üçgen hava saldırısı
        static void Triangle(GameRoot root)
        {
            var k = K("triangle"); float floor;
            var w = Arena(root, 36, 40, out var e); var pl = w.player; floor = w.zone.floor;
            int glints = w.effects.RedGlints; float t0 = w.clock;
            w.StartAttack(e, "triangle");
            Vector2 apex = Vector2.zero; var hangGlints = new List<float>(); int lastGlints = glints;
            var hits = new List<(float t, float dmg)>(); float last = pl.health;
            Vector2 dive = Vector2.zero, slam = Vector2.zero; float diveTarget = float.NaN, slamTarget = float.NaN;
            int stage = -1;
            Step(w, k.windup + k.active + .02f, () =>
            {
                float t = w.clock - t0 - k.windup;
                if (w.effects.RedGlints != lastGlints) { hangGlints.Add(t); lastGlints = w.effects.RedGlints; }
                if (e.strike == 1 && stage != 1) apex = e.position;
                if (e.strike == 2 && stage != 2) diveTarget = pl.position.x;
                if (e.strike == 3 && stage != 3) dive = e.position;
                if (e.strike == 5 && stage != 5) slamTarget = pl.position.x;
                stage = e.strike;
                if (pl.health < last) hits.Add((t, last - pl.health)); last = pl.health;
            });
            slam = e.position;
            Assert(apex.x > 40 + 2 && apex.y > floor + 2.4f, "(a) leaps back (away from the player) and up: " + apex);
            Assert(hangGlints.Count == 3 && Mathf.Abs(hangGlints[1] - GameWorld.TriEdges[0]) < .03f && Mathf.Abs(hangGlints[2] - GameWorld.TriEdges[3]) < .03f, "A red glint in the windup and one at each hang before a dive: " + string.Join(",", hangGlints));
            Assert(Mathf.Abs(dive.x - diveTarget) < .05f && OnSurface(w.zone, dive), "(b) dives to the player's position, standable: " + dive + " vs " + diveTarget);
            Assert(Mathf.Abs(slam.x - slamTarget) < .05f && OnSurface(w.zone, slam) && e.grounded, "(d) slams down at the player's new x, standable: " + slam + " vs " + slamTarget);
            Assert(hits.Count == 2 && hits[0].dmg == 18 && hits[1].dmg == 22 && hits[1].t - hits[0].t >= .42f, "Dive 18 then slam 22 on a player standing still: " + string.Join(",", hits));
            // 1.2 sn açık: yerde, saldırmaz
            float hp = pl.health; e.intentTime = 0; bool moved = false; float sx = e.position.x;
            Step(w, k.recovery - .05f, () => { if (Mathf.Abs(e.position.x - sx) > .01f) moved = true; });
            Assert(e.attack?.name == "triangle" && e.grounded && !moved && pl.health == hp, "After the slam he stays grounded and open for 1.2 s");
            Step(w, .1f);
            Assert(e.attack == null || e.attack.name != "triangle", "The open window ends after 1.2 s");
            // Kaçış: iki dalış için de dokunulmazlık
            w = Arena(root, 36, 40, out e); pl = w.player;
            w.StartAttack(e, "triangle"); Step(w, k.Duration, () => pl.invincible = .3f);
            Assert(Lost(pl) == 0, "Dodging both dives avoids the triangle");
            // Şok yarıçapı: çakıldığı yerden 1.5 uzaktaki oyuncu yemez (dalıştan sonra oyuncu kenara alınır)
            w = Arena(root, 36, 40, out e); pl = w.player; t0 = w.clock; bool moved2 = false;
            w.StartAttack(e, "triangle");
            Step(w, k.windup + k.active + .02f, () =>
            {
                float t = w.clock - t0 - k.windup;
                if (!moved2 && t >= GameWorld.TriEdges[4] + .01f) { moved2 = true; pl.position.x = e.diveAt.x + 1.5f; pl.view.ResetContacts(); }
                if (t < GameWorld.TriEdges[2] + .05f) pl.invincible = .3f;
            });
            Assert(Lost(pl) == 0, "The slam shock reaches 1.2, not 1.5: " + Lost(pl));
            // Çukur kenarı: dalış yeri sağlam zemine çekilir
            w = Arena(root, 14.6f, 19.5f, out e); pl = w.player;
            w.StartAttack(e, "triangle"); Vector2 land = Vector2.zero; stage = -1;
            Step(w, k.windup + k.active + .02f, () => { if (e.strike == 3 && stage != 3) land = e.position; stage = e.strike; pl.invincible = .3f; });
            Assert(OnSurface(w.zone, land) && OnSurface(w.zone, e.position) && land.x >= 14.7f - .02f, "Next to a pit, both landings are on solid ground: " + land + " / " + e.position);
        }

        // Çekme büyüsü
        static void Pull(GameRoot root)
        {
            var k = K("pull");
            var w = Arena(root, 34, 40, out var e); var pl = w.player;
            int eyes = w.effects.EyeGlows;
            w.StartAttack(e, "pull");
            Assert(w.effects.EyeGlows == eyes + 1, "His eyes burn red for the .6 s windup");
            Step(w, k.windup - .02f);
            Assert(Mathf.Abs(pl.position.x - 34) < .01f, "No pull during the windup");
            string next = null; float px = float.NaN;
            Step(w, k.active + k.recovery + .05f, () => { if (next == null && e.attack != null && e.attack.name != "pull") { next = e.attack.name; px = pl.position.x; } });
            Assert(Lost(pl) == 0 && Mathf.Abs(px - (40 - GameWorld.PullStop)) < .3f, "Pulls the player to his feet (no hit): " + px);
            Assert(next == "spin" || next == "combo", "A spin or combo follows immediately: " + next);
            // En çok 6 birim
            w = Arena(root, 31, 40, out e); pl = w.player;
            w.StartAttack(e, "pull"); Step(w, k.Duration - .01f);
            Assert(Mathf.Abs(pl.position.x - 37) < .3f, "Pulls at most 6 u (31 -> 37): " + pl.position.x);
            // Hazırlıkta kaçış: boşa çıkar, .8 sn açık, ardından saldırı yok
            w = Arena(root, 34, 40, out e); pl = w.player; float t0 = w.clock;
            w.StartAttack(e, "pull");
            Step(w, .3f); Step(w, Dt, null, () => new InputFrame { dodge = true });
            Assert(pl.state == ActionState.Dodge, "Setup: the player dodges in the windup");
            Step(w, k.windup - .3f + .05f);
            Assert(pl.pushTime <= 0 && e.attack?.name == "pull" && e.pullFailed && Mathf.Abs(e.duration - (k.windup + GameWorld.PullOpen)) < .02f, "A dodge in the windup makes the pull fail; he stays open .8 s: " + e.duration);
            string follow = null;
            Step(w, GameWorld.PullOpen + .1f, () => { if (follow == null && e.attack != null && e.attack.name != "pull") follow = e.attack.name; });
            Assert(follow == null && Lost(pl) == 0, "No follow-up after a failed pull: " + follow);
        }

        // Gök ateşi
        static void SkyFire(GameRoot root)
        {
            var k = K("skyfire");
            var w = Arena(root, 34, 44, out var e); var pl = w.player;
            var marks = new List<(float t, float x, float px)>(); var known = new HashSet<GameWorld.Projectile>();
            var impacts = new List<float>(); float t0 = w.clock; Vector2 still = e.position; bool stood = true;
            var balls = new HashSet<GameWorld.Projectile>();
            w.StartAttack(e, "skyfire");
            Step(w, 2.6f, () =>
            {
                float t = w.clock - t0;
                // Oyuncu her yarım saniyede bir başka yerde (yeniden nişan sınaması); toplar düşerken yerinde durur
                pl.position.x = t < .45f ? 34 : t < .95f ? 35.5f : 32.5f;
                if (t < 1 && (e.position - still).sqrMagnitude > 1e-6f) stood = false;
                foreach (var s in w.projectiles)
                {
                    if (s.attack != k || !known.Add(s)) continue;
                    if (s.kind == GameWorld.ShotKind.VolleyMark) marks.Add((t, s.position.x, pl.position.x));
                    if (s.kind == GameWorld.ShotKind.Fireball) balls.Add(s);
                }
                foreach (var b in balls) if (!w.projectiles.Contains(b) && !impacts.Contains(b.target.x)) impacts.Add(b.target.x);
            });
            Assert(stood, "He stands still for 1 s while casting");
            Assert(marks.Count == 3, "3 rings: " + marks.Count);
            Assert(marks.Count == 3 && Mathf.Abs(marks[1].t - marks[0].t - .5f) < .02f && Mathf.Abs(marks[2].t - marks[1].t - .5f) < .02f, "Rings .5 s apart");
            for (int i = 0; i < marks.Count; i++) Assert(Mathf.Abs(marks[i].x - marks[i].px) < .01f, "Each ring at the player's spot at that moment: " + marks[i].x + " vs " + marks[i].px);
            Assert(Mathf.Abs(marks[0].x - marks[1].x) > 1 && Mathf.Abs(marks[1].x - marks[2].x) > 1, "Re-targeted each time");
            Assert(impacts.Count == 3 && Mathf.Abs(impacts[0] - marks[0].x) < .01f && Mathf.Abs(impacts[2] - marks[2].x) < .01f, "Each ball lands on its own ring: " + string.Join(",", impacts));
            // Yerinde duran oyuncu: üçü de vurur (16 x 3); halka çarpıştan .7 sn önce
            w = Arena(root, 34, 44, out e); pl = w.player; t0 = w.clock; float ringAt = float.NaN, hitAt = float.NaN;
            w.StartAttack(e, "skyfire");
            Step(w, 2.6f, () =>
            {
                float t = w.clock - t0; pl.position.x = 34; pl.velocity.x = 0;
                if (float.IsNaN(ringAt) && w.projectiles.Exists(s => s.attack == k && s.kind == GameWorld.ShotKind.VolleyMark)) ringAt = t;
                if (float.IsNaN(hitAt) && pl.health < pl.maxHealth) hitAt = t;
            });
            Assert(Lost(pl) == 48, "A player standing still takes all three, 16 each: " + Lost(pl));
            Assert(Mathf.Abs(hitAt - ringAt - GameWorld.SkyFireWarn) < .03f, "The ring shows .7 s before impact: " + (hitAt - ringAt));
            // Durmadan yürüyen oyuncu hiçbirini yemez
            w = Arena(root, 31, 44, out e); pl = w.player;
            w.StartAttack(e, "skyfire");
            Step(w, 2.3f, null, () => new InputFrame { move = 1 });
            Assert(Lost(pl) == 0, "A player who keeps moving takes no fireball: " + Lost(pl));
            // Ölürse sıradaki toplar çağrılmaz
            w = Arena(root, 34, 44, out e); pl = w.player;
            w.StartAttack(e, "skyfire"); Step(w, k.windup + .1f); w.Damage(e, 5000, 1, true, true);
            Step(w, 1.5f);
            Assert(w.projectiles.FindAll(s => s.kind == GameWorld.ShotKind.VolleyMark).Count == 0 && Lost(pl) <= 16, "Once he dies no new balls are called");
        }

        // Taht salonu: can çubuğu, bütün salonda uyanma, kaya sekmesi, salonda kalan hareketler
        // Üçgenin ortasında (havada asılıyken) ölürse: yay kesilir, yerçekimiyle salonun zeminine iner, ölü kalır ve final yine tetiklenir
        static void DeathMidTriangle(GameRoot root)
        {
            var w = Hall(root, out var room, out var kd, out var pl);
            float floorY = kd.position.y; pl.position = new Vector2(kd.position.x - 6, floorY); pl.view.ResetContacts();
            Assert(w.StartAttack(kd, "triangle"), "Setup: the triangle starts");
            for (int i = 0; i < 600 && !(kd.strike == 1 && kd.position.y > floorY + 2); i++) Step(w, Dt, () => pl.invincible = 99);
            Assert(kd.strike == 1 && kd.position.y > floorY + 2, "Setup: Kara Diş hangs in the air at the first corner: " + kd.strike + " y " + kd.position.y);
            w.Damage(kd, 5000, 1, true, true, pl);
            Assert(kd.Dead, "Setup: he died in the air");
            Step(w, 1.5f, () => pl.invincible = 99);
            Assert(kd.Dead && Mathf.Abs(kd.position.y - floorY) < .05f && !InWall(w.zone, kd.position), "He falls to the hall floor and lies there: y " + kd.position.y + " floor " + floorY);
            Step(w, GameWorld.FinaleDelay + .2f, () => pl.invincible = 99);
            Assert(w.transitionRequested, "The finale still fires after dying mid-triangle");
            root.roomProgress = new RoomProgress(); root.LoadZone(0, true);
        }

        static void ThroneHall(GameRoot root)
        {
            var w = Hall(root, out var room, out var kd, out var pl);
            Assert(kd != null && kd.boss && w.Sealed && w.BarTarget == kd, "Kara Diş keeps the sealed throne hall and owns the bar");
            root.hud.Tick(.1f);
            bool shown = false;
            foreach (var t in root.hud.root.GetComponentsInChildren<Text>(true)) if (t.text == "Oymak Beyi Kara Diş") shown = true;
            Assert(shown, "His bar shows \"Oymak Beyi Kara Diş\"");

            // Kaya sekmesi: yakındaki kayaya çıkar, oradan üçgen; iniş yeri salonun zemini
            Surface rock = default; bool found = false;
            foreach (var s in w.zone.surfaces) if (s.oneWay && s.doubleJump && kd.position.x > s.left - 7 && kd.position.x < s.right + 7) { rock = s; found = true; }
            Assert(found, "Setup: a jump rock near him");
            pl.position = new Vector2(kd.position.x - 8, kd.position.y); pl.view.ResetContacts();
            Assert(w.StartAttack(kd, "rockleap"), "Rock leap starts");
            bool onRock = false, tri = false; Vector2 end = Vector2.zero; int stage = -1;
            Step(w, 4.5f, () =>
            {
                pl.invincible = 99;
                if (kd.grounded && Mathf.Abs(kd.position.y - rock.y) < .02f && kd.position.x >= rock.left && kd.position.x <= rock.right) onRock = true;
                if (kd.attack?.name == "triangle") tri = true;
                if (kd.attack?.name == "triangle" && kd.strike == 3 && stage != 3) end = kd.position;
                stage = kd.strike;
            });
            Assert(onRock && tri, "He leaps onto the rock, then does the triangle from there: " + onRock + " / " + tri);
            Assert(OnSurface(w.zone, end) && OnSurface(w.zone, kd.position) && !InWall(w.zone, kd.position), "From the rock he dives onto the hall floor: " + end + " / " + kd.position);

            // X atılışı duvarın önünde durur
            w = Hall(root, out room, out kd, out pl);
            float wall = room.bounds.xMax - RoomMap.WallInset;
            kd.position.x = wall - 3.6f; pl.position.x = wall - 2.3f; kd.face = 1; pl.view.ResetContacts(); kd.view.ResetContacts();
            w.StartAttack(kd, "xdash"); Step(w, 1.4f, () => pl.invincible = 99);
            Assert(kd.position.x > pl.position.x + .8f && kd.position.x <= wall - .25f + .01f && OnSurface(w.zone, kd.position) && !InWall(w.zone, kd.position), "Near the wall the X dash still ends behind the player, outside the wall: " + kd.position.x + " wall " + wall);
            // Geri ışınlanma duvara girmez
            w = Hall(root, out room, out kd, out pl);
            float left = room.bounds.xMin + RoomMap.WallInset;
            kd.position.x = left + 1.5f; pl.position.x = left + 2.5f; pl.view.ResetContacts(); kd.view.ResetContacts();
            w.StartAttack(kd, "blink"); Step(w, .2f);
            Assert(!InWall(w.zone, kd.position) && OnSurface(w.zone, kd.position), "Blinking toward the wall stays outside it: " + kd.position);

            // Bütün salonda uyanır ve yapay zekâyla 25 sn dövüşür: salondan, zeminden ve duvarlardan taşmaz
            w = Hall(root, out room, out kd, out pl);
            pl.position = new Vector2(room.bounds.xMin + 6, kd.position.y); pl.view.ResetContacts(); kd.intentTime = 0;
            float floorY = kd.position.y, minY = floorY; var used = new HashSet<string>(); bool woke = false; float startX = kd.position.x; bool inWall = false;
            Step(w, 25f, () =>
            {
                pl.invincible = 99; pl.health = pl.maxHealth;
                if (Mathf.Abs(kd.position.x - startX) > 1) woke = true;
                if (kd.attack != null) used.Add(kd.attack.name);
                minY = Mathf.Min(minY, kd.position.y);
                if (InWall(w.zone, kd.position)) inWall = true;
                // Oyuncu salonda gezinir ki farklı mesafeler denensin
                pl.position.x = room.bounds.center.x + Mathf.Sin(w.clock * .7f) * 20; pl.view.ResetContacts();
            });
            Assert(woke && used.Count >= 4, "He wakes across the 2x1 hall and fights with many moves: " + string.Join(",", used));
            Assert(minY > floorY - .05f && !inWall && !kd.Dead, "He never falls below the hall floor or into a wall (lowest y " + minY + ")");
            root.roomProgress = new RoomProgress(); root.LoadZone(0, true);
        }

        // ---------- İkinci evre (spec §5.4, plan Görev 9) ----------
        public static void VerifyPhase2(GameRoot root)
        {
            Phase2Values();
            Roar(root);
            Storm(root);
            DoubleTriangle(root);
            FiveFireballs(root);
            PullThenCombo(root);
            Blink2(root);
            Breathing(root);
            root.LoadZone(0, true);
            Debug.Log("KARAMANI_GOBLIN_KARADIS_P2_PASS · at 50% he kneels and roars 1 s (untouchable, tattoo flare), banner \"OYMAK BEYİ KARA DİŞ · İKİNCİ EVRE\"; storm (phase 2 only): 6 hits at 0 / .5 / .95 / 1.37 / 1.79 / 2.21, 10 each, the 6th red 22 through a block after a red glint .3 s before, parried white hits do not stop him; triangle twice back to back (dives 18 / 22 / 18 / 22, 5 red glints), then grounded and open 1.2 s; skyfire 5 balls .5 s apart (still player 80); pull always chains the combo; blink cooldown 2 (others x .6); breathing: after every 4-5 chosen attacks (seeded, same on a rerun) he rests 1.5 s in place without attacking");
        }

        // Deneme alanı, ikinci evrede (kükremesiz, nefeslenme sayacı kapalı)
        static GameWorld Arena2(GameRoot root, float playerX, float kx, out Actor e)
        {
            var w = Arena(root, playerX, kx, out e); e.phase = 2;
            return w;
        }

        static void Phase2Values()
        {
            var p = EnemyProfile.For(EnemyRole.KaraDis);
            Assert(p.phaseShift == "roar" && p.phaseAt == .5f, "Phase shift: roar at 50%");
            var roar = K("roar");
            Assert(roar.kind == AttackKind.Rage && Mathf.Approximately(roar.Duration, 1) && roar.reach == 0, "roar: 1 s, never chosen");
            var s = K("storm");
            Assert(s.phase == 2 && !s.red && s.lastRed && s.damage == 10 && s.damage2 == 22 && s.hits == 6 && s.hitTimes.Length == 6, "storm: phase 2, 6 white hits of 10, the last red 22");
            float[] want = { 0, .5f, .95f, 1.37f, 1.79f, 2.21f };
            for (int i = 0; i < 6; i++) Assert(Mathf.Approximately(s.hitTimes[i], want[i]), "storm hit " + i + " at " + want[i]);
            for (int i = 1; i < 6; i++) Assert(s.hitTimes[i] - s.hitTimes[i - 1] >= .42f - 1e-4f && s.hitTimes[i] - s.hitTimes[i - 1] <= s.hitTimes[Mathf.Max(1, i - 1)] - s.hitTimes[Mathf.Max(0, i - 2)] + 1e-4f, "storm hits accelerate and stay >= .42 s apart");
            Assert(s.active >= s.hitTimes[5] + .12f - 1e-4f, "storm active covers the last strike window");
            var rest = K("rest");
            Assert(rest.kind == AttackKind.Rest && rest.phase == 2 && Mathf.Approximately(rest.Duration, 1.5f) && rest.reach == 0, "rest: phase 2, 1.5 s, never chosen by range");
            Assert(K("blink").phase2Cooldown == 2 && K("skyfire").phase2Hits == 5, "phase 2: blink every 2 s, 5 fireballs");
            Assert(GameWorld.TriRounds2 == 2 && GameWorld.RestEvery == 4, "phase 2: two triangle rounds, rest after 4-5 attacks");
        }

        // Evre geçişi: %50'de diz çöküp kükrer (1 sn, dokunulmaz), duyuru; sonra yeniden dövüşür
        static void Roar(GameRoot root)
        {
            var w = Hall(root, out _, out var e, out _);
            w.Damage(e, e.maxHealth * .5f + 1, 1, false, false, w.player);
            Assert(e.phase == 1, "Setup: still phase 1 until his next tick");
            Step(w, Dt);
            Assert(e.phase == 2 && e.attack?.name == "roar" && e.invincible >= 1 - .02f, "At 50% he roars, untouchable: " + e.attack?.name + " / " + e.invincible);
            Assert(w.notification == "OYMAK BEYİ KARA DİŞ · İKİNCİ EVRE", "Phase banner: " + w.notification);
            Assert(e.restCount == 0 && (e.restAfter == 4 || e.restAfter == 5), "The roar starts the breathing count (4-5): " + e.restAfter);
            float hp = e.health; w.Damage(e, 30, 1, false, false, w.player);
            Assert(e.health == hp, "No damage while he roars");
            Vector2 at = e.position;
            Step(w, .95f);
            Assert(e.attack?.name == "roar" && (e.position - at).sqrMagnitude < 1e-4f, "He stays down roaring for 1 s");
            Step(w, .1f);
            Assert(e.attack?.name != "roar", "The roar ends after 1 s");
        }

        // Pala fırtınası: yalnız ikinci evrede; 6 vuruş, giderek hızlanır, sonuncusu kırmızı 22
        static void Storm(GameRoot root)
        {
            var k = K("storm");
            var w = Arena(root, 36, 37.6f, out var e);
            Assert(!w.StartAttack(e, "storm"), "No storm in phase 1");
            w = Arena2(root, 36, 37.6f, out e); var pl = w.player;
            float t0 = w.clock, last = pl.health; var hits = new List<(float t, float dmg)>();
            Assert(w.StartAttack(e, "storm"), "Storm starts in phase 2");
            Step(w, k.Duration + .1f, () =>
            {
                if (pl.health < last) hits.Add((w.clock - t0 - k.windup, last - pl.health)); last = pl.health;
                pl.position.x = 36; pl.velocity.x = 0;
            });
            Assert(hits.Count == 6, "6 storm hits: " + hits.Count);
            for (int i = 0; i < 6; i++)
            {
                Assert(hits[i].dmg == (i < 5 ? 10 : 22), "Storm hit " + i + " deals " + (i < 5 ? 10 : 22) + ": " + hits[i].dmg);
                Assert(Mathf.Abs(hits[i].t - hits[0].t - k.hitTimes[i]) < .03f, "Storm hit " + i + " at " + k.hitTimes[i] + ": " + (hits[i].t - hits[0].t));
            }
            // Savuşturma ve blok: ak vuruşlar savuşturulur (onu durdurmaz), kırmızı son vuruş blokla durmaz; ondan .3 sn önce kızıl parıltı
            w = Arena2(root, 36, 37.6f, out e); pl = w.player; t0 = w.clock;
            int red0 = w.effects.RedGlints; float redAt = float.NaN; bool stopped = false;
            w.StartAttack(e, "storm");
            Step(w, k.Duration + .1f, () =>
            {
                float t = w.clock - t0 - k.windup;
                if (float.IsNaN(redAt) && w.effects.RedGlints > red0) redAt = t;
                if (t < k.hitTimes[5] && e.attack?.name != "storm") stopped = true;
                pl.position.x = 36; pl.velocity.x = 0;
            }, () =>
            {
                float t = w.clock - t0 - k.windup;
                foreach (float h in k.hitTimes) if (t >= h - .07f && t < h + .08f) return new InputFrame { block = true };
                return new InputFrame();
            });
            Assert(!stopped, "Parried white storm hits do not stop him");
            Assert(Lost(pl) == 22, "Five white hits parried, the red last hit lands through the guard for 22: " + Lost(pl));
            Assert(w.effects.RedGlints == red0 + 1 && Mathf.Abs(redAt - (k.hitTimes[5] - GameWorld.StormWarn)) < .03f, "One red glint .3 s before the last hit: " + redAt);
            // Sürekli blok: ak vuruşlar bloklanır, kırmızı geçer
            w = Arena2(root, 36, 37.6f, out e); pl = w.player;
            w.StartAttack(e, "storm");
            Step(w, k.Duration + .1f, () => { pl.position.x = 36; pl.velocity.x = 0; }, () => new InputFrame { block = true });
            Assert(Lost(pl) == 22, "Holding block stops the white hits, not the red one: " + Lost(pl));
            // Kaçışla kırmızı son vuruştan kurtulur
            w = Arena2(root, 36, 37.6f, out e); pl = w.player; t0 = w.clock;
            w.StartAttack(e, "storm");
            Step(w, k.Duration + .1f, () =>
            {
                pl.position.x = 36; pl.velocity.x = 0;
                float t = w.clock - t0 - k.windup;
                if (t > k.hitTimes[5] - .1f && t < k.hitTimes[5] + .2f) pl.invincible = .2f;
            });
            Assert(Lost(pl) == 50, "Dodging the last hit avoids the 22 (5 x 10 taken): " + Lost(pl));
        }

        // İkinci evrede üçgen iki tur arka arkaya, sonra 1.2 sn yerde açık
        static void DoubleTriangle(GameRoot root)
        {
            var k = K("triangle");
            var w = Arena2(root, 36, 40, out var e); var pl = w.player;
            int red0 = w.effects.RedGlints; float t0 = w.clock, last = pl.health;
            var hits = new List<(float t, float dmg)>(); var landings = new List<Vector2>(); int stage = -1;
            w.StartAttack(e, "triangle");
            Assert(Mathf.Abs(e.duration - (k.windup + 2 * GameWorld.TriEdges[5] + k.recovery)) < .01f, "Two rounds then the 1.2 s window: " + e.duration);
            Step(w, k.windup + 2 * GameWorld.TriEdges[5] + .02f, () =>
            {
                if (pl.health < last) hits.Add((w.clock - t0 - k.windup, last - pl.health)); last = pl.health;
                if ((e.strike == 3 && stage != 3) || (e.strike == 6 && stage != 6) || (e.strike == -1 && stage == 5)) landings.Add(e.position);
                stage = e.strike;
            });
            Assert(hits.Count == 4 && hits[0].dmg == 18 && hits[1].dmg == 22 && hits[2].dmg == 18 && hits[3].dmg == 22, "Dive 18, slam 22, then again: " + string.Join(",", hits));
            for (int i = 1; i < hits.Count; i++) Assert(hits[i].t - hits[i - 1].t >= .42f, "Triangle hits at least .42 s apart");
            Assert(hits[2].t > GameWorld.TriEdges[5], "The second round comes after the first slam");
            Assert(w.effects.RedGlints - red0 == 5, "Red glints: windup + two hangs per round = 5: " + (w.effects.RedGlints - red0));
            foreach (var p in landings) Assert(OnSurface(w.zone, p), "Every landing standable: " + p);
            Assert(e.triRound == 1 && e.grounded && OnSurface(w.zone, e.position), "After two rounds he is on the ground: " + e.position);
            float hp = pl.health, sx = e.position.x; bool moved = false; e.intentTime = 0;
            Step(w, k.recovery - .05f, () => { if (Mathf.Abs(e.position.x - sx) > .01f) moved = true; });
            Assert(e.attack?.name == "triangle" && !moved && pl.health == hp, "Open on the ground for 1.2 s after the second slam");
            Step(w, .1f);
            Assert(e.attack == null || e.attack.name != "triangle", "The window ends after 1.2 s");
        }

        // Gök ateşi ikinci evrede 5 top
        static void FiveFireballs(GameRoot root)
        {
            var k = K("skyfire");
            var w = Arena2(root, 34, 44, out var e); var pl = w.player;
            var known = new HashSet<GameWorld.Projectile>(); var marks = new List<float>(); float t0 = w.clock;
            w.StartAttack(e, "skyfire");
            Step(w, 3.4f, () =>
            {
                pl.position.x = 34; pl.velocity.x = 0;
                foreach (var s in w.projectiles) if (s.attack == k && s.kind == GameWorld.ShotKind.VolleyMark && known.Add(s)) marks.Add(w.clock - t0);
            });
            Assert(marks.Count == 5, "5 rings in phase 2: " + marks.Count);
            for (int i = 1; i < marks.Count; i++) Assert(Mathf.Abs(marks[i] - marks[i - 1] - GameWorld.SkyFireGap) < .02f, "Rings .5 s apart");
            Assert(Lost(pl) == 80, "A player standing still takes all five, 16 each: " + Lost(pl));
        }

        // Çekmeden sonra her zaman kombo
        static void PullThenCombo(GameRoot root)
        {
            var k = K("pull");
            var w = Arena2(root, 34, 40, out var e); var pl = w.player;
            var follow = new List<string>();
            for (int i = 0; i < 6; i++)
            {
                e.Enter(ActionState.Idle); e.attackReady.Clear(); e.position = new Vector2(40, w.zone.floor); e.face = -1; e.view.ResetContacts();
                pl.position = new Vector2(34, w.zone.floor); pl.velocity = Vector2.zero; pl.Enter(ActionState.Idle); pl.view.ResetContacts();
                w.StartAttack(e, "pull"); string next = null;
                Step(w, k.Duration + .05f, () => { if (next == null && e.attack != null && e.attack.name != "pull") next = e.attack.name; pl.invincible = 0; });
                follow.Add(next);
                Step(w, 2.5f, () => pl.invincible = 99);
            }
            Assert(follow.TrueForAll(n => n == "combo"), "In phase 2 the pull is always followed by the combo: " + string.Join(",", follow));
        }

        // Geri ışınlanma ikinci evrede 2 sn'de bir; diğerleri genel kural (x .6)
        static void Blink2(GameRoot root)
        {
            var w = Arena2(root, 39.3f, 40, out var e);
            float begun = w.clock; w.StartAttack(e, "blink");
            Assert(Mathf.Abs(e.attackReady["blink"] - begun - 2) < .02f, "Phase 2 blink cooldown 2 s: " + (e.attackReady["blink"] - begun));
            w = Arena2(root, 36, 38.6f, out e); begun = w.clock; w.StartAttack(e, "xdash");
            Assert(Mathf.Abs(e.attackReady["xdash"] - begun - K("xdash").cooldown * .6f) < .02f, "Other attacks keep the phase-2 x .6");
        }

        // Nefeslenme: kükremeden sonra her 4-5 seçilmiş saldırıda bir 1.5 sn yerinde soluklanır; aynı tohumla aynı sıra
        static string BreathingRun(GameRoot root)
        {
            var w = Hall(root, out var room, out var e, out var pl);
            w.Damage(e, e.maxHealth * .5f + 1, 1, false, false, w.player);
            Step(w, Dt);
            Assert(e.attack?.name == "roar", "Setup: phase 2 begins with the roar");
            e.intentTime = 0;
            var gaps = new List<int>(); int since = 0; EnemyAttack seen = null; float seenTime = 0;
            float restFrom = float.NaN; Vector2 restAt = Vector2.zero; bool restMoved = false, restStruck = false;
            var restLengths = new List<float>(); var names = new List<string>();
            Step(w, 60f, () =>
            {
                pl.invincible = 99; pl.health = pl.maxHealth;
                pl.position.x = room.bounds.xMin + 44 + Mathf.Sin(w.clock * .6f) * 8; pl.view.ResetContacts();
                var k = e.attack;
                if (k != null && (k != seen || e.stateTime < seenTime))
                {
                    if (!float.IsNaN(restFrom) && seen?.kind == AttackKind.Rest) { restLengths.Add(w.clock - restFrom); restFrom = float.NaN; }
                    if (k.kind == AttackKind.Rest) { gaps.Add(since); since = 0; restFrom = w.clock; restAt = e.position; }
                    // Zincirlenen devam (çekme -> kombo, kaya sekmesi -> üçgen) aynı karede başlar ve ayrı sayılmaz
                    else if (k.name != "roar" && k.kind != AttackKind.Blink && !(seen != null && (seen.name == "pull" && k.name == "combo" || seen.name == "rockleap" && k.name == "triangle"))) since++;
                    names.Add(k.name);
                }
                else if (k == null && seen?.kind == AttackKind.Rest && !float.IsNaN(restFrom)) { restLengths.Add(w.clock - restFrom); restFrom = float.NaN; }
                if (k?.kind == AttackKind.Rest)
                {
                    if ((e.position - restAt).sqrMagnitude > 1e-4f) restMoved = true;
                    if (e.strike != -1 || e.attackConnected) restStruck = true;
                }
                seen = k; seenTime = e.stateTime;
            });
            Assert(gaps.Count >= 2, "He rests several times in 60 s: " + gaps.Count + " (" + string.Join(",", names) + ")");
            foreach (int g in gaps) Assert(g == 4 || g == 5, "Each rest comes after 4-5 attacks: " + string.Join(",", gaps) + " (" + string.Join(",", names) + ")");
            Assert(restLengths.Count >= 2, "Setup: rests observed to the end");
            foreach (float l in restLengths) Assert(Mathf.Abs(l - 1.5f) < .03f, "Each rest lasts 1.5 s: " + string.Join(",", restLengths));
            Assert(!restMoved && !restStruck, "Resting he stays in place and does not attack");
            Assert(!e.Dead && e.phase == 2, "Setup: he stays alive in phase 2");
            // Yalnız 4/5 sayaçları aynı olabilir; tam saldırı dizisi de aynı tohumla aynı olmalı.
            return string.Join(",", names) + " | " + string.Join(",", gaps);
        }

        static void Breathing(GameRoot root)
        {
            var first = BreathingRun(root);
            var again = BreathingRun(root);
            Assert(first == again, "The full attack sequence and rest rhythm are deterministic per seed: " + first + " vs " + again);
        }

        static GameWorld Hall(GameRoot root, out Room room, out Actor kd, out Actor pl)
        {
            root.roomMapOverride = null; root.roomProgress = new RoomProgress(); root.LoadZone(6, true); var w = root.world;
            room = w.zone.rooms.Find("r2_taht");
            var spawn = room.spawns[0].position;
            w.MoveToRoom("r2_taht", new Vector2(spawn.x - 10, spawn.y));
            kd = w.enemies.Find(a => a.role == EnemyRole.KaraDis); pl = w.player; pl.maxHealth = pl.health = 9999;
            kd.intentTime = 99;
            return w;
        }
    }
}
