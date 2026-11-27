using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KaramaniReborn.Editor
{
    // 2. kısım temelinin (Docs/plans/2026-10-12-goblin-part2-plan.md, Görev 1) otomatik denetimi:
    // roller, 4-6. bölgeler, kapı bekçileri, ilerleme, pusu noktaları ve saldırı sırası
    static class GoblinTests
    {
        public static void Verify(GameRoot root)
        {
            Roles(root);
            Zones(root);
            Gates(root);
            Perches(root);
            AttackerCaps(root);
            Debug.Log("KARAMANI_GOBLIN_FOUNDATION_PASS · nine goblin roles with placeholder profiles, zones 4-6 (Yağma Yolu first wave, Sisli Koru with 2 bait + 3 perched Pusucu, the cave room map; titles, art, colours, pits <= 2.8), open gate in Sisli Koru, wave-shut gate in Yağma Yolu, perches over ground, goblin cap 3 / human cap 2 (progression, cards and the cave: see the structure marker)");
            RegularsA(root);
            RegularsB(root);
        }

        static void Assert(bool ok, string message) => EnemyTests.Assert(ok, message);
        static void Run(GameWorld w, float seconds, System.Func<int, InputFrame> input = null) => EnemyTests.Run(w, seconds, input);

        // Deneme alanı: verilen bölüm (Sisli Koru = Forest), bölümün kendi düşmanları x 58'e alınır, oyuncu x 4'te sağa bakar,
        // denenen düşman oyuncunun gap birim önüne konur. intentTime = 99: kendiliğinden saldırmaz.
        // Deneme alanı olan orman bölümü (Görev 5'ten beri Sisli Koru = 5; eski 4. bölümün yer ve pusu noktaları)
        const int Forest = 5;

        static GameWorld GoblinArena(GameRoot root, int zone, EnemyRole role, float gap, out Actor e)
        {
            root.LoadZone(zone, true); var w = root.world;
            foreach (var other in w.enemies) { other.position.x = 58; other.bait = false; }
            w.player.position = new Vector2(4, w.zone.floor); w.player.face = 1; w.player.view.ResetContacts();
            e = w.Spawn(4 + gap, w.zone.floor, role); e.face = gap > 0 ? -1 : 1; e.intentTime = 99; e.view.ResetContacts();
            return w;
        }

        static int Count(GameWorld w, EnemyRole role) => w.enemies.FindAll(a => a.role == role).Count;

        static readonly EnemyRole[] GoblinRoles =
        {
            EnemyRole.Bicakci, EnemyRole.ZehirliOkcu, EnemyRole.Pusucu, EnemyRole.GoblinKalkanli, EnemyRole.Comlekci,
            EnemyRole.Kaba, EnemyRole.Kircil, EnemyRole.Catal, EnemyRole.KaraDis
        };

        // Dokuz rol: başlık, can, boy, çizim sayfası, goblin bayrağı, temel saldırı; 1. kısım rolleri goblin değil
        static void Roles(GameRoot root)
        {
            var expected = new (EnemyRole role, string title, float health, float size, string sheet)[]
            {
                (EnemyRole.Bicakci, "Bıçakçı", 30, .68f, "duelist"), (EnemyRole.ZehirliOkcu, "Zehirli Okçu", 30, .68f, "archer"),
                (EnemyRole.Pusucu, "Pusucu", 40, .68f, "duelist"), (EnemyRole.GoblinKalkanli, "Kalkanlı Mızrakçı", 70, .68f, "shield"),
                (EnemyRole.Comlekci, "Ateş Çömlekçisi", 35, .68f, "duelist"), (EnemyRole.Kaba, "Kaba", 130, 1f, "captain"),
                (EnemyRole.Kircil, "Kan Şamanı Kırçıl", 200, .9f, "captain"), (EnemyRole.Catal, "Domuz Binicisi Çatal", 180, 1.15f, "captain"),
                (EnemyRole.KaraDis, "Oymak Beyi Kara Diş", 420, 1.1f, "captain"),
            };
            Assert(expected.Length == GoblinRoles.Length, "Setup: nine goblin roles");
            foreach (var x in expected)
            {
                var p = EnemyProfile.For(x.role);
                Assert(p.goblin && p.title == x.title && p.health == x.health && Mathf.Approximately(p.size, x.size) && p.sheet == x.sheet, x.role + " profile " + p.title + "/" + p.health + "/" + p.size + "/" + p.sheet);
                Assert(p.attacks.Length > 0, x.role + " has no attack");
                foreach (var k in p.attacks) Assert(!string.IsNullOrEmpty(k.clip) && k.Duration > 0, x.role + "." + k.name + " has no clip or duration");
                GoblinArena(root, Forest, x.role, 3, out var e);
                Assert(e.maxHealth == x.health && Mathf.Approximately(e.size, x.size) && e.view.variant == x.sheet, x.role + " spawned with " + e.maxHealth + "/" + e.size + "/" + e.view.variant);
                Assert(e.perch == -1, x.role + " must start unbound to a perch");
            }
            Assert(EnemyProfile.For(EnemyRole.Kaba).bulk == 2f && EnemyProfile.For(EnemyRole.Kaba).poise, "Kaba must be 1.0 tall with bulk 2");
            Assert(EnemyProfile.For(EnemyRole.Kircil).halfBoss && EnemyProfile.For(EnemyRole.Catal).halfBoss, "Kırçıl and Çatal are half-bosses");
            foreach (var role in new[] { EnemyRole.Nefer, EnemyRole.Spearman, EnemyRole.Halberdier, EnemyRole.Musketeer, EnemyRole.Archer, EnemyRole.Sorcerer, EnemyRole.Captain,
                         EnemyRole.Arslan, EnemyRole.KorDemir, EnemyRole.Kurtbas, EnemyRole.KaraMurad })
                Assert(!EnemyProfile.For(role).goblin, role + " must not be a goblin");

            // Her yer tutucu yakın dövüş saldırısı: hazırlık bitmeden vurmaz, etkin pencerede hasar x vuruş kadar iner
            int melee = 0;
            foreach (var role in GoblinRoles)
                foreach (var k in EnemyProfile.For(role).attacks)
                {
                    if (k.kind is not (AttackKind.Melee or AttackKind.Slam)) continue;
                    float gap = Mathf.Max(.4f, Mathf.Min(k.reach - .1f, k.reach * .9f));
                    var w = GoblinArena(root, Forest, role, gap, out var e); var pl = w.player;
                    if (k.phase == 2) e.phase = 2;   // yaya evre saldırıları (Çatal'ın mızrak kombosu) yalnız ikinci evrede açılır
                    Assert(w.StartAttack(e, k.name), role + "." + k.name + " did not start");
                    Run(w, k.windup - .02f);
                    Assert(pl.health == pl.maxHealth, role + "." + k.name + " hit before its wind-up ended, health " + pl.health);
                    Run(w, k.Duration);
                    // Alev bırakan vuruşta (Çömlekçi'nin çömleği) içinde kalan oyuncu bir yanık daha alabilir
                    // Son vuruşu kırmızı olan saldırıda (Kara Diş'in pala fırtınası) son vuruş damage2
                    float lost = pl.maxHealth - pl.health, want = k.lastRed ? k.damage * (k.hits - 1) + k.damage2 : k.damage * k.hits;
                    Assert(lost == want || k.patchLife > 0 && lost == want + k.patchDamage, role + "." + k.name + " should deal " + k.damage + " x " + k.hits + " at gap " + gap + ", health " + pl.health);
                    melee++;
                }
            Assert(melee >= GoblinRoles.Length - 1, "Every goblin role needs a basic melee attack, found " + melee);
        }

        static bool Differs(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) > .05f;

        static string SurfaceKey(ZoneDefinition z)
        {
            var parts = new List<string>();
            foreach (var s in z.surfaces) parts.Add(s.left + "," + s.right + "," + s.y + "," + s.oneWay);
            return string.Join(";", parts);
        }

        // Zemin parçaları arasındaki boşluklar (pit) en çok 2.8; zemin bandı bölüm 0-3 ile aynı
        static void GroundBand(ZoneDefinition z, int pieces)
        {
            var ground = new List<Surface>();
            foreach (var s in z.surfaces) if (!s.oneWay) ground.Add(s);
            ground.Sort((a, b) => a.left.CompareTo(b.left));
            Assert(ground.Count >= pieces, "Zone " + z.index + " needs at least " + pieces + " ground pieces");
            Assert(ground[0].left <= -8f && ground[^1].right >= 61f, "Zone " + z.index + " ground must span -8..61");
            foreach (var s in ground) Assert(s.y == -2.25f && Mathf.Approximately(s.thickness, 3.4f), "Zone " + z.index + " ground band y/thickness " + s.y + "/" + s.thickness);
            for (int i = 0; i + 1 < ground.Count; i++)
            {
                float pit = ground[i + 1].left - ground[i].right;
                Assert(pit > 0 && pit <= 2.8f + 1e-4f, "Zone " + z.index + " pit " + i + " is " + pit + " wide (max 2.8)");
            }
            Assert(z.length == 57 && z.floor == -2.25f, "Zone " + z.index + " length/floor " + z.length + "/" + z.floor);
        }

        static bool OnSurface(ZoneDefinition z, Vector2 p)
        {
            foreach (var s in z.surfaces) if (p.x >= s.left + .3f && p.x <= s.right - .3f && Mathf.Abs(s.y - p.y) < .02f) return true;
            return false;
        }

        // Bölge 4-6 (spec §8.1, Görev 5): ad, alt ad, boss adı, dizilim, yer, renkler, sanat eşlemesi, pusucu bağları.
        // 4 Yağma Yolu (açık alan, 1. dalga), 5 Sisli Koru (yem Bıçakçılar, üç dal), 6 mağara (oda haritası; StructureTests)
        static void Zones(GameRoot root)
        {
            Assert(ZoneDefinition.Count == 7, "Seven zones, found " + ZoneDefinition.Count);
            bool threw = false; try { ZoneDefinition.Create(7); } catch (System.ArgumentOutOfRangeException) { threw = true; }
            Assert(threw, "Zone 7 must not exist");
            string[] titles = { "YAĞMA YOLU", "SİSLİ KORU", "ÇATLAK KAYA MAĞARALARI" };
            string[] subtitles = { "Sınırda kervan yolu", "Mağaraya kovalama", "Oymağın inleri" };
            string[] bossNames = { "", "", "Oymak Beyi Kara Diş" };
            int[] artIndex = { 1, 2, 3 };
            int[] perchCount = { 0, 3, 0 };
            int[] total = { 4, 10, -1 };
            var seen = new HashSet<string>(); var ambient = new List<Color>(); var fog = new List<Color>(); var accent = new List<Color>();
            for (int z = 0; z < 4; z++)
            {
                var d = ZoneDefinition.Create(z);
                seen.Add(SurfaceKey(d)); ambient.Add(d.ambient); fog.Add(d.fog); accent.Add(d.accent);
                Assert(d.perches.Length == 0 && d.artIndex == z && d.banner == "" && d.rooms == null, "Part-1 zone " + z + " must have no perches, own art, no banner, no rooms");
            }
            for (int i = 0; i < 3; i++)
            {
                int zone = 4 + i;
                root.LoadZone(zone, true); var w = root.world; var d = w.zone;
                Assert(d.index == zone && d.title == titles[i] && d.subtitle == subtitles[i] && d.bossName == bossNames[i], "Zone " + zone + " names " + d.title + " / " + d.subtitle + " / " + d.bossName);
                Assert(d.artIndex == artIndex[i] && ZoneDefinition.ArtIndexFor(zone) == artIndex[i], "Zone " + zone + " placeholder painting " + d.artIndex);
                foreach (var c in ambient) Assert(Differs(c, d.ambient), "Zone " + zone + " ambient is too close to another zone");
                foreach (var c in fog) Assert(Differs(c, d.fog), "Zone " + zone + " fog is too close to another zone");
                foreach (var c in accent) Assert(Differs(c, d.accent), "Zone " + zone + " accent is too close to another zone");
                ambient.Add(d.ambient); fog.Add(d.fog); accent.Add(d.accent);
                Assert(GameWorld.ZoneBosses[zone] == (zone == 6 ? EnemyRole.KaraDis : (EnemyRole?)null), "Zone " + zone + " gate keeper " + GameWorld.ZoneBosses[zone]);
                if (zone == 6) { Assert(d.rooms != null && w.room != null && w.room.id == d.rooms.start, "Zone 6 is the cave room map, starting in its first room"); continue; }
                Assert(d.rooms == null, "Zone " + zone + " is linear");
                Assert(w.enemies.Count == total[i], "Zone " + zone + " enemy count " + w.enemies.Count);
                Assert(root.hud.EnemyMarkers == w.enemies.Count, "Zone " + zone + " minimap shows " + root.hud.EnemyMarkers + " of " + w.enemies.Count);
                GroundBand(d, zone == 4 ? 1 : 3);
                Assert(seen.Add(SurfaceKey(d)), "Zone " + zone + " reuses another zone's surfaces");
                Assert(d.perches.Length == perchCount[i], "Zone " + zone + " perches " + d.perches.Length);
                Assert(w.enemies.FindAll(a => a.boss).Count == 0, "Zone " + zone + " has no gate keeper");
                if (zone == 4)
                    Assert(Count(w, EnemyRole.Bicakci) == 3 && Count(w, EnemyRole.ZehirliOkcu) == 1 && w.waveMembers.Count == 4 && w.wave == 0, "Zone 4 first wave: Bıçakçı x3, Okçu x1");
                else
                {
                    Assert(Count(w, EnemyRole.Bicakci) == 5 && Count(w, EnemyRole.ZehirliOkcu) == 2 && Count(w, EnemyRole.Pusucu) == 3, "Zone 5 roles: Bıçakçı x3 + 2 bait, Okçu x2, Pusucu x3");
                    Assert(w.enemies.FindAll(a => a.bait).Count == 2 && w.enemies.TrueForAll(a => !a.bait || a.role == EnemyRole.Bicakci), "Zone 5 has two bait Bıçakçı");
                }

                // Her düşman sağlam bir yüzeyde doğar; okçular platformda, pusucular pusu noktasına bağlı
                var perchesTaken = new HashSet<int>();
                foreach (var a in w.enemies)
                {
                    if (a.role != EnemyRole.Pusucu) Assert(OnSurface(d, a.position), "Zone " + zone + " " + a.role + " spawns over nothing at " + a.position);
                    if (a.role == EnemyRole.ZehirliOkcu) Assert(a.position.y > d.floor + .3f, "Zone " + zone + " archers stand on platforms, found y " + a.position.y);
                    if (a.role == EnemyRole.Pusucu)
                    {
                        Assert(a.perch >= 0 && a.perch < d.perches.Length && perchesTaken.Add(a.perch), "Zone " + zone + " Pusucu bound to perch " + a.perch);
                        Assert(a.perched && Vector2.Distance(a.position, d.perches[a.perch]) < .01f, "Zone " + zone + " Pusucu waits hidden at its perch");
                    }
                    else Assert(a.perch == -1, "Zone " + zone + " " + a.role + " must not be bound to a perch");
                }
                Assert(perchesTaken.Count == Count(w, EnemyRole.Pusucu), "Zone " + zone + " every Pusucu has its own perch");

                // Sahnede her pusu noktası için okunur bir işaret çizilir
                int markers = 0;
                foreach (var sr in root.stage.root.GetComponentsInChildren<SpriteRenderer>()) if (sr.name == "Ambush perch") markers++;
                Assert(markers == d.perches.Length, "Zone " + zone + " draws " + markers + " perch markers for " + d.perches.Length + " perches");
            }
            root.LoadZone(0, true);
            int none = 0; foreach (var sr in root.stage.root.GetComponentsInChildren<SpriteRenderer>()) if (sr.name == "Ambush perch") none++;
            Assert(none == 0, "Part-1 zones draw no perch markers");
        }

        // Kapı: Sisli Koru'nun (5) kapısı hemen açık, Yağma Yolu'nunki (4) son dalgaya dek kapalı (dalgalar StructureTests'te)
        static void Gates(GameRoot root)
        {
            root.LoadZone(5, true); var w = root.world;
            w.Simulate(1f / 120, new InputFrame(), false);
            Assert(w.cleared && w.enemies.TrueForAll(a => !a.Dead), "Sisli Koru's gate must be open at once with every goblin alive");
            w.player.position.x = 55; w.Simulate(1f / 120, new InputFrame { interact = true }, false);
            Assert(w.transitionRequested && w.InteractionHint == "E · İç kapıdan ilerle", "Sisli Koru exit did not work, hint '" + w.InteractionHint + "'");

            root.LoadZone(4, true); w = root.world;
            w.player.position.x = 55; w.Simulate(1f / 120, new InputFrame { interact = true }, false);
            Assert(!w.cleared && !w.transitionRequested && w.InteractionHint == "Yol kapalı · Dalgaları püskürt", "Yağma Yolu's gate must stay shut while a wave lives, hint '" + w.InteractionHint + "'");
            root.LoadZone(0, true);
        }

        // Pusu noktaları: zeminden 2.2-3.2 yukarıda, yürünebilir zeminin üstünde, hiçbir boşluğun üstünde değil (doğrusal bölümler;
        // mağaranın oda pusu noktaları StructureTests'te)
        static void Perches(GameRoot root)
        {
            for (int zone = 0; zone < 7; zone++)
            {
                var d = ZoneDefinition.Create(zone);
                Assert(d.perches.Length == (zone == 5 ? 3 : 0), "Zone " + zone + " perch count " + d.perches.Length);
                foreach (var p in d.perches)
                {
                    float up = p.y - d.floor;
                    Assert(up >= 2.2f && up <= 3.2f, "Zone " + zone + " perch " + p + " is " + up + " above the floor (2.2-3.2)");
                    bool over = false;
                    foreach (var s in d.surfaces) if (!s.oneWay && Mathf.Approximately(s.y, d.floor) && p.x >= s.left + .3f && p.x <= s.right - .3f) over = true;
                    Assert(over, "Zone " + zone + " perch " + p + " is not over standable ground (pit or edge)");
                }
            }
        }

        // Saldırı sırası: goblinlerden en çok 3 saldırır, dördüncüsü bekler; insanlarda hâlâ 2; iki taraf ayrı sayılır
        static void AttackerCaps(GameRoot root)
        {
            Assert(GameWorld.MaxGoblinAttackers == 3 && GameWorld.MaxAttackers == 2, "Caps are 3 goblins and 2 humans");
            var w = GoblinArena(root, Forest, EnemyRole.Bicakci, 1.0f, out var e); e.intentTime = 0; w.player.maxHealth = w.player.health = 9999;
            foreach (float gap in new[] { -1.0f, 1.1f, -1.1f }) w.Spawn(4 + gap, w.zone.floor, EnemyRole.Bicakci).intentTime = 0;
            int most = 0; bool fourthWaited = false;
            for (int i = 0; i < 360; i++)
            {
                w.Simulate(1f / 120, new InputFrame { block = true }, true);
                int n = w.AttackersOf(true); most = Mathf.Max(most, n);
                if (n == 3 && w.enemies.FindAll(a => a.role == EnemyRole.Bicakci && !a.Dead && !(a.attack != null && a.state == ActionState.Light) && Mathf.Abs(a.position.x - 4) < 3).Count == 1) fourthWaited = true;
            }
            Assert(most == 3, "Simultaneous goblin attackers " + most + " (spec: exactly 3)");
            Assert(fourthWaited, "A fourth goblin never waited while three attacked");

            w = GoblinArena(root, Forest, EnemyRole.Nefer, 1.2f, out e); e.intentTime = 0; w.player.maxHealth = w.player.health = 9999;
            foreach (float gap in new[] { -1.2f, 1.4f, -1.4f }) w.Spawn(4 + gap, w.zone.floor, EnemyRole.Nefer).intentTime = 0;
            most = 0;
            for (int i = 0; i < 360; i++) { w.Simulate(1f / 120, new InputFrame { block = true }, true); most = Mathf.Max(most, w.AttackersOf(false)); Assert(w.AttackersOf(true) == 0, "No goblin is present"); }
            Assert(most == 2, "Humans are still capped at 2, found " + most);

            // İki taraf birbirinin sırasını yemez: aynı alanda 3 goblin ve 4 insan
            w = GoblinArena(root, Forest, EnemyRole.Bicakci, 1.0f, out e); e.intentTime = 0; w.player.maxHealth = w.player.health = 9999;
            foreach (float gap in new[] { -1.0f, 1.1f }) w.Spawn(4 + gap, w.zone.floor, EnemyRole.Bicakci).intentTime = 0;
            foreach (float gap in new[] { -1.2f, 1.4f, -1.4f, 1.6f }) w.Spawn(4 + gap, w.zone.floor, EnemyRole.Nefer).intentTime = 0;
            int goblins = 0, humans = 0;
            for (int i = 0; i < 480; i++)
            {
                w.Simulate(1f / 120, new InputFrame { block = true }, true);
                goblins = Mathf.Max(goblins, w.AttackersOf(true)); humans = Mathf.Max(humans, w.AttackersOf(false));
                Assert(w.AttackersOf(true) <= 3 && w.AttackersOf(false) <= 2, "Cap exceeded: goblins " + w.AttackersOf(true) + ", humans " + w.AttackersOf(false));
            }
            Assert(goblins == 3 && humans == 2, "Caps are counted per side, reached goblins " + goblins + " / humans " + humans);
        }

        // ---------- Görev 2: sıradan goblinler A (Bıçakçı, Zehirli Okçu, Goblin Kalkanlı, Kaba) ----------

        static void RegularsA(GameRoot root)
        {
            RegularValues(root);
            Knifeman(root);
            PoisonArrows(root);
            ArcherBehaviour(root);
            ShieldGoblin(root);
            PairLine(root);
            Brute(root);
            HeavyKnockdown(root);
            Debug.Log("KARAMANI_GOBLIN_REGULARS_A_PASS · Bıçakçı (2 x 8 leaping stab, flank behind on standable ground (its stab only chained, blocked when the player turns to face it), hop back, dies to 2 lights, parry knock-down 1.2 s), Zehirli Okçu (8 + 3 x 3 poison without hitstun, green health bar, volley marks, backstep), Kalkanlı (frontal light blocked, back hit 2x guard, pair line 0.9, front waits <= 1.5 s for a stuck partner), Kaba (poise vs lights, cleaver drains 35, red chain sweep + grab, grab gate, never retreats), heavy hits 3 goblins and knocks them down 1.5 s");
        }

        static void Attack(EnemyRole role, string name, float damage, bool red, int hits = 1)
        {
            var k = EnemyProfile.For(role).Find(name);
            Assert(k != null, role + "." + name + " is missing");
            Assert(k.damage == damage && k.red == red && k.hits == hits, role + "." + name + " damage/red/hits " + k.damage + "/" + k.red + "/" + k.hits + " (expected " + damage + "/" + red + "/" + hits + ")");
        }

        // Saldırıyı başlatır, süresi + payı kadar oynatır; oyuncunun kaybettiği can (block: blok tutarak)
        static float Lost(GameRoot root, EnemyRole role, string attack, float gap, bool block, out GameWorld w, out Actor e)
        {
            w = GoblinArena(root, Forest, role, gap, out e);
            Assert(w.StartAttack(e, attack), role + "." + attack + " did not start");
            Run(w, EnemyProfile.For(role).Find(attack).Duration + .05f, i => new InputFrame { block = block });
            return w.player.maxHealth - w.player.health;
        }

        static void RegularValues(GameRoot root)
        {
            var b = EnemyProfile.For(EnemyRole.Bicakci);
            Assert(b.health == 30 && b.guard == 15 && b.speed == 2.2f && Mathf.Approximately(b.size, .68f) && b.keepMin == 1.2f && b.keepMax == 2f, "Bıçakçı values");
            var stab = b.Find("stab");
            Assert(stab.hits == 2 && Mathf.Approximately(stab.hitReach, 1.1f) && Mathf.Approximately(stab.hitGap, .45f) && stab.hitGap >= .42f && stab.then == "hop" && !stab.red, "Bıçakçı stab: 2 hits, reach 1.1, gap .45, hop after");
            Attack(EnemyRole.Bicakci, "stab", 8, false, 2); Attack(EnemyRole.Bicakci, "flankstab", 8, false);
            var flank = b.Find("flank");
            Assert(flank.kind == AttackKind.LeapOver && flank.cooldown == 4 && flank.then == "flankstab" && b.Find("flankstab").then == "hop", "Bıçakçı flank: leap-over, cooldown 4, one stab, hop");
            // Arkadan saplama yalnız dolanmanın ardından gelir: kendiliğinden seçilmez (reach 0), vuruş mesafesi 1.1
            Assert(b.Find("flankstab").reach == 0 && Mathf.Approximately(b.Find("flankstab").hitReach, 1.1f), "Flank stab only follows the flank: reach 0, hit reach 1.1");
            var hop = b.Find("hop");
            Assert(hop.kind == AttackKind.Backstep && hop.dash < 0 && hop.reach <= 0 && b.parryStagger >= 1.2f, "Bıçakçı hop is a chained Backstep; parry stagger >= 1.2");

            var o = EnemyProfile.For(EnemyRole.ZehirliOkcu);
            Assert(o.health == 30 && o.guard == 10 && o.speed == 1.8f && Mathf.Approximately(o.size, .68f) && o.ranged && o.keepMin == 6 && o.keepMax == 10, "Zehirli Okçu values");
            Attack(EnemyRole.ZehirliOkcu, "arrow", 8, false); Attack(EnemyRole.ZehirliOkcu, "volley", 12, true);
            var arrow = o.Find("arrow"); var backstep = o.Find("backstep");
            Assert(arrow.poisonDamage == 3 && arrow.poisonSeconds == 3 && o.Find("volley").kind == AttackKind.Volley, "Okçu arrow poisons 3 x 3 s; volley reuses Volley");
            Assert(backstep.kind == AttackKind.Backstep && backstep.reach == 2.5f && backstep.first, "Okçu backs away within 2.5");

            var k = EnemyProfile.For(EnemyRole.GoblinKalkanli);
            Assert(k.health == 70 && k.guard == 60 && k.speed == 1.2f && Mathf.Approximately(k.size, .68f) && k.shielded && k.pairGap == .9f, "Goblin Kalkanlı values");
            Attack(EnemyRole.GoblinKalkanli, "thrust", 12, false);
            Assert(k.Find("thrust").reach == 2.2f && k.Find("bash").pushBack > 0 && k.Find("bash").staminaDrain > 0 && !k.Find("bash").red, "Kalkanlı thrust 2.2 and a Spearman-style bash");

            var kaba = EnemyProfile.For(EnemyRole.Kaba);
            Assert(kaba.health == 130 && kaba.guard == 100 && kaba.speed == 1f && kaba.size == 1f && kaba.bulk == 2f && kaba.poise && kaba.poiseAlways && kaba.keepMin == 0, "Kaba values (never retreats: keepMin 0)");
            Attack(EnemyRole.Kaba, "cleaver", 24, false); Attack(EnemyRole.Kaba, "chainsweep", 22, true); Attack(EnemyRole.Kaba, "grab", 26, true);
            Assert(kaba.Find("cleaver").heavy && kaba.Find("cleaver").blockDrain == 35 && kaba.Find("chainsweep").reach == 3.2f && kaba.Find("grab").reach == 1.4f && kaba.Find("grab").grab && kaba.Find("grab").heavy, "Kaba cleaver / chain sweep / grab shape");

            // Renk: beyaz saldırı blokta kalır, kırmızı geçer; hasar kadar iner
            Assert(Lost(root, EnemyRole.Bicakci, "stab", 1.8f, false, out _, out _) == 16, "Bıçakçı stab should deal 2 x 8");
            Assert(Lost(root, EnemyRole.Bicakci, "stab", 1.8f, true, out _, out _) == 0, "A white stab must be blocked");
            Assert(Lost(root, EnemyRole.Bicakci, "flankstab", .99f, false, out _, out _) == 8 && Lost(root, EnemyRole.Bicakci, "flankstab", .99f, true, out _, out _) == 0, "Flank stab: 8, white");
            Assert(Lost(root, EnemyRole.GoblinKalkanli, "thrust", 2f, false, out _, out _) == 12 && Lost(root, EnemyRole.GoblinKalkanli, "thrust", 2f, true, out _, out _) == 0, "Kalkanlı thrust: 12, white");
            Assert(Lost(root, EnemyRole.GoblinKalkanli, "bash", 1.1f, false, out _, out _) == 8 && Lost(root, EnemyRole.GoblinKalkanli, "bash", 1.1f, true, out _, out _) == 0, "Kalkanlı bash: 8, white");
            Assert(Lost(root, EnemyRole.Kaba, "cleaver", 1.7f, false, out _, out _) == 24 && Lost(root, EnemyRole.Kaba, "cleaver", 1.7f, true, out var cw, out _) == 0 && cw.player.stamina < 100, "Kaba cleaver: 24, white");
            Assert(Lost(root, EnemyRole.Kaba, "chainsweep", 2.9f, false, out _, out _) == 22 && Lost(root, EnemyRole.Kaba, "chainsweep", 2.9f, true, out _, out _) == 22, "Kaba chain sweep: 22, red (block does nothing)");
            Assert(Lost(root, EnemyRole.Kaba, "grab", 1.3f, false, out _, out _) == 26 && Lost(root, EnemyRole.Kaba, "grab", 1.3f, true, out _, out _) == 26, "Kaba grab: 26, red");
        }

        // Oyuncudan vuran: sendelemeyi ve infazı karıştırmadan düz hasar
        static void Hit(GameWorld w, Actor e, float damage = 20, bool heavy = false) => w.Damage(e, damage, 1, heavy, false, w.player);

        static void Knifeman(GameRoot root)
        {
            // İki hafif vuruş (20 + 20) öldürür; ilki 10 can bırakır
            var w = GoblinArena(root, Forest, EnemyRole.Bicakci, 1f, out var e);
            Run(w, 1f, i => new InputFrame { light = i == 0 });
            Assert(e.health == 10, "One light hit should leave the Bıçakçı at 10, health " + e.health);
            Run(w, 1f, i => new InputFrame { light = i == 0 });
            Assert(e.Dead, "Two light hits must kill a Bıçakçı, health " + e.health);

            // Sıçrayarak gelen saplama: vuruştan önce oyuncunun ~1 birim yanına iner; ardından geri sıçrar
            w = GoblinArena(root, Forest, EnemyRole.Bicakci, 1.8f, out e); var pl = w.player; var stab = EnemyProfile.For(EnemyRole.Bicakci).Find("stab");
            w.StartAttack(e, "stab"); Run(w, stab.windup - .01f);
            Assert(e.position.x - pl.position.x < 1.15f && e.position.x - pl.position.x > .85f && pl.health == pl.maxHealth, "Stab leap should land about 1 u away before the first hit: gap " + (e.position.x - pl.position.x));
            bool hopped = false; float widest = 0;
            Run(w, stab.Duration + .6f, i => { hopped |= e.attack?.name == "hop" && e.state == ActionState.Dodge; widest = Mathf.Max(widest, e.position.x - pl.position.x); return new InputFrame(); });
            Assert(hopped && widest > 2.2f, "The Bıçakçı must hop back right after its stab (hopped " + hopped + ", gap " + widest + ")");
            Assert(pl.health == pl.maxHealth - 16, "Stab total 16, health " + pl.health);

            // Savuşturulan Bıçakçı yere düşer: en az 1.2 sn, zincirdeki geri sıçrama yok
            w = GoblinArena(root, Forest, EnemyRole.Bicakci, 1.8f, out e); pl = w.player;
            w.StartAttack(e, "stab"); int press = Mathf.RoundToInt((stab.windup - .06f) * 120);
            Run(w, stab.windup + .1f, i => new InputFrame { block = i >= press });
            Assert(e.state == ActionState.Hurt && e.duration >= 1.2f - 1e-4f && pl.health == pl.maxHealth, "A parried Bıçakçı should be knocked down >= 1.2 s: " + e.state + " " + e.duration);
            Run(w, 1.0f, i => new InputFrame { block = true });   // 0.1 + 1.0 = 1.1 sn: hâlâ yerde
            Assert(e.state == ActionState.Hurt && e.attack == null, "Parry knock-down ended early: " + e.state);
            Run(w, .15f, i => new InputFrame { block = true });
            Assert(e.state != ActionState.Hurt, "The knock-down should end after about 1.2 s: " + e.state);

            // Dolanma: oyuncunun arkasına, sağlam zemine iner ve tek saplama (8) vurur; 4 sn bekler; sonra geri sıçrar
            w = GoblinArena(root, Forest, EnemyRole.Bicakci, 1.5f, out e); pl = w.player; var flank = EnemyProfile.For(EnemyRole.Bicakci).Find("flank");
            float start = w.clock;
            w.StartAttack(e, "flank"); Run(w, flank.Duration + .02f);
            Assert(e.position.x < pl.position.x && e.grounded && Mathf.Abs(e.position.y - w.zone.floor) < .01f && OnSurface(w.zone, e.position) && Mathf.Abs(pl.position.x - e.position.x - .9f) < .15f,
                "Flank must land behind the player, on firm ground, ~0.9 away: goblin " + e.position + " player " + pl.position);
            Assert(Mathf.Abs(e.attackReady["flank"] - (start + 4)) < .05f, "Flank cooldown should be 4 s");
            Run(w, 1f, i => new InputFrame { block = true });
            Assert(pl.health == pl.maxHealth - 8, "Flank stab from behind deals 8 (block does not cover the back), health " + pl.health);
            Assert(e.position.x < pl.position.x - 1.5f, "Hop after the flank stab, gap " + (pl.position.x - e.position.x));
            // Kullanıcı kararı: beyaz arkadan saplama, oyuncu dönüp yüzünü verirse bloklanır (dönmezse yukarıdaki gibi vurur)
            w = GoblinArena(root, Forest, EnemyRole.Bicakci, 1.5f, out e); pl = w.player;
            w.StartAttack(e, "flank"); Run(w, flank.Duration + .02f);
            Assert(e.position.x < pl.position.x && e.attack?.name == "flankstab", "Setup: the flank landed behind and its stab is coming, attack " + e.attack?.name);
            Run(w, 1f, i => new InputFrame { block = true, move = i < 3 ? -1 : 0 });
            Assert(pl.face == -1 && pl.health == pl.maxHealth && pl.stamina < 100, "Turning to face the flank stab blocks it: health " + pl.health + ", face " + pl.face + ", stamina " + pl.stamina);

            // Arkası çukursa önüne iner (Sisli Koru çukuru 11.8-14.4)
            w = GoblinArena(root, Forest, EnemyRole.Bicakci, 1.5f, out e); pl = w.player;
            pl.position = new Vector2(14.9f, w.zone.floor); pl.view.ResetContacts(); e.position = new Vector2(16.4f, w.zone.floor); e.view.ResetContacts();
            w.StartAttack(e, "flank"); Run(w, flank.Duration + .02f);
            Assert(e.grounded && Mathf.Abs(e.position.y - w.zone.floor) < .01f && e.position.x > pl.position.x && OnSurface(w.zone, e.position), "Flank must not land in the pit: goblin " + e.position + " player " + pl.position);

            // Kendiliğinden: yakındaki oyuncuya sıçrayıp saplar ve dolanır
            w = GoblinArena(root, Forest, EnemyRole.Bicakci, 1.6f, out e); e.intentTime = 0; w.player.maxHealth = w.player.health = 9999;
            var names = new HashSet<string>();
            Run(w, 20f, i => { if (e.attack != null && e.stateTime < 1f / 60) names.Add(e.attack.name); return new InputFrame(); });
            Assert(names.Contains("stab") && names.Contains("flank"), "A free Bıçakçı should stab and flank on its own, started: " + string.Join(",", names));
        }

        static void PoisonArrows(GameRoot root)
        {
            // Zehirli ok: 8 hasar, ardından 3 sn x 3; vuruşlar sendeletmez
            var w = GoblinArena(root, Forest, EnemyRole.ZehirliOkcu, 7, out var e); var pl = w.player;
            w.StartAttack(e, "arrow");
            Run(w, 1.4f);
            Assert(pl.health == pl.maxHealth - 8 && pl.poisonTicks == 3, "Arrow: 8 damage and 3 poison ticks, health " + pl.health + " ticks " + pl.poisonTicks);
            root.hud.Tick(1f / 60);
            Color poisoned = root.hud.HealthTint;
            Assert(poisoned.g > poisoned.r + .15f && poisoned.g > .4f, "Health bar must turn green while poisoned: " + poisoned);
            bool hurt = false;
            Run(w, 3.4f, i => { hurt |= pl.state == ActionState.Hurt; return new InputFrame(); });
            Assert(pl.health == pl.maxHealth - 8 - 9 && pl.poisonTicks == 0, "Poison should total 8 + 9 = 17, health " + pl.health + " ticks " + pl.poisonTicks);
            Assert(!hurt, "Poison ticks must not cause Hurt");
            root.hud.Tick(1f / 60);
            Assert(root.hud.HealthTint.r > root.hud.HealthTint.g + .3f, "Health bar must return to red after the poison ends: " + root.hud.HealthTint);

            // Kalkan zehri engeller
            w = GoblinArena(root, Forest, EnemyRole.ZehirliOkcu, 7, out e); pl = w.player;
            w.StartAttack(e, "arrow"); Run(w, 1.4f, i => new InputFrame { block = true });
            Assert(pl.health == pl.maxHealth && pl.poisonTicks == 0, "A blocked arrow must not poison, health " + pl.health);

            // Yenilenir, üst üste binmez: ikinci ok ilkinden ~1.5 sn sonra gelir -> 1 vuruş + yenilenen 3 vuruş = 4 x 3
            w = GoblinArena(root, Forest, EnemyRole.ZehirliOkcu, 7, out e); pl = w.player; pl.maxHealth = pl.health = 200;
            int hits = 0; float last = pl.health; float firstHit = -1;
            w.StartAttack(e, "arrow");
            bool second = false;
            Run(w, 9f, i =>
            {
                if (pl.health < last && pl.state == ActionState.Hurt && pl.stateTime < .02f) { hits++; if (firstHit < 0) firstHit = w.clock; }
                last = pl.health;
                if (!second && firstHit > 0 && w.clock > firstHit + 1.0f) { second = true; w.StartAttack(e, "arrow"); }
                return new InputFrame();
            });
            Assert(hits == 2, "Setup: exactly two arrows should land, " + hits);
            Assert(pl.health == 200 - 16 - 12, "Re-poisoning refreshes instead of stacking: 16 + 4 ticks x 3 = 28, health " + pl.health);

            // Zehir ölümcül olabilir (ateş gibi): can bitince ölür
            w = GoblinArena(root, Forest, EnemyRole.ZehirliOkcu, 7, out e); pl = w.player; pl.health = 12;
            w.StartAttack(e, "arrow"); Run(w, 4.5f);
            Assert(pl.Dead, "Poison should be able to finish a dying player, health " + pl.health);
            // Yol taşı zehri temizler
            w = GoblinArena(root, Forest, EnemyRole.ZehirliOkcu, 7, out e); pl = w.player;
            w.StartAttack(e, "arrow"); Run(w, 1.4f);
            pl.position.x = 2; w.Simulate(1f / 120, new InputFrame { interact = true }, true);
            Assert(pl.poisonTicks == 0 && pl.health == pl.maxHealth, "A shrine cures poison");
        }

        static void ArcherBehaviour(GameRoot root)
        {
            // Ok yağmuru: işaretli yerde duran vurulur (12, kırmızı); üç ok ve bir işaret
            var w = GoblinArena(root, Forest, EnemyRole.ZehirliOkcu, 7, out var e); var pl = w.player; var volley = EnemyProfile.For(EnemyRole.ZehirliOkcu).Find("volley");
            w.StartAttack(e, "volley"); Run(w, volley.windup + .05f);
            Assert(w.projectiles.FindAll(s => s.kind == GameWorld.ShotKind.VolleyMark).Count == 1 && w.projectiles.FindAll(s => s.kind == GameWorld.ShotKind.VolleyArrow).Count == 3, "Volley: one ground mark and three arrows");
            var mark = w.projectiles.Find(s => s.kind == GameWorld.ShotKind.VolleyMark);
            Assert(Mathf.Abs(mark.position.x - pl.position.x) < .01f, "The mark lies under the player");
            Run(w, 1.6f, i => new InputFrame { block = true });
            Assert(pl.health == pl.maxHealth - 12 && pl.poisonTicks == 0, "Volley (red) pierces block for 12, health " + pl.health);
            // İşaretten çıkan kurtulur
            w = GoblinArena(root, Forest, EnemyRole.ZehirliOkcu, 7, out e); pl = w.player;
            w.StartAttack(e, "volley"); int leave = Mathf.RoundToInt((volley.windup + .1f) * 120);
            Run(w, 2f, i => new InputFrame { move = i >= leave && i < leave + 60 ? -1 : 0 });
            Assert(pl.health == pl.maxHealth, "Leaving the volley mark avoids the arrows, health " + pl.health);

            // Yaklaşan oyuncudan geri sıçrar (2.5 içinde)
            w = GoblinArena(root, Forest, EnemyRole.ZehirliOkcu, 2.2f, out e); e.intentTime = 0;
            Run(w, .7f);
            Assert(e.position.x - w.player.position.x > 3.5f, "Okçu did not back away from a player within 2.5, gap " + (e.position.x - w.player.position.x));
            // Uzaktaki oyuncuya kendiliğinden ok atar ve zehirler
            w = GoblinArena(root, Forest, EnemyRole.ZehirliOkcu, 7, out e); e.intentTime = 0;
            bool shot = false, poisoned = false;
            Run(w, 6f, i => { shot |= e.attack?.name == "arrow"; poisoned |= w.player.poisonTicks > 0; return new InputFrame(); });
            Assert(shot && poisoned, "A free Okçu should shoot and poison on its own (shot " + shot + ", poisoned " + poisoned + ")");
        }

        static void ShieldGoblin(GameRoot root)
        {
            // Önden hafif vuruş kalkana çarpar: can gitmez, denge düşer
            var w = GoblinArena(root, Forest, EnemyRole.GoblinKalkanli, 1.3f, out var e);
            Hit(w, e);
            Assert(e.health == e.maxHealth && e.guard < e.maxGuard, "Frontal light hit should stop on the shield: health " + e.health + " guard " + e.guard);
            // Ağır vuruş geçer, dengeyi iki kat düşürür
            w = GoblinArena(root, Forest, EnemyRole.GoblinKalkanli, 1.3f, out e);
            Hit(w, e, 20, true);
            Assert(e.health == e.maxHealth - 20 && Mathf.Approximately(e.guard, e.maxGuard - 40), "Heavy hit passes the shield and drains guard 2x: health " + e.health + " guard " + e.guard);
            // Arkadan vuruş: can gider, denge iki kat düşer
            w = GoblinArena(root, Forest, EnemyRole.GoblinKalkanli, 1.3f, out e); e.face = 1;
            Hit(w, e);
            Assert(e.health == e.maxHealth - 20 && Mathf.Approximately(e.guard, e.maxGuard - 40), "Back hit should hurt and drain guard 2x: health " + e.health + " guard " + e.guard);
            // Dönüş gecikmesi: arkasına geçen oyuncuya geç döner (fırsat)
            w = GoblinArena(root, Forest, EnemyRole.GoblinKalkanli, 1.3f, out e); e.face = -1;
            w.player.position.x = e.position.x + 1.5f;
            Run(w, .3f); Assert(e.face == -1, "Kalkanlı turned too fast");
            // Kalkanla itme blok tutan oyuncuyu iter ve dayanıklılığını düşürür
            w = GoblinArena(root, Forest, EnemyRole.GoblinKalkanli, 1.1f, out e); var pl = w.player; float x0 = pl.position.x;
            w.StartAttack(e, "bash"); Run(w, 1f, i => new InputFrame { block = true });
            Assert(x0 - pl.position.x >= 1.2f && 100 - pl.stamina >= 20, "Bash should push a blocking player back and drain stamina: moved " + (x0 - pl.position.x) + ", stamina " + pl.stamina);
        }

        // İkili sıra: iki Kalkanlı birbirinin .9 yakınında tek hat olarak yürür; hiçbiri hattı bırakıp tek başına gitmez
        static void PairLine(GameRoot root)
        {
            var w = GoblinArena(root, Forest, EnemyRole.GoblinKalkanli, 6, out var a);
            float floor = w.zone.floor; var pl = w.player;
            pl.position = new Vector2(16, floor); pl.view.ResetContacts();
            a.position = new Vector2(22, floor); a.view.ResetContacts();
            var b = w.Spawn(24.4f, floor, EnemyRole.GoblinKalkanli); b.face = -1; b.intentTime = 99; b.view.ResetContacts();
            float x0 = a.position.x;
            Run(w, .5f);
            Assert(Mathf.Abs(a.position.x - x0) < .06f && b.position.x < 24.4f - .4f, "The front Kalkanlı must wait for the rear one: front moved " + (a.position.x - x0) + ", rear " + (b.position.x - 24.4f));
            float hi = 0, lo = 99; bool facing = true;
            Run(w, 7f, i =>
            {
                float gap = b.position.x - a.position.x;
                if (w.clock > 3.5f) { lo = Mathf.Min(lo, gap); hi = Mathf.Max(hi, gap); }
                facing &= a.face == -1 && b.face == -1;
                return new InputFrame();
            });
            Assert(lo >= .6f && hi <= 1.2f, "The pair line must hold 0.9 +- 0.3, saw " + lo + " .. " + hi);
            Assert(facing, "Both face the player");
            Assert(a.position.x - pl.position.x < 2.3f && a.position.x - pl.position.x > 1.1f, "The line advances to the player: front gap " + (a.position.x - pl.position.x));
            Assert(a.state != ActionState.Light && b.state != ActionState.Light, "Setup: nobody attacked");

            // Arka takılıp kalırsa (uzun sendeleme) ön en çok 1.5 sn bekler, sonra yalnız ilerler
            w = GoblinArena(root, Forest, EnemyRole.GoblinKalkanli, 6, out a); pl = w.player;
            pl.position = new Vector2(16, floor); pl.view.ResetContacts(); a.position = new Vector2(22, floor); a.view.ResetContacts();
            b = w.Spawn(24.4f, floor, EnemyRole.GoblinKalkanli); b.face = -1; b.intentTime = 99; b.view.ResetContacts();
            b.Enter(ActionState.Hurt, 6); b.knockback = 0; x0 = a.position.x;
            Run(w, 1.4f);
            Assert(Mathf.Abs(a.position.x - x0) < .06f && b.state == ActionState.Hurt, "The front must still wait at 1.4 s: moved " + (a.position.x - x0));
            Run(w, .9f);
            Assert(x0 - a.position.x > .5f && b.state == ActionState.Hurt, "After 1.5 s the front stops waiting for a stuck partner: moved " + (x0 - a.position.x));

            // Eş çok uzaktaysa (> 3) hat yok: ikisi de kendi başına yürür
            w = GoblinArena(root, Forest, EnemyRole.GoblinKalkanli, 6, out a); pl = w.player;
            pl.position = new Vector2(16, floor); pl.view.ResetContacts(); a.position = new Vector2(19.5f, floor); a.view.ResetContacts();
            b = w.Spawn(23.5f, floor, EnemyRole.GoblinKalkanli); b.face = -1; b.intentTime = 99; b.view.ResetContacts();
            x0 = a.position.x; float bx0 = b.position.x; Run(w, 1f);
            Assert(x0 - a.position.x > .9f && bx0 - b.position.x > .9f, "Two Kalkanlı more than 3 apart act alone: moved " + (x0 - a.position.x) + " / " + (bx0 - b.position.x));
            // Eş ölünce kalan olağan davranışa döner
            w = GoblinArena(root, Forest, EnemyRole.GoblinKalkanli, 6, out a); pl = w.player;
            pl.position = new Vector2(16, floor); pl.view.ResetContacts(); a.position = new Vector2(22, floor); a.view.ResetContacts();
            b = w.Spawn(24.4f, floor, EnemyRole.GoblinKalkanli); b.face = -1; b.intentTime = 99; b.view.ResetContacts();
            w.Damage(b, 5000, 1, true, true); x0 = a.position.x; Run(w, 1f);
            Assert(x0 - a.position.x > .9f, "A lone Kalkanlı must advance normally, moved " + (x0 - a.position.x));
        }

        static void Brute(GameRoot root)
        {
            // Duruş: hafif vuruş sendeletmez (bekleyen Kaba'yı da), yalnız denge kırılınca sendeler
            var w = GoblinArena(root, Forest, EnemyRole.Kaba, 1f, out var e);
            for (int i = 0; i < 3; i++) { Hit(w, e); Run(w, .2f); Assert(e.state != ActionState.Hurt, "A light hit staggered the Kaba (hit " + (i + 1) + ")"); }
            Assert(e.health == e.maxHealth - 60 && e.guard < e.maxGuard, "Lights hurt but do not stagger: health " + e.health + " guard " + e.guard);
            w = GoblinArena(root, Forest, EnemyRole.Kaba, 1f, out e);
            Run(w, 1f, i => new InputFrame { light = i == 0 });
            Assert(e.health < e.maxHealth && e.state != ActionState.Hurt, "A real sword swing must not stagger the Kaba: health " + e.health + " " + e.state);
            w = GoblinArena(root, Forest, EnemyRole.Kaba, 1f, out e); e.guard = 10;
            Hit(w, e);
            Assert(e.state == ActionState.Hurt && e.duration >= .9f - 1e-4f, "Guard break must stagger the Kaba: " + e.state + " " + e.duration);

            // Geri çekilmez: oyuncu dibinde; Bıçakçı (keepMin 1.2) geri çekilir, Kaba yerinde kalır
            w = GoblinArena(root, Forest, EnemyRole.Kaba, .5f, out e); float kx = e.position.x; Run(w, 3f);
            Assert(Mathf.Abs(e.position.x - kx) < .03f, "The Kaba must never retreat, moved " + (e.position.x - kx));
            w = GoblinArena(root, Forest, EnemyRole.Bicakci, .5f, out e); kx = e.position.x; Run(w, 1f);
            Assert(e.position.x - kx > .5f, "Control: a Bıçakçı steps back from a player at .5, moved " + (e.position.x - kx));

            // Satır: blok eden oyuncunun dayanıklılığından tam 35 düşer (genel ağır kuralı 65 idi)
            w = GoblinArena(root, Forest, EnemyRole.Kaba, 1.7f, out e); var pl = w.player; var cleaver = EnemyProfile.For(EnemyRole.Kaba).Find("cleaver");
            w.StartAttack(e, "cleaver"); float min = 100;
            Run(w, cleaver.windup + cleaver.active + .1f, i => { min = Mathf.Min(min, pl.stamina); return new InputFrame { block = true }; });
            Assert(pl.health == pl.maxHealth && Mathf.Abs(min - 65) < 1f, "A blocked cleaver drains 35 stamina (to 65), lowest " + min + ", health " + pl.health);
            // Satır savuşturulabilir (beyaz)
            w = GoblinArena(root, Forest, EnemyRole.Kaba, 1.7f, out e); pl = w.player;
            w.StartAttack(e, "cleaver"); int press = Mathf.RoundToInt((cleaver.windup - .06f) * 120);
            Run(w, cleaver.windup + .1f, i => new InputFrame { block = i >= press });
            Assert(e.state == ActionState.Hurt && pl.health == pl.maxHealth, "The cleaver can be parried: " + e.state);

            // Yakalama kapısı (Kara Murad gibi): oyuncu saldırırken ya da dokunulmazken hiç başlamaz; boşta duranı yakalar (26)
            w = GoblinArena(root, Forest, EnemyRole.Kaba, 1f, out e); pl = w.player; pl.maxHealth = pl.health = 9999; e.intentTime = 0;
            e.attackReady["cleaver"] = e.attackReady["chainsweep"] = 999;
            bool grabbed = false;
            for (int i = 0; i < 480; i++)
            {
                w.Simulate(1f / 120, new InputFrame { light = i % 30 == 0 }, true);
                if (e.attack != null && e.attack.grab && (pl.Attacking || pl.invincible > 0) && e.stateTime < 1f / 60) grabbed = true;
            }
            Assert(!grabbed, "Grab must never start while the player attacks or is invulnerable");
            w = GoblinArena(root, Forest, EnemyRole.Kaba, 1f, out e); pl = w.player; e.intentTime = 0; e.attackReady["cleaver"] = e.attackReady["chainsweep"] = 999;
            Run(w, .6f, i => { pl.invincible = 1; return new InputFrame(); });
            Assert(e.attack == null, "Grab must not start on an invulnerable player, started " + e.attack?.name);
            pl.invincible = 0;
            string first = null;
            for (int i = 0; i < 90 && first == null; i++) { w.Simulate(1f / 120, new InputFrame(), true); first = e.attack?.name; }
            Assert(first == "grab", "Kaba should grab an idle player in reach, started " + (first ?? "nothing"));
            float hp = pl.health;
            Run(w, EnemyProfile.For(EnemyRole.Kaba).Find("grab").Duration + .1f, i => new InputFrame { block = true });
            Assert(hp - pl.health == 26, "The grab takes 26 (red), took " + (hp - pl.health));

            // Kendiliğinden: yaklaşır ve saldırılarından en az ikisini kullanır
            w = GoblinArena(root, Forest, EnemyRole.Kaba, 5, out e); e.intentTime = 0; w.player.maxHealth = w.player.health = 9999;
            var used = new HashSet<string>();
            Run(w, 30f, i => { if (e.attack != null && e.stateTime < 1f / 60) used.Add(e.attack.name); return new InputFrame(); });
            Assert(used.Count >= 2, "A free Kaba should use at least two of its attacks, used " + string.Join(",", used));
        }

        // §2.4: oyuncunun ağır vuruşu kılıcın değdiği her goblini vurur; sıradan goblinler yere serilir (1.5 sn)
        static void HeavyKnockdown(GameRoot root)
        {
            float[] gaps = { .9f, 1.2f, 1.5f };
            var w = GoblinArena(root, Forest, EnemyRole.Bicakci, gaps[0], out var e1);
            var e2 = w.Spawn(4 + gaps[1], w.zone.floor, EnemyRole.Bicakci); var e3 = w.Spawn(4 + gaps[2], w.zone.floor, EnemyRole.Bicakci);
            foreach (var g in new[] { e2, e3 }) { g.face = -1; g.intentTime = 99; g.view.ResetContacts(); }
            Run(w, 1f, i => new InputFrame { heavy = i == 0 });
            Assert(e1.Dead && e2.Dead && e3.Dead, "One heavy hit must hit all three Bıçakçı: " + e1.health + "/" + e2.health + "/" + e3.health);

            // Dayanıklı hâli: üçü de 44 alır ve 1.5 sn yere serilir
            w = GoblinArena(root, Forest, EnemyRole.Bicakci, gaps[0], out e1);
            e2 = w.Spawn(4 + gaps[1], w.zone.floor, EnemyRole.Bicakci); e3 = w.Spawn(4 + gaps[2], w.zone.floor, EnemyRole.Bicakci);
            foreach (var g in new[] { e1, e2, e3 }) { g.face = -1; g.intentTime = 99; g.health = g.maxHealth = 300; g.view.ResetContacts(); }
            Run(w, .9f, i => new InputFrame { heavy = i == 0 });
            foreach (var g in new[] { e1, e2, e3 })
                Assert(g.health == 256 && g.state == ActionState.Hurt && Mathf.Abs(g.duration - 1.5f) < 1e-3f, "A heavy hit must knock a goblin down for 1.5 s: health " + g.health + " " + g.state + " " + g.duration);

            // Hafif vuruş 1.5 sn yere sermez
            w = GoblinArena(root, Forest, EnemyRole.Bicakci, 1f, out e1); e1.health = e1.maxHealth = 300; e1.guard = e1.maxGuard = 9999;
            Hit(w, e1);
            Assert(e1.duration < 1f, "A light hit must not knock the goblin down for 1.5 s, duration " + e1.duration);

            // Sıradan goblin listesi: Bıçakçı, Okçu, Pusucu, Çömlekçi yere serilir; Kalkanlı / Kaba / insan serilmez
            foreach (var role in new[] { EnemyRole.Bicakci, EnemyRole.ZehirliOkcu, EnemyRole.Pusucu, EnemyRole.Comlekci, EnemyRole.GoblinKalkanli, EnemyRole.Kaba, EnemyRole.Nefer })
            {
                w = GoblinArena(root, Forest, role, 1.2f, out e1); e1.health = e1.maxHealth = 999; e1.guard = e1.maxGuard = 9999; e1.face = 1;   // arkadan: kalkan sayılmaz
                Hit(w, e1, 44, true);
                bool ordinary = role is EnemyRole.Bicakci or EnemyRole.ZehirliOkcu or EnemyRole.Pusucu or EnemyRole.Comlekci;
                Assert((e1.state == ActionState.Hurt && Mathf.Abs(e1.duration - 1.5f) < 1e-3f) == ordinary, role + " heavy knock-down expectation " + ordinary + ", got " + e1.state + " " + e1.duration);
            }
        }

        // ---------- Görev 3: sıradan goblinler B (Pusucu, Ateş Çömlekçisi) ve sürü cesareti ----------

        static void RegularsB(GameRoot root)
        {
            PusucuValues();
            HiddenAmbusher(root);
            Warning(root);
            PounceOutcomes(root);
            GroundFight(root);
            PotValues();
            FirePot(root);
            PotSmash(root);
            DeathPatch(root);
            PackCourage(root);
            RegroupAfterLeader(root);
            Debug.Log("KARAMANI_GOBLIN_REGULARS_B_PASS · Pusucu (hidden at its perch and untargetable, eyes glow + rustle 0.5 s before the 22 red pounce, dodge or jump avoids it, a miss leaves it open 1 s, never returns to the perch, 3 x 7 dagger combo + backstep), Çömlekçi (marked firepot arc, 2 wide / 4 s / 6 per second patch, potsmash with short flame, death patch 2.4 wide / 3 s), goblin fire burns goblins but never the boss, pack courage within 8 u (cooldown x0.75, speed x1.15), regroup 0.6 s + 1.5 s retreat within 10 u after a leader falls");
        }

        static bool RunUntil(GameWorld w, float max, System.Func<bool> done, System.Func<int, InputFrame> input = null)
        {
            int steps = Mathf.RoundToInt(max * 120);
            for (int i = 0; i < steps; i++)
            {
                w.Simulate(1f / 120, input?.Invoke(i) ?? new InputFrame(), true);
                if (done()) return true;
            }
            return false;
        }

        // Pusucu deneme alanı: Sisli Koru (Forest), bölümün 2 numaralı pusu noktası (53, 0.5; yanında sağlam, platformsuz zemin). Bölümün kendi düşmanları
        // (pusucular dahil, tünekten indirilir) uzakta uyur. Oyuncu tünekten side birim yanda (sağda +); yeni Pusucu tünekte, niyet süresi sıfır:
        // oyuncu 2.5 birim içine girince atlar
        static GameWorld AmbushArena(GameRoot root, float side, out Actor e)
        {
            root.LoadZone(Forest, true); var w = root.world;
            foreach (var other in w.enemies)
            { other.perched = false; other.bait = false; other.position = new Vector2(20, w.zone.floor); other.intentTime = 99; other.view.ResetContacts(); }
            w.player.position = new Vector2(w.zone.perches[2].x + side, w.zone.floor); w.player.face = side > 0 ? -1 : 1; w.player.view.ResetContacts();
            e = w.SpawnAmbusher(2); e.intentTime = 0;
            return w;
        }

        static void PusucuValues()
        {
            var p = EnemyProfile.For(EnemyRole.Pusucu);
            Assert(p.health == 40 && p.guard == 20 && Mathf.Approximately(p.size, .68f) && p.heavyKnockdown == 1.5f && p.goblin, "Pusucu values 40 / 20 / .68, heavy knock-down kept");
            var pounce = p.Find("pounce");
            Assert(pounce.kind == AttackKind.Pounce && pounce.damage == 22 && pounce.red && pounce.windup >= .45f && pounce.windup <= .6f && pounce.recovery == 1f && pounce.reach <= 0, "Pusucu pounce: 22, red, ~0.5 s warning, 1 s recovery, never picked on the ground");
            var daggers = p.Find("daggers");
            Assert(daggers.hits == 3 && daggers.damage == 7 && Mathf.Approximately(daggers.hitGap, .45f) && !daggers.red && daggers.then == "backstep" && p.Find("backstep").kind == AttackKind.Backstep, "Pusucu daggers: 3 x 7, gap .45, white, then a quick backstep");
        }

        // Gizli Pusucu: tünekte, karanlık ve silik, hedef alınamaz (kılıç, tabanca, doğrudan hasar); sayaçta ve haritada görünmez
        static void HiddenAmbusher(GameRoot root)
        {
            var w = AmbushArena(root, -49f, out var e); var pl = w.player;
            Assert(e != null && e.perched && e.perch == 2 && e.role == EnemyRole.Pusucu && Vector2.Distance(e.position, w.zone.perches[2]) < .001f, "Setup: the Pusucu waits at its perch");
            Assert(w.SpawnAmbusher(2) == null, "A perch holds one Pusucu");
            var body = e.view.root.GetComponent<SpriteRenderer>();
            Assert(body.color.a <= .55f && body.color.r <= .3f && body.color.g <= .3f && body.color.b <= .3f, "A hidden Pusucu is drawn dark and faint: " + body.color);
            Run(w, 2f);
            Assert(e.perched && e.position == w.zone.perches[2] && e.velocity == Vector2.zero && e.state != ActionState.Light, "A Pusucu waits without gravity and without moving: " + e.position);
            w.Damage(e, 20, 1, false, false, pl); w.Damage(e, 99, 1, true, true, pl);
            Assert(e.health == 40 && !e.Dead, "A hidden Pusucu takes no damage, health " + e.health);

            // Gerçek kılıç ve tabanca: yerdeki bir Pusucu'ya gizliyken vurmaz, gizli değilken vurur
            w = GoblinArena(root, Forest, EnemyRole.Pusucu, 1f, out var g);
            g.perched = true;
            Run(w, 1f, i => new InputFrame { light = i == 0 });
            Assert(g.health == 40, "A hidden Pusucu must not be hit by a sword swing, health " + g.health);
            w = GoblinArena(root, Forest, EnemyRole.Pusucu, 1.5f, out g);
            g.perched = true;
            Run(w, 1f, i => new InputFrame { shoot = i == 0 });
            Assert(g.health == 40, "A hidden Pusucu must not be hit by the pistol, health " + g.health);
            w = GoblinArena(root, Forest, EnemyRole.Pusucu, 1f, out g);
            Run(w, 1f, i => new InputFrame { light = i == 0 });
            Assert(g.health == 20, "Control: the same swing hits a Pusucu that is not hidden, health " + g.health);
            w = GoblinArena(root, Forest, EnemyRole.Pusucu, 1.5f, out g);
            Run(w, 1f, i => new InputFrame { shoot = i == 0 });
            Assert(g.health == 2, "Control: the pistol hits a Pusucu that is not hidden, health " + g.health);

            // Bölümün kendi pusucuları da tünekte doğar, tünek gerçekten pusu noktasıdır
            root.LoadZone(Forest, true); w = root.world;
            foreach (var a in w.enemies.FindAll(x => x.role == EnemyRole.Pusucu))
                Assert(a.perched && a.position == w.zone.perches[a.perch], "Zone " + Forest + " Pusucu waits at perch " + a.perch + ": " + a.position);
        }

        // Uyarı: oyuncu 2.5 birim içine girince gözler parlar ve hışırtı çalar; atlayıştan en az .45 sn önce, bu sürede gizli kalır
        static void Warning(GameRoot root)
        {
            var w = AmbushArena(root, 4f, out var e); var pl = w.player;
            var sounds = new List<string>(); w.sound = s => sounds.Add(s);
            Run(w, .6f);
            Assert(w.effects.EyeGlows == 0 && e.perched && e.attack == null, "No warning while the player is farther than 2.5 u (distance " + (e.position.x - pl.position.x) + ")");
            float glowAt = -1, leapAt = -1; float glowDistance = 0; bool stayedHidden = true; float healthAtGlow = 0;
            RunUntil(w, 5f, () =>
            {
                if (glowAt < 0 && w.effects.EyeGlows > 0)
                {
                    glowAt = w.clock; glowDistance = Mathf.Abs(e.position.x - pl.position.x); w.Damage(e, 20, 1, false, false, pl); healthAtGlow = e.health;
                }
                if (glowAt >= 0 && e.perched) stayedHidden &= e.health == 40;
                if (glowAt >= 0 && !e.perched) { leapAt = w.clock; return true; }
                return false;
            }, i => new InputFrame { move = -1 });
            Assert(glowAt > 0 && leapAt > 0, "The Pusucu never glowed and pounced (glow " + glowAt + ", leap " + leapAt + ")");
            Assert(glowDistance <= GameWorld.PerchTrigger + .1f && glowDistance > GameWorld.PerchTrigger - .2f, "The eyes glow as the player comes within 2.5 u, distance " + glowDistance);
            Assert(leapAt - glowAt >= .45f && leapAt - glowAt <= .6f, "The eye glow must come 0.45-0.6 s before the pounce, was " + (leapAt - glowAt));
            Assert(stayedHidden && healthAtGlow == 40, "The Pusucu stays hidden and untargetable during the warning");
            Assert(w.effects.EyeGlows == 1 && sounds.Contains("rustle"), "One eye glow and the rustle sound (glows " + w.effects.EyeGlows + ", sounds " + string.Join(",", sounds) + ")");
            Assert(!sounds.Contains("swing") && !sounds.Contains("heavy") || sounds.IndexOf("rustle") < sounds.FindIndex(s => s is "swing" or "heavy"), "The rustle comes before any attack sound");
        }

        // Atlayış: duran oyuncuya 22 (kırmızı, blok geçmez); kaçış ya da zıplama atlatır; ıskalayan çakılıp 1 sn açık kalır ve saldırmaz;
        // yere indikten sonra tünele dönmez
        static void PounceOutcomes(GameRoot root)
        {
            // Duran ve blok tutan oyuncu: kırmızı 22, blok kurtarmaz; Pusucu oyuncunun x'ine iner
            var w = AmbushArena(root, 1.4f, out var e); var pl = w.player; float pinned = pl.position.x;
            RunUntil(w, 3f, () => e.strike >= 0, i => { pl.position.x = pinned; return new InputFrame { block = true }; });
            Assert(e.strike >= 0 && e.grounded && Mathf.Abs(e.position.x - pinned) < .1f && Mathf.Abs(e.position.y - w.zone.floor) < .02f, "The Pusucu lands on the player's x on the ground: " + e.position);
            Assert(pl.health == pl.maxHealth - 22 && e.pounceHit, "A pounce deals 22 red damage through a block, health " + pl.health);
            Assert(Mathf.Abs((e.duration - e.stateTime) - .35f) < .02f, "After a hit the Pusucu recovers quickly: " + (e.duration - e.stateTime));

            // Kaçış: atlayış sırasında basılan kaçış (dokunulmazlık inişi karşılar) hasar yedirmez; kontrol: kaçışsız 22
            foreach (bool dodge in new[] { true, false })
            {
                w = AmbushArena(root, 1.4f, out e); pl = w.player; pinned = pl.position.x; bool pressed = false;
                RunUntil(w, 3f, () => e.strike >= 0, i =>
                {
                    pl.position.x = pinned;
                    bool press = dodge && !pressed && !e.perched && e.attack != null && e.stateTime >= .8f;
                    pressed |= press;
                    return new InputFrame { dodge = press, move = press ? 1 : 0 };
                });
                Assert(e.strike >= 0 && Mathf.Abs(e.position.x - pinned) < .1f, "Setup: the Pusucu landed on the pinned player (dodge " + dodge + ")");
                Assert(dodge ? pl.health == pl.maxHealth && !e.pounceHit : pl.health == pl.maxHealth - 22, "A dodge during the pounce must take no damage (dodge " + dodge + "), health " + pl.health);
                if (dodge) Assert(Mathf.Abs((e.duration - e.stateTime) - 1f) < .02f, "A dodged pounce is a miss: open for 1 s, " + (e.duration - e.stateTime));
            }

            // Zıplama: inişte yeterince yüksekteki oyuncu atlatır
            w = AmbushArena(root, 1.4f, out e); pl = w.player; pinned = pl.position.x; bool jumped = false;
            RunUntil(w, 3f, () => e.strike >= 0, i =>
            {
                pl.position.x = pinned;
                bool jump = !jumped && !e.perched && e.attack != null && e.stateTime >= .6f;
                jumped |= jump;
                return new InputFrame { jump = jump, jumpHeld = jumped };
            });
            Assert(e.strike >= 0 && pl.position.y - e.position.y > .9f && pl.health == pl.maxHealth, "A jump over the landing avoids the pounce: player height " + (pl.position.y - e.position.y) + ", health " + pl.health);

            // Iskalama: oyuncu uzaklaşınca Pusucu boş yere çakılır ve tam 1 sn açık kalır (saldırmaz); açıkken vurulabilir
            w = AmbushArena(root, 1.4f, out e); pl = w.player; float landedAt = -1, endedAt = -1; bool attackedWhileOpen = false;
            RunUntil(w, 4f, () =>
            {
                if (landedAt < 0 && e.strike >= 0) landedAt = w.clock;
                if (landedAt >= 0 && endedAt < 0)
                {
                    if (e.state != ActionState.Light) endedAt = w.clock;
                    else if (e.attack == null || e.attack.name != "pounce") attackedWhileOpen = true;
                }
                return endedAt > 0;
            }, i => new InputFrame { move = 1 });
            Assert(landedAt > 0 && endedAt > 0, "Setup: the missed pounce should crash and end (landed " + landedAt + ", ended " + endedAt + ")");
            Assert(pl.health == pl.maxHealth && !e.pounceHit && Mathf.Abs(e.position.x - pl.position.x) > .6f, "The pounce must miss a player who walked away, health " + pl.health);
            Assert(endedAt - landedAt >= .99f && endedAt - landedAt <= 1.03f, "A missed pounce leaves the Pusucu open for 1 s, was " + (endedAt - landedAt));
            Assert(!attackedWhileOpen, "The Pusucu must not attack during its 1 s recovery");

            w = AmbushArena(root, 1.4f, out e); pl = w.player;
            RunUntil(w, 4f, () => e.strike >= 0, i => new InputFrame { move = 1 });
            Run(w, .4f);
            w.Damage(e, 20, 1, false, false, pl);
            Assert(e.health == 20, "A crashed Pusucu can be hit during its recovery, health " + e.health);

            // Tünek tükenir ve bir daha dönülmez: sekiz saniye dövüşür, hiç tünekte ya da havada asılı kalmaz
            w = AmbushArena(root, 1.4f, out e); pl = w.player; pl.maxHealth = pl.health = 5000;
            bool back = false, left = false; var names = new HashSet<string>();
            Run(w, 10f, i =>
            {
                if (!e.perched) left = true;
                if (!e.perched && e.attack != null) names.Add(e.attack.name);
                if (left && (e.perched || e.grounded && e.position.y > w.zone.floor + .5f)) back = true;
                return new InputFrame();
            });
            Assert(left && !e.perched && !back, "A Pusucu never returns to the perch");
            Assert(Mathf.Abs(e.position.y - w.zone.floor) < .05f || e.state == ActionState.Dead, "The Pusucu fights on the ground: " + e.position);
            Assert(names.Contains("pounce") && (names.Contains("daggers") || w.player.health < 5000), "After landing it fights like an ordinary raider, attacks seen: " + string.Join(",", names));
            Assert(w.SpawnAmbusher(2) == null, "A spent perch (its Pusucu already left it) must not spawn another Pusucu");
            w.Damage(e, 5000, 1, true, true);
            Assert(e.Dead, "Setup: a 5000 hit kills the Pusucu, health " + e.health + " state " + e.state + " perched " + e.perched + " invincible " + e.invincible);
            int before = w.enemies.Count;   // bölgenin kendi Pusucu'ları sahnede kalır; yalnız yeni doğan sayılır
            Assert(w.SpawnAmbusher(2) == null && w.enemies.Count == before && w.enemies.FindAll(x => x.role == EnemyRole.Pusucu && x.perched && !x.Dead && x.perch == 2).Count == 0, "A killed Pusucu's perch never respawns it");
            w = AmbushArena(root, 1.4f, out e);   // tünek doluyken ikinci pusucu da doğmaz
            Assert(w.SpawnAmbusher(2) == null && w.SpawnAmbusher(7) == null && w.SpawnAmbusher(-1) == null, "An occupied or invalid perch spawns nothing");
        }

        // Yerdeki Pusucu: iki hançerle 3'lü kombo (7 + 7 + 7, vuruşlar >= .42 sn arayla, beyaz), ardından hızlı geri sıçrayış
        static void GroundFight(GameRoot root)
        {
            var w = GoblinArena(root, Forest, EnemyRole.Pusucu, 1.1f, out var e); var pl = w.player; var k = EnemyProfile.For(EnemyRole.Pusucu).Find("daggers");
            w.StartAttack(e, "daggers");
            var drops = new List<float>(); float last = pl.health; bool backstepped = false; float widest = 0;
            Run(w, k.Duration + .9f, i =>
            {
                if (pl.health < last) { drops.Add(w.clock); last = pl.health; }
                backstepped |= e.attack?.name == "backstep" && e.state == ActionState.Dodge;
                widest = Mathf.Max(widest, e.position.x - pl.position.x);
                return new InputFrame();
            });
            Assert(drops.Count == 3 && pl.health == pl.maxHealth - 21, "Daggers: 3 hits of 7, " + drops.Count + " hits, health " + pl.health);
            Assert(drops[1] - drops[0] >= .42f && drops[2] - drops[1] >= .42f, "Dagger hits must be at least 0.42 s apart: " + (drops[1] - drops[0]) + ", " + (drops[2] - drops[1]));
            Assert(backstepped && widest > 1.9f, "A quick backstep follows the combo (backstepped " + backstepped + ", gap " + widest + ")");
            w = GoblinArena(root, Forest, EnemyRole.Pusucu, 1.1f, out e);
            w.StartAttack(e, "daggers"); Run(w, k.Duration + .05f, i => new InputFrame { block = true });
            Assert(w.player.health == w.player.maxHealth, "White daggers are blocked, health " + w.player.health);
            // Kendiliğinden: tünekte değilse sıradan bir dövüşçü gibi yaklaşıp hançerle saldırır
            w = GoblinArena(root, Forest, EnemyRole.Pusucu, 4f, out e); e.intentTime = 0; w.player.maxHealth = w.player.health = 9999;
            var used = new HashSet<string>(); Run(w, 8f, i => { if (e.attack != null && e.stateTime < 1f / 60) used.Add(e.attack.name); return new InputFrame(); });
            Assert(used.Contains("daggers") && !used.Contains("pounce"), "A ground Pusucu fights with daggers and never pounces again: " + string.Join(",", used));
        }

        static void PotValues()
        {
            var p = EnemyProfile.For(EnemyRole.Comlekci);
            Assert(p.health == 35 && p.guard == 15 && p.speed == 1.6f && Mathf.Approximately(p.size, .68f) && p.heavyKnockdown == 1.5f && p.goblin, "Çömlekçi values 35 / 15 / 1.6 / .68, heavy knock-down kept");
            var pot = p.Find("firepot");
            Assert(pot.kind == AttackKind.Grenade && pot.red && pot.patchWidth == 2 && pot.patchLife == 4 && pot.patchDamage * 2 == 6, "firepot: red grenade arc, patch 2 wide, 4 s, 6 per second (3 per half second)");
            var smash = p.Find("potsmash");
            Assert(smash.kind == AttackKind.Melee && smash.damage == 10 && !smash.red && smash.patchWidth == 1 && Mathf.Approximately(smash.patchLife, .8f) && smash.reach <= 1.5f, "potsmash: close white hit, 10, flame 1 wide for 0.8 s");
        }

        static GameWorld.Projectile Fire(GameWorld w) => w.projectiles.Find(s => s.kind == GameWorld.ShotKind.Fire);

        // Çömlek: kavisli atış, düştüğü yer önceden işaretli; alev yerde, işaretli yerde, 2 geniş, 4 sn; içeride saniyede 6
        static void FirePot(GameRoot root)
        {
            var w = GoblinArena(root, Forest, EnemyRole.Comlekci, 6, out var e); var pl = w.player; var pot = EnemyProfile.For(EnemyRole.Comlekci).Find("firepot");
            w.StartAttack(e, "firepot"); Run(w, pot.windup + .1f);
            var mark = w.projectiles.Find(s => s.kind == GameWorld.ShotKind.VolleyMark); var flying = w.projectiles.Find(s => s.kind == GameWorld.ShotKind.Grenade);
            Assert(mark != null && flying != null, "The pot is in the air and its landing is marked");
            Assert(Mathf.Abs(mark.position.x - pl.position.x) < .01f && Mathf.Abs(mark.renderer.transform.localScale.x - 2f) < .01f && Mathf.Abs(flying.target.x - mark.position.x) < .01f, "The mark lies under the player and shows the 2 wide patch");
            float markX = mark.position.x; int flightFrames = 0;
            while (Fire(w) == null && flightFrames++ < 240) w.Simulate(1f / 120, new InputFrame(), true);
            var fire = Fire(w);
            Assert(fire != null, "The pot must leave a burning patch");
            Assert(Mathf.Abs(fire.position.x - markX) < .01f && Mathf.Abs(fire.position.y - w.zone.floor) < .01f && fire.width == 2 && fire.life > 3.9f && fire.life <= 4f, "The patch is on the ground at the marked spot, 2 wide, 4 s: " + fire.position + " " + fire.width + " " + fire.life);
            Assert(pl.health == pl.maxHealth - 10, "The landing pot deals 10, health " + pl.health);
            // Alevin içinde kalan oyuncu saniyede 6 yanar (yanık .5 sn'de bir, 3 hasar); ritim değişmez
            float last = pl.health; var times = new List<float>(); bool allThree = true;
            Run(w, 2.6f, i =>
            {
                if (pl.health < last) { allThree &= last - pl.health == 3; times.Add(w.clock); last = pl.health; }
                return new InputFrame();
            });
            Assert(times.Count >= 4 && allThree, "Standing in the patch burns 3 per tick, ticks " + times.Count);
            for (int i = 1; i < times.Count; i++) Assert(Mathf.Abs(times[i] - times[i - 1] - .5f) < .03f, "Burn ticks come every 0.5 s (6 per second): " + (times[i] - times[i - 1]));
            Run(w, 1.6f);
            Assert(Fire(w) == null, "The patch burns out after 4 s");

            // Çömlekçi ölse de havada kalan ve yerde yanan yağ sönmez
            w = GoblinArena(root, Forest, EnemyRole.Comlekci, 6, out e);
            w.StartAttack(e, "firepot"); Run(w, pot.windup + 1.1f);
            Assert(Fire(w) != null, "Setup: the patch burns");
            w.Damage(e, 5000, 1, true, true);
            Assert(w.projectiles.FindAll(s => s.kind == GameWorld.ShotKind.Fire && s.life > 0).Count == 2, "A dead Çömlekçi's oil keeps burning and his death patch lights too");

            // Kendiliğinden: uzaktan çömlek atar, yakında çömlekle vurur
            w = GoblinArena(root, Forest, EnemyRole.Comlekci, 6, out e); e.intentTime = 0; w.player.maxHealth = w.player.health = 9999;
            var used = new HashSet<string>(); Run(w, 10f, i => { if (e.attack != null && e.stateTime < 1f / 60) used.Add(e.attack.name); return new InputFrame(); });
            Assert(used.Contains("firepot"), "A free Çömlekçi throws fire pots, used " + string.Join(",", used));
            w = GoblinArena(root, Forest, EnemyRole.Comlekci, 1f, out e); e.intentTime = 0; w.player.maxHealth = w.player.health = 9999;
            used.Clear(); Run(w, 4f, i => { if (e.attack != null && e.stateTime < 1f / 60) used.Add(e.attack.name); return new InputFrame(); });
            Assert(used.Contains("potsmash"), "A Çömlekçi smashes a pot at a player right next to him, used " + string.Join(",", used));
        }

        // Yakın çömlek vuruşu: 10 (beyaz) ve kısa (0.8 sn) 1 genişlikte alev
        static void PotSmash(GameRoot root)
        {
            var k = EnemyProfile.For(EnemyRole.Comlekci).Find("potsmash");
            var w = GoblinArena(root, Forest, EnemyRole.Comlekci, 1.17f, out var e); var pl = w.player;
            w.StartAttack(e, "potsmash"); e.attackReady["potsmash"] = 999; Run(w, k.windup + k.active + .05f);
            Assert(pl.health == pl.maxHealth - 10, "Pot smash hits for 10, health " + pl.health);
            var fire = Fire(w);
            Assert(fire != null && fire.width == 1 && fire.life <= .8f && fire.life > .3f && Mathf.Abs(fire.position.y - w.zone.floor) < .01f, "The broken pot leaves a short flame, 1 wide: " + (fire == null ? "none" : fire.width + " " + fire.life));
            Run(w, 1.1f);
            Assert(e.health == e.maxHealth, "The Çömlekçi is not burned by his own smash flame, health " + e.health);
            Assert(Fire(w) == null, "The smash flame is gone after 0.8 s");
            Assert(pl.health >= pl.maxHealth - 13 && pl.health <= pl.maxHealth - 10, "Staying in the flame costs at most one more tick, health " + pl.health);
            w = GoblinArena(root, Forest, EnemyRole.Comlekci, 1.17f, out e);
            w.StartAttack(e, "potsmash"); Run(w, k.windup + k.active + .05f, i => new InputFrame { block = true });
            Assert(w.player.health >= w.player.maxHealth - 3, "A white pot smash is blocked (the 10 is not taken; the flame it leaves may still cost one 3 tick), health " + w.player.health);
        }

        // Çömlekçi ölünce çömlekler kırılır, yeri tutuşur (2.4 genişlik, 3 sn); bu ateş yanındaki goblini yakar, boss'u yakmaz;
        // 1. kısım (boss ateşi) düşmanı yakmaz
        static void DeathPatch(GameRoot root)
        {
            var w = GoblinArena(root, Forest, EnemyRole.Comlekci, 16, out var pot); var pl = w.player; float floor = w.zone.floor;
            pot.position.x = 20; pot.view.ResetContacts();
            var knife = w.Spawn(20.9f, floor, EnemyRole.Bicakci); knife.face = -1; knife.intentTime = 99; knife.view.ResetContacts();
            var boss = w.Spawn(21.2f, floor, EnemyRole.KaraDis, true); boss.intentTime = 99; boss.view.ResetContacts();
            var far = w.Spawn(24.5f, floor, EnemyRole.Bicakci); far.intentTime = 99; far.view.ResetContacts();
            Assert(Fire(w) == null, "Setup: no fire yet");
            w.Damage(pot, 5000, 1, true, true, pl);
            var patch = Fire(w);
            Assert(pot.Dead && patch != null && patch.width == 2.4f && patch.life > 2.9f && patch.life <= 3f && Mathf.Abs(patch.position.x - 20) < .05f && Mathf.Abs(patch.position.y - floor) < .01f,
                "The dead Çömlekçi's spot ignites: 2.4 wide, 3 s, on the ground: " + (patch == null ? "none" : patch.position + " " + patch.width + " " + patch.life));
            Run(w, .9f);
            int lost = Mathf.RoundToInt(knife.maxHealth - knife.health);
            Assert(lost >= 6 && lost % 3 == 0, "The death patch burns an adjacent Bıçakçı (6 per second), lost " + lost);
            Assert(knife.state != ActionState.Hurt && !knife.Dead, "Fire burns without hitstun: " + knife.state);
            Assert(boss.health == boss.maxHealth, "Goblin pot fire never burns a boss (gate keeper), health " + boss.health + "/" + boss.maxHealth);
            Assert(far.health == far.maxHealth, "Fire burns only inside the patch, a Bıçakçı 4.5 u away is untouched");
            Run(w, 2.4f);
            Assert(boss.health == boss.maxHealth, "The boss stays unburnt for the whole patch life");

            // Yanıkla ölen goblin sayılır (ödül, ölüm); ateş boss'a yetmez ama zayıf olanı bitirir
            w = GoblinArena(root, Forest, EnemyRole.Comlekci, 16, out pot); int before = w.kills;
            pot.position.x = 20; pot.view.ResetContacts();
            knife = w.Spawn(20.6f, floor, EnemyRole.Bicakci); knife.intentTime = 99; knife.health = 5; knife.view.ResetContacts();
            w.Damage(pot, 5000, 1, true, true, w.player); Run(w, 1.4f);
            Assert(knife.Dead && w.kills == before + 2, "A goblin burnt to death counts as a kill, kills " + (w.kills - before));

            // 1. kısım: boss ateşi (kaynağı Çömlekçi olmayan) düşmanı yakmaz
            w = GoblinArena(root, Forest, EnemyRole.Bicakci, 16, out knife);
            knife.position.x = 20; knife.view.ResetContacts();
            w.SpawnFireForTest(new Vector2(20, floor), 3, 4); Run(w, 1.5f);
            Assert(knife.health == knife.maxHealth, "Part-1 style fire still does not burn enemies, health " + knife.health);
        }

        // Sürü cesareti: yaşayan Kaba ya da Kırçıl 8 birim içindeyse sıradan goblinlerin saldırı beklemesi x0.75, hızı x1.15
        static void PackCourage(GameRoot root)
        {
            var w = GoblinArena(root, Forest, EnemyRole.Bicakci, 6, out var a); float floor = w.zone.floor;   // a: x = 10
            Actor Leader(EnemyRole role, float x) { var l = w.Spawn(x, floor, role); l.intentTime = 99; l.view.ResetContacts(); return l; }
            Assert(!w.Emboldened(a), "No leader: no courage");
            var kaba = Leader(EnemyRole.Kaba, 17.5f);
            Assert(w.Emboldened(a), "A Kaba 7.5 u away emboldens the pack");
            kaba.position.x = 18.1f; Assert(!w.Emboldened(a), "A Kaba 8.1 u away does not");
            kaba.position.x = 2f; Assert(w.Emboldened(a), "Either side counts: a Kaba 8 u to the left is in range");
            kaba.position.x = 17.9f;
            Assert(w.Emboldened(a), "Exactly 8 u (7.9) is within range");
            var kircil = Leader(EnemyRole.Kircil, 25f);
            Assert(w.Emboldened(a), "Kırçıl counts as a leader too"); w.Damage(kaba, 5000, 1, true, true, w.player);
            Assert(!w.Emboldened(a) && kaba.Dead, "A leader that is more than 8 u away or dead gives no courage");
            kircil.position.x = 17f; Assert(w.Emboldened(a), "Kırçıl 7 u away emboldens"); w.Damage(kircil, 5000, 1, true, true, w.player);
            Assert(!w.Emboldened(a), "A dead Kırçıl does not");

            // Yararlananlar: Okçu, Pusucu (yerde), Çömlekçi, Kalkanlı; yararlanmayanlar: liderlerin kendisi, Çatal, Kara Diş, insanlar, gizli Pusucu
            w = GoblinArena(root, Forest, EnemyRole.Bicakci, 6, out a); floor = w.zone.floor;
            var lead = w.Spawn(16f, floor, EnemyRole.Kaba); lead.intentTime = 99; lead.view.ResetContacts();
            foreach (var role in new[] { EnemyRole.ZehirliOkcu, EnemyRole.Pusucu, EnemyRole.Comlekci, EnemyRole.GoblinKalkanli })
            { var x = w.Spawn(9f, floor, role); x.intentTime = 99; Assert(w.Emboldened(x), role + " is part of the pack"); }
            foreach (var role in new[] { EnemyRole.Kaba, EnemyRole.Catal, EnemyRole.Nefer, EnemyRole.Spearman })
            { var x = w.Spawn(9f, floor, role); x.intentTime = 99; Assert(!w.Emboldened(x), role + " gets no pack courage"); }
            var gate = w.Spawn(9f, floor, EnemyRole.KaraDis, true); Assert(!w.Emboldened(gate), "Kara Diş, the boss, gets no pack courage");
            // Orman bölümünün 0 numaralı dalında kendi Pusucu'su bekler (uzağa alındı): dal boşaltılır
            foreach (var o in w.enemies) if (o.perched && o.perch == 0) { o.perched = false; o.perch = -1; }
            var hidden = w.SpawnAmbusher(0); Assert(!w.Emboldened(hidden), "A hidden Pusucu gets no pack courage");
            Assert(!w.Emboldened(lead), "A leader does not embolden himself");

            // Bekleme x0.75: aynı saldırının bekleme süresi liderle .6, lidersiz .8
            w = GoblinArena(root, Forest, EnemyRole.Bicakci, 1.5f, out a); floor = w.zone.floor;
            w.StartAttack(a, "stab"); float plain = a.attackReady["stab"] - w.clock;
            w = GoblinArena(root, Forest, EnemyRole.Bicakci, 1.5f, out a);
            var near = w.Spawn(12f, floor, EnemyRole.Kaba); near.intentTime = 99; near.view.ResetContacts();
            w.StartAttack(a, "stab"); float bold = a.attackReady["stab"] - w.clock;
            Assert(Mathf.Abs(plain - .8f) < .01f && Mathf.Abs(bold - .6f) < .01f, "Attack cooldown x0.75 near a leader: plain " + plain + ", bold " + bold);
            w = GoblinArena(root, Forest, EnemyRole.Bicakci, 1.5f, out a);
            near = w.Spawn(4 + 1.5f - 8.6f, floor, EnemyRole.Kaba); near.intentTime = 99; near.view.ResetContacts();
            w.StartAttack(a, "stab");
            Assert(Mathf.Abs(a.attackReady["stab"] - w.clock - .8f) < .01f, "Out of range (8.6 u): the cooldown is not shortened");

            // Hız x1.15: ilk saniyede aldığı yol (goblin liderden uzaklaşır; yol boyunca 8 birim içinde kalması için lider 5 birim yakında)
            float Walked(bool leader, float leaderGap)
            {
                var world = GoblinArena(root, Forest, EnemyRole.Bicakci, 6, out var g);
                if (leader) { var l = world.Spawn(10 + leaderGap, world.zone.floor, EnemyRole.Kaba); l.intentTime = 99; l.view.ResetContacts(); }
                float x0 = g.position.x; Run(world, 1f); return x0 - g.position.x;
            }
            float slow = Walked(false, 0), fast = Walked(true, 5f), outside = Walked(true, 8.6f);
            Assert(fast / slow > 1.1f && fast / slow < 1.19f, "Courage makes the pack move ~15% faster: " + slow + " -> " + fast + " (x" + fast / slow + ")");
            Assert(Mathf.Abs(outside - slow) < .02f, "Beyond 8 u the speed is unchanged: " + slow + " vs " + outside);
        }

        // Lider düşünce 10 birim içindeki sürü yeniden toplanır: .6 sn duraklar, 1.5 sn oyuncudan 2-3 birim uzaklaşır, sonra olağan davranışa döner;
        // kaçmaz, ekran dışına çıkmaz; menzil dışındakiler etkilenmez
        static void RegroupAfterLeader(GameRoot root)
        {
            foreach (var leaderRole in new[] { EnemyRole.Kaba, EnemyRole.Kircil })
            {
                var w = GoblinArena(root, Forest, EnemyRole.Bicakci, 6, out var a); var pl = w.player; float floor = w.zone.floor;
                pl.position = new Vector2(16, floor); pl.view.ResetContacts(); pl.maxHealth = pl.health = 9999;
                a.position = new Vector2(19, floor); a.face = -1; a.intentTime = 0; a.view.ResetContacts();
                var leader = w.Spawn(22.5f, floor, leaderRole); leader.intentTime = 99; leader.view.ResetContacts();
                var far = w.Spawn(8f, floor, EnemyRole.Bicakci); far.intentTime = 99; far.view.ResetContacts();
                float startGap = a.position.x - pl.position.x, farX = far.position.x;
                Assert(Mathf.Abs(leader.position.x - far.position.x) > GameWorld.RegroupRange, "Setup: the far goblin is beyond 10 u of the leader");
                w.Damage(leader, 5000, 1, true, true, pl);
                Assert(leader.Dead && a.regroup > 2f && far.regroup == 0, leaderRole + " fell: the near goblin regroups, the far one does not (" + a.regroup + " / " + far.regroup + ")");
                Assert(!w.Emboldened(a), "No leader left: no courage");

                float x0 = a.position.x; bool attacked = false; float widestMove = 0;
                Run(w, GameWorld.RegroupPause - .04f, i => { attacked |= a.attack != null; widestMove = Mathf.Max(widestMove, Mathf.Abs(a.position.x - x0)); return new InputFrame(); });
                Assert(!attacked && widestMove < .05f, "During the first 0.6 s the goblin pauses: moved " + widestMove);
                Assert(far.position.x - farX > .5f, "A goblin beyond 10 u keeps coming: moved " + (far.position.x - farX));
                float minGap = 99, maxGap = 0; bool faces = true;
                Run(w, GameWorld.RegroupRetreat + .1f, i =>
                {
                    attacked |= a.attack != null; faces &= a.face == -1;
                    float gap = a.position.x - pl.position.x; minGap = Mathf.Min(minGap, gap); maxGap = Mathf.Max(maxGap, gap); return new InputFrame();
                });
                float retreated = a.position.x - pl.position.x - startGap;
                Assert(!attacked, "The goblin does not attack while regrouping");
                Assert(retreated >= 2f && retreated <= 3f, "The goblin retreats 2-3 u from the player: " + retreated);
                Assert(faces && maxGap < 9 && a.position.x < w.zone.length, "It keeps facing the player and never flees off-screen: gap " + maxGap);
                Assert(a.regroup <= 0, "Regroup is over after about 2.1 s: " + a.regroup);
                float after = a.position.x;
                Run(w, 4f, i => { attacked |= a.attack != null; return new InputFrame(); });
                Assert(attacked || a.position.x < after - 1f, "After regrouping the goblin returns to normal behaviour (attacks or closes in)");
            }

            // Kontrol: lider ölmezse aynı goblin geri çekilmez, yaklaşır
            var c = GoblinArena(root, Forest, EnemyRole.Bicakci, 6, out var b); b.intentTime = 0; c.player.maxHealth = c.player.health = 9999;
            float bx = b.position.x; Run(c, 1.2f);
            Assert(bx - b.position.x > 1.5f, "Control: without a fallen leader the goblin closes in, moved " + (bx - b.position.x));
        }
    }
}
