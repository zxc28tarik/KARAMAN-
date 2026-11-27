using UnityEngine;

namespace KaramaniReborn
{
    // Düşman davranışı: mesafe, saldırı seçimi ve saldırının yürütülmesi. Değerler EnemyProfiles.cs'te.
    public sealed partial class GameWorld
    {
        // Aynı anda saldıran en çok düşman: insanlarda 2, goblinlerde (zayıf oldukları için) 3; iki taraf ayrı sayılır
        public const int MaxAttackers = 2, MaxGoblinAttackers = 3;
        // Pusucu: oyuncu yatayda bu kadar yaklaşınca gözleri parlar; sürü cesareti ve yeniden toplanma menzilleri (spec §2.2)
        public const float PerchTrigger = 2.5f, CourageRange = 8, RegroupRange = 10, RegroupPause = .6f, RegroupRetreat = 1.5f, RegroupSpeed = 1.7f;
        // İkili sırada ön, takılıp kalan arkayı (kenarda ya da uzun sendelemede) en çok bu kadar bekler
        public const float PairWaitMax = 1.5f;
        const float EnemyJumpSpeed = 8.4f;

        static bool IsLeader(Actor e) => !e.Dead && (e.role == EnemyRole.Kaba || e.role == EnemyRole.Kircil);

        // Sürüden sayılan goblin: sıradan olanlar; liderler (Kaba, Kırçıl), yarı-boss ve boss'lar sürü cesaretinden yararlanmaz
        static bool IsPack(Actor a)
        {
            var p = EnemyProfile.For(a.role);
            return !a.player && p.goblin && !p.halfBoss && !a.boss && a.role != EnemyRole.Kaba && a.role != EnemyRole.KaraDis && a.role != EnemyRole.RuhKurdu && a.role != EnemyRole.Domuz;
        }

        // Kaba cesaret bonusu almaz; şaman düşünce yaşayan diğer goblinler gibi yeniden toplanır.
        static bool Regroups(Actor a) => IsPack(a) || !a.player && !a.boss && a.role == EnemyRole.Kaba;

        // Sürü cesareti (spec §2.2): yaşayan bir lider (Kaba ya da Kırçıl) 8 birim içindeyse sürü daha sık (bekleme x0.75) ve daha hızlı (x1.15) saldırır
        public bool Emboldened(Actor a)
        {
            if (a.Dead || a.perched || !IsPack(a)) return false;
            foreach (var e in enemies) if (e != a && IsLeader(e) && Mathf.Abs(e.position.x - a.position.x) <= CourageRange) return true;
            return false;
        }

        // Lider düştü: 10 birim içindeki sürü yeniden toplanır (.6 sn duraklar, 1.5 sn oyuncudan geri çekilir); kaçmaz, gülmez
        void Regroup(Actor fallen)
        {
            foreach (var e in enemies)
                if (e != fallen && !e.Dead && !e.perched && Regroups(e) && Mathf.Abs(e.position.x - fallen.position.x) <= RegroupRange) e.regroup = RegroupPause + RegroupRetreat;
        }

        // Şu anda saldırı yürüten (hazırlık dahil) düşman sayısı (tüm düşmanlar)
        public int Attackers { get { int n = 0; foreach (var e in enemies) if (!e.Dead && e.attack != null && e.state == ActionState.Light) n++; return n; } }

        // Aynı tarafın (goblin ya da insan) saldıran sayısı; ruh kurtları sayılmaz (bekçilerin sırasını yemesin)
        public int AttackersOf(bool goblin)
        {
            int n = 0;
            foreach (var e in enemies) if (!e.Dead && e.attack != null && e.state == ActionState.Light && e.role != EnemyRole.RuhKurdu && EnemyProfile.For(e.role).goblin == goblin) n++;
            return n;
        }

        // Oyuncuya dönüş; kalkanlı yavaş döner (arkasına geçmek fırsattır)
        static void Face(Actor a, EnemyProfile p, float dx, float dt)
        {
            int want = dx > 0 ? 1 : -1;
            if (want == a.face) { a.turnTimer = 0; return; }
            if (p.turnDelay > 0 && (a.turnTimer += dt) < p.turnDelay) return;
            a.face = want; a.turnTimer = 0;
        }

        // Evre kapısı: phase 0 iki evrede, 1 / 2 yalnız o evrede
        public static bool Allowed(Actor a, EnemyAttack k) => k.phase == 0 || k.phase == a.phase;

        // Adıyla saldırı başlatır (testler ve zincirleme saldırılar için)
        public bool StartAttack(Actor a, string name)
        {
            var k = EnemyProfile.For(a.role).Find(name);
            if (k == null || !Allowed(a, k)) return false;
            Begin(a, k); return true;
        }

        void Begin(Actor a, EnemyAttack k)
        {
            var state = k.kind switch { AttackKind.Reload or AttackKind.Rest => ActionState.Shoot, AttackKind.Backstep or AttackKind.Teleport or AttackKind.Blink => ActionState.Dodge, _ => ActionState.Light };
            a.Enter(state, k.Duration); a.attack = k; a.combo = 1;
            // Kara Diş: yeni saldırı üst üste vuruş sayacını ve savuşturma izini siler; ışınlanmanın ardından ne geleceği bir sonraki seçime kalır
            a.hitStreak = 0; a.hitStreakTime = 0; a.wasParried = false; a.blinked = k.kind == AttackKind.Blink;
            // İkinci evrede bekleme x .6; saldırının kendi ikinci evre beklemesi varsa o (Kara Diş'in ışınlanması 2 sn)
            float wait = a.phase > 1 ? (k.phase2Cooldown > 0 ? k.phase2Cooldown : k.cooldown * .6f) : k.cooldown;
            a.attackReady[k.name] = clock + wait * (Emboldened(a) ? .75f : 1);
            if (a.role == EnemyRole.KaraDis) KaraDisBegins(a, k);
            if (k.kind is AttackKind.Teleport or AttackKind.Blink) a.invincible = k.Duration;
            if (k.kind == AttackKind.LeapOver)
            {
                // Oyuncunun üstünden arkasına; arkası sağlam değilse önüne iner; ikisi de sağlam değilse yerinde kalır
                float side = Mathf.Sign(player.position.x - a.position.x);
                float behind = player.position.x + side * k.landGap, front = player.position.x - side * k.landGap;
                if (Standable(behind, out _)) Leap(a, behind, k.active);
                else if (Standable(front, out _)) Leap(a, front, k.active);
            }
            if (k.kind == AttackKind.Charge)
            {
                // Hücum: oyuncunun 1 birim ötesine (sağlam zeminde kalarak); süre mesafeden, hazırlık ve toparlanma sabit
                float side = player.position.x >= a.position.x ? 1 : -1;
                // X atılışı (Kara Diş): kendinden dashThrough birim, oyuncunun içinden geçerek (sağlam zeminde, duvara girmeden)
                a.face = (int)side; a.chargeTo = k.dashThrough > 0 ? DashSpot(a, a.position.x + side * k.dashThrough) : ChargeSpot(a, player.position.x + side);
                a.chargeTime = Mathf.Max(.2f, Mathf.Abs(a.chargeTo - a.position.x) / ChargeSpeed);
                a.duration = k.windup + a.chargeTime + .05f + k.recovery;
            }
            if (k.kind == AttackKind.Pounce)
            {
                // Pusucu: gözler parlar ve hışırtı duyulur; bu uyarı hazırlık süresi (.5 sn) kadar sürer, kılıç parıltısı yok
                a.telegraphed = true;
                effects.EyeGlow(Eyes(a), a.face, k.windup); sound?.Invoke("rustle");
            }
            else if (k.spell) { effects.EyeGlow(Eyes(a), a.face, k.windup); sound?.Invoke("heavy"); }   // büyü: gözleri kızıl yanar
            else if (state == ActionState.Light && !k.Ranged) sound?.Invoke(k.heavy || k.red ? "heavy" : "swing");
        }

        // Hücum hızı ve çarpma menzili (Çatal)
        public const float ChargeSpeed = 12, ChargeHit = 1.3f, DismountGap = 1.5f;

        // Hücumun varış noktası: want'a doğru, kendi hizasındaki kesintisiz zeminin sonuna kadar (çukura inmez, boşluğu geçmez)
        float ChargeSpot(Actor a, float want)
        {
            float dir = Mathf.Sign(want - a.position.x), span = Mathf.Abs(want - a.position.x), best = a.position.x;
            if (dir == 0) return best;
            for (float d = .1f; ; d += .1f)
            {
                float step = Mathf.Min(d, span);
                if (!FloorAt(a.position.x + dir * step, a.position.y, out _) || InWall(a.position.x + dir * step, a.position.y, KinematicMotor.BodyHeight(a))) break;
                best = a.position.x + dir * step;
                if (step >= span) break;
            }
            return best;
        }

        // Gözlerin yeri: çizimin görünen boyunun üst kısmı (çömelmiş duruş sayfadan gelir); okunamıyorsa boydan
        Vector2 Eyes(Actor a)
        {
            float h = a.view.VisibleHeight;
            return a.position + new Vector2(a.face * .08f, float.IsNaN(h) ? 1.9f * a.size : h * .84f);
        }

        void TickEnemy(Actor a, float dt)
        {
            if (a.Dead) { SettleCorpse(a, dt); return; }
            if (!a.CanEngage(player.position.x) && a.state != ActionState.Hurt)
            { a.Enter(ActionState.Idle); a.attack = null; }
            var p = EnemyProfile.For(a.role);
            a.intentTime -= dt;
            if (a.perched) { TickPerched(a, p); return; }
            // Ömürlü çağrı (Ruh Kurdu): süresi dolunca dağılır (ölüm sayılmaz)
            if (a.lifeTime > 0 && (a.lifeTime -= dt) <= 0)
            { effects.GlowBurst(a.position + Vector2.up * .6f, new Color(.55f, .7f, 1f, .7f)); a.despawn = true; return; }
            if (a.bait && a.regroup <= 0 && TickBait(a, dt)) return;   // lider tepkisi bitince yem olağan yoluna döner
            if (p.phaseAt > 0 && a.phase == 1 && a.health <= a.maxHealth * p.phaseAt)
            {
                a.phase = 2; a.attackReady.Clear();   // evreye özel saldırılar (çağrı gibi) bu evrede yeniden açılır
                if (p.phase2Size > 0) a.size = p.phase2Size;   // Çatal binekten indi: boyu küçülür
                Notify((a.boss && zone.rooms == null ? zone.bossName : p.title).ToUpper(System.Globalization.CultureInfo.GetCultureInfo("tr-TR")) + " · İKİNCİ EVRE");
                if (p.phaseShift != null && StartAttack(a, p.phaseShift)) a.invincible = Mathf.Max(a.invincible, a.duration);
            }
            var k = a.attack;
            // Hazırlığın başında silahta parıltı: beyaz savuşturulabilir, kırmızı yalnız kaçışla atlatılır
            if (k != null && a.state == ActionState.Light && !a.telegraphed && a.stateTime >= k.windup * .25f)
            { a.telegraphed = true; effects.Glint(a.view.BladeTip, a.boss || p.halfBoss, k.red); }
            if (a.Locked && a.stateTime >= a.duration)
            {
                bool hurt = a.state == ActionState.Hurt;
                string next = hurt ? null : a.chain ?? k?.then;   // chain: çekme büyüsünün ardından gelen
                if (a.regroup > 0) next = null;   // eski vuruş tamamlanır; yeni kombo yerine bekleyen sürü tepkisi
                a.Enter(ActionState.Idle);
                if (next == null && !hurt && RestDue(a)) next = "rest";   // Kara Diş ikinci evrede 4-5 saldırıda bir nefeslenir
                if (next != null) { a.face = player.position.x > a.position.x ? 1 : -1; followUp = true; StartAttack(a, next); followUp = false; } else a.cooldown = (a.boss ? .46f : .7f) * (Emboldened(a) ? .75f : 1);
            }
            if (a.state == ActionState.Block && a.stateTime >= a.duration) a.Enter(ActionState.Idle);   // kalkan klibi bitti
            float dx = player.position.x - a.position.x, dist = Mathf.Abs(dx), height = Mathf.Abs(player.position.y - a.position.y);
            bool awake = !player.Dead && a.CanEngage(player.position.x) && dist < (p.wakeRange > 0 ? p.wakeRange : a.boss || p.halfBoss ? 10 : 8.6f) + (p.ranged ? 3 : 0);
            float vx = 0, speed = p.speed * (a.phase > 1 ? p.phase2Speed : 1) * (Emboldened(a) ? 1.15f : 1) * a.speedMul;
            var partner = p.pairGap > 0 ? PairPartner(a) : null;
            if (partner == null) a.pairWait = 0;
            if (!a.Locked && awake)
            {
                Face(a, p, dx, dt);
                // Açık: iksir içen, ağır vuruşunu ıskalayıp toparlanan ya da savuşturma penceresini ıskalayıp blokta kalan oyuncu
                bool opening = player.state == ActionState.Heal || player.state == ActionState.Heavy && player.Progress > .73f
                    || player.state == ActionState.Block && player.stateTime > .14f && player.stateTime < .5f;
                bool facing = dx * a.face > 0;
                bool regrouping = a.regroup > 0;   // lider düştü: saldırmaz
                var choice = !regrouping && facing && (a.intentTime <= 0 || opening) ? Choose(a, p, dist, height) : null;
                if (choice != null && a.intentTime > 0 && !choice.punish) choice = null;   // niyet dolmadan yalnız cezalandırma saldırıları açılır
                bool ready = a.cooldown <= 0 || opening && choice != null && choice.punish;
                // Arkasına dolanıp saplayan sıçrayış (then ile zincirli) sıra ister; yalnız üstünden aşan boss sıçrayışı muaf
                bool exempt = choice != null && (choice.kind is AttackKind.Backstep or AttackKind.Teleport or AttackKind.Blink or AttackKind.RockLeap or AttackKind.Rest || choice.kind == AttackKind.LeapOver && choice.then == null) || a.role == EnemyRole.RuhKurdu;
                bool slot = choice != null && (exempt || AttackersOf(p.goblin) < (p.goblin ? MaxGoblinAttackers : MaxAttackers));
                if (choice != null && ready && slot && attackDirector <= 0) { Begin(a, choice); attackDirector = .26f; a.cooldown = .8f; }
                else if (a.state == ActionState.Block) { }   // kalkan klibi (~.2 sn): yerinde siper alır; saldırı yine başlayabilir
                else if (regrouping)
                {
                    // Yeniden toplanma: önce duraklar, sonra yüzü oyuncuda geri çekilir (yaklaşık 2.5 birim); kenardan taşmaz
                    vx = a.regroup <= RegroupRetreat ? -a.face * RegroupSpeed : 0; a.state = vx != 0 ? ActionState.Move : ActionState.Idle;
                    a.regroup = Mathf.Max(0, a.regroup - dt);   // yalnız gerçekten uygulanan tepki süresi tükenir
                }
                else if (partner != null && PairHolds(a, p, partner, dt, speed, out float pairVx)) { vx = pairVx; a.state = pairVx != 0 ? ActionState.Move : ActionState.Idle; }
                else if (dist > p.keepMax) { vx = a.face * speed; a.state = ActionState.Move; }
                else if (dist < p.keepMin) { vx = -a.face * speed * .8f; a.state = ActionState.Move; }   // yüzü oyuncuda, geri çekilir
                else a.state = ActionState.Idle;
                if (vx != 0 && a.grounded && !GroundAhead(a, Mathf.Sign(vx) * .34f))
                {
                    // Önde boşluk: yakın dövüşçü oyuncuya doğruysa atlar; uzakçı yerini (platformunu) korur; değilse kenarda dur
                    if (!regrouping && !p.ranged && Mathf.Sign(vx) == a.face && dist > 2 && CanCrossGap(a, vx)) { a.velocity.y = EnemyJumpSpeed; a.grounded = false; a.view.ResetContacts(); }
                    else { vx = 0; a.state = ActionState.Idle; }
                }
                // Yanan ateş de kenar gibidir: ne yaklaşırken ne geri çekilirken içine yürünür
                if (vx != 0 && a.grounded && FireAhead(a, Mathf.Sign(vx) * .34f)) { vx = 0; a.state = ActionState.Idle; }
            }
            else a.turnTimer = 0;   // kilitliyken ya da uykudayken yarım kalan dönüş sayılmaz
            k = a.attack;
            // Betikli yay (Kara Diş'in üçgeni ve kaya sekmesi): yerçekimi ve çarpışma yerine yay
            if (a.arcTime > 0) { FollowArc(a, dt); return; }
            // Hücum (Çatal): hazırlıktan sonra varış noktasına sabit hızla koşar; son karede tam oraya oturur
            bool charging = k != null && k.kind == AttackKind.Charge && a.state == ActionState.Light && a.stateTime >= k.windup && a.stateTime <= k.windup + a.chargeTime + .05f;
            if (charging)
            {
                float left = (a.chargeTo - a.position.x) * a.face;
                vx = left <= 0 ? 0 : a.face * Mathf.Min(ChargeSpeed, left / dt);
            }
            if (k != null && (a.state is ActionState.Light or ActionState.Dodge) && k.dash != 0 && a.stateTime >= k.windup && a.stateTime <= k.windup + k.active)
            {
                vx = a.face * k.dash / Mathf.Max(.05f, k.active);
                if (a.grounded && !GroundAhead(a, Mathf.Sign(vx) * .34f)) vx = 0;   // atılış / geri sıçrama kenardan taşmaz
            }
            if (a.state == ActionState.Hurt) vx = a.knockback * (1 - a.Progress);
            // Sıçrayışta yatay hız korunur (havada yön değiştirmez)
            bool leaping = k != null && (k.kind is AttackKind.LeapOver or AttackKind.LeapSlam or AttackKind.Pounce or AttackKind.Dismount || k.leap > 0 && a.leapDone) && !a.grounded;
            if (charging) a.velocity.x = vx;
            else if (!leaping) a.velocity.x = Mathf.MoveTowards(a.velocity.x, vx, dt * (k != null && k.dash != 0 ? 80 : 24));
            bool airborne = !a.grounded;
            KinematicMotor.Step(a, zone, dt);
            // Sıçrayıştan inişte kaymaz: yere değdiği ilk karede yatay hız sıfırlanır
            if (airborne && a.grounded && k != null && (k.kind is AttackKind.LeapOver or AttackKind.LeapSlam or AttackKind.Pounce or AttackKind.Dismount || k.leap > 0)) a.velocity.x = 0;
        }

        // Pusuda bekleyen Pusucu: yerinde durur (yerçekimi yok). Oyuncu yatayda 2.5 birim içine girince atlayışı başlar;
        // ilk .5 sn gözler parlar (hâlâ gizli), sonra PerformAttack oyuncunun o anki x'ine atlatır
        void TickPerched(Actor a, EnemyProfile p)
        {
            a.velocity = Vector2.zero;
            if (a.attack != null || a.intentTime > 0 || player.Dead || AttackersOf(true) >= MaxGoblinAttackers || Mathf.Abs(player.position.x - a.position.x) > PerchTrigger || Mathf.Abs(player.position.y - a.position.y) > 6) return;
            a.face = player.position.x > a.position.x ? 1 : -1;
            Begin(a, p.Find("pounce"));
        }

        // Körlemesine çukura sıçramaz: aynı motor ve hızla karşıda gerçekten bir iniş bulunmalı.
        Actor jumpProbe;   // ana iş parçacığında sırayla kullanılan motor deneme gövdesi
        bool CanCrossGap(Actor a, float vx)
        {
            var probe = jumpProbe ??= new Actor();
            probe.position = a.position; probe.velocity = new Vector2(a.velocity.x, EnemyJumpSpeed); probe.grounded = false; probe.size = a.size; probe.dropTimer = 0;
            const float step = 1f / 60;
            for (int i = 0; i < 120; i++)
            {
                probe.velocity.x = Mathf.MoveTowards(probe.velocity.x, vx, 24 * step);
                KinematicMotor.Step(probe, zone, step);
                if (probe.grounded) return (probe.position.x - a.position.x) * Mathf.Sign(vx) > .34f && GroundAhead(probe, Mathf.Sign(vx) * .3f);
                if (probe.position.y < a.position.y - 2) return false;
            }
            return false;
        }

        // Atlayışın ineceği yer: oyuncunun x'inde, tüneğin altındaki ve oyuncunun yüksekliğine en yakın yüzey; x boşluktaysa
        // pusucuya doğru en yakın sağlam yer; hiçbiri yoksa tüneğin hemen altı
        Vector2 PounceSpot(Actor a)
        {
            float toward = a.position.x >= player.position.x ? 1 : -1;
            for (int i = 0; i <= 40; i++)
            {
                float x = player.position.x + toward * i * .05f, best = float.NaN;
                foreach (var s in zone.surfaces)
                {
                    if (x < s.left + .3f || x > s.right - .3f || s.y > a.position.y - 1) continue;
                    if (float.IsNaN(best) || Mathf.Abs(s.y - player.position.y) < Mathf.Abs(best - player.position.y)) best = s.y;
                }
                if (!float.IsNaN(best)) return new Vector2(x, best);
            }
            return new Vector2(a.position.x, GroundBelow(a.position));
        }

        // Atlayış: tünek bırakılır (bir daha dönülmez, tünek tükenir); k.active sürede iniş noktasına kavisle uçar
        void StartPounce(Actor a, EnemyAttack k)
        {
            a.perched = false; if (a.perch >= 0) spentPerches.Add(a.perch);
            a.face = player.position.x > a.position.x ? 1 : -1;
            var spot = PounceSpot(a);
            a.velocity = new Vector2((spot.x - a.position.x) / k.active, (spot.y - a.position.y) / k.active + 10 * k.active);
            a.grounded = false; a.view.ResetContacts();
            sound?.Invoke("heavy");
        }

        // Sıçrayış: time sn'de targetX'e aynı yüksekliğe iner (yerçekimi 20: dikey hız 10 x time)
        void Leap(Actor a, float targetX, float time)
        {
            a.velocity = new Vector2((targetX - a.position.x) / time, 10 * time); a.grounded = false; a.view.ResetContacts();
        }

        // İkili sıra eşi: aynı türden, yaşayan, oyuncunun aynı yanında ve en çok 3 birim yakında olan en yakın düşman
        Actor PairPartner(Actor a)
        {
            Actor best = null; float near = 3.0001f;
            foreach (var e in enemies)
            {
                if (e == a || e.Dead || e.role != a.role) continue;
                if ((e.position.x - player.position.x) * (a.position.x - player.position.x) <= 0) continue;   // oyuncu aralarında: ikili sıra bozulur
                float d = Mathf.Abs(e.position.x - a.position.x);
                if (d < near) { near = d; best = e; }
            }
            return best;
        }

        // İkili sıra: oyuncuya yakın olan ön, uzak olan arka. Arka, önün pairGap birim gerisinde (oyuncudan uzak yanda) aynı hızla durur;
        // ön, arka geride kalmışsa (fark .3'ten fazla) bekler, yani hiçbiri hattan çıkıp tek başına saldırmaya gitmez.
        // Arka takılıp kalırsa (kenarda ya da uzun sendelemede) ön en çok 1.5 sn bekler, sonra arka yetişene dek yalnız ilerler.
        // true: bu kare hareketi sıra belirler (hız vx); false: ön için olağan mesafe kuralları geçerlidir
        bool PairHolds(Actor a, EnemyProfile p, Actor partner, float dt, float speed, out float vx)
        {
            vx = 0;
            float own = Mathf.Abs(a.position.x - player.position.x), other = Mathf.Abs(partner.position.x - player.position.x);
            bool front = own < other || Mathf.Approximately(own, other) && a.id < partner.id;
            if (front)
            {
                if (Mathf.Abs(partner.position.x - a.position.x) - p.pairGap <= .3f) { a.pairWait = 0; return false; }
                a.pairWait += dt;
                return a.pairWait <= PairWaitMax;   // arka geride: bekle (en çok 1.5 sn)
            }
            a.pairWait = 0;
            float side = Mathf.Sign(a.position.x - player.position.x);
            float err = partner.position.x + side * p.pairGap - a.position.x;
            if (Mathf.Abs(err) > .08f) vx = Mathf.Sign(err) * speed;
            return true;
        }

        // Sıçrayışın ineceği yer: x sağlam değilse bosa doğru 1.5 birim içindeki en yakın sağlam nokta; yoksa NaN (sıçramaz)
        float LandingSpot(Actor a, float x)
        {
            float toward = Mathf.Sign(a.position.x - x);
            for (int i = 0; i <= 30; i++) { float at = x + toward * i * .05f; if (Standable(at, out _)) return at; }
            return float.NaN;
        }

        // Önünde (offset kadar ilerde, aynı zeminde) etkin bir ateş var mı; zaten ateşin içindeyse çıkışı engellenmez
        bool FireAhead(Actor a, float offset)
        {
            foreach (var s in projectiles)
            {
                if (s.kind != ShotKind.Fire || s.delay > 0 || s.life <= 0 || Mathf.Abs(s.position.y - a.position.y) > .6f) continue;
                float half = s.width * .5f;
                if (Mathf.Abs(a.position.x + offset - s.position.x) < half && Mathf.Abs(a.position.x - s.position.x) >= half) return true;
            }
            return false;
        }

        // Kan bağının menzili ve oranları (spec §4.1)
        public const float BondRange = 6, BondHeal = .25f, BondUrgent = .5f, BondNeed = .75f;

        // Kan bağının iyileştireceği goblinler: 6 birim içinde, yaşayan, gizli olmayan, kendisi ve ruh kurtları hariç
        bool BondTarget(Actor a, Actor e) =>
            e != a && !e.Dead && !e.perched && !e.player && e.role != EnemyRole.RuhKurdu && e.role != EnemyRole.Domuz && EnemyProfile.For(e.role).goblin && Vector2.Distance(e.position, a.position) <= BondRange;

        // Yakındaki canı eksik (yüzde 75'ten az) goblin sayısı; urgent: biri yarıdan az
        int HurtGoblins(Actor a, out bool urgent)
        {
            int n = 0; urgent = false;
            foreach (var e in enemies)
            {
                if (!BondTarget(a, e) || e.health >= e.maxHealth * BondNeed) continue;
                n++; if (e.health < e.maxHealth * BondUrgent) urgent = true;
            }
            return n;
        }

        // Köşeye sıkışma: oyuncu 1.2 içinde ve (oyuncuya dönük) şamanın arkası 2 birim içinde duvar, kenar ya da çukur
        public bool Cornered(Actor a)
        {
            if (!a.grounded || Mathf.Abs(player.position.x - a.position.x) > 1.2f) return false;
            float back = -a.face;
            foreach (var r in zone.walls)
            {
                if (a.position.y + 1 <= r.yMin || a.position.y >= r.yMax - .01f) continue;
                float gap = ((back > 0 ? r.xMin : r.xMax) - a.position.x) * back;
                if (gap >= -.3f && gap <= 2) return true;
            }
            for (float o = .5f; o <= 2.001f; o += .5f) if (!GroundAhead(a, back * o)) return true;
            return false;
        }

        // Mesafeye ve yüksekliğe uyan, beklemesi dolmuş saldırılardan biri; 'first' işaretli olan önceliklidir
        EnemyAttack Choose(Actor a, EnemyProfile p, float dist, float height)
        {
            if (a.role == EnemyRole.KaraDis) return ChooseKaraDis(a, p, dist, height);
            return ChooseFrom(a, p, dist, height, null);
        }

        EnemyAttack ChooseFrom(Actor a, EnemyProfile p, float dist, float height, System.Func<EnemyAttack, bool> allow)
        {
            EnemyAttack pick = null; int seen = 0;
            foreach (var k in p.attacks)
            {
                if (allow != null && !allow(k)) continue;
                if (!Fits(a, k, dist, height)) continue;
                if (k.kind == AttackKind.Heal)
                {
                    // Kan bağı: yakında canı eksik goblin yoksa seçilmez; canı yarıdan az olan varsa öncelikli
                    int need = HurtGoblins(a, out bool urgent);
                    if (need == 0) continue;
                    if (urgent) return k;
                }
                if (k.first) return k;
                if (rng.Next(++seen) == 0) pick = k;
            }
            return pick;
        }

        // Saldırı şu an seçilebilir mi: evre, mesafe, yükseklik, bekleme ve saldırıya özel koşullar
        bool Fits(Actor a, EnemyAttack k, float dist, float height)
        {
            if (!Allowed(a, k)) return false;
            if (k.grab && (player.Attacking || player.invincible > 0)) return false;   // yakalama yalnız boşta duran oyuncuya
            if (k.reach <= 0 || dist < k.minRange || dist > k.reach) return false;
            // Humbara da uzak saldırı yüksekliğiyle seçilir (platformdaki oyuncuya atılır); Ranged'e eklenmez, çünkü o savuruş sesini de belirler.
            // Kara Diş'in gök ateşi, üçgeni ve kaya sekmesi de öyle
            if (height > (k.Ranged || k.kind is AttackKind.Grenade or AttackKind.SkyFire or AttackKind.Triangle or AttackKind.RockLeap ? 3 : .8f)) return false;
            if (a.attackReady.TryGetValue(k.name, out float ready) && clock < ready) return false;
            if (k.cornered && !Cornered(a)) return false;
            if (k.kind == AttackKind.RockLeap && float.IsNaN(RockFor(a).x)) return false;   // yakında sıçrama kayası yok
            if (k.dashThrough > 0 && !DashPasses(a, k)) return false;   // atılış oyuncunun arkasına varamıyor (duvar ya da çukur)
            return true;
        }

        // Etkin pencere: her vuruşun ilk .12 sn'si; vuruş anları (hitTimes) verilmişse eşit aralık yerine onlar
        static bool InStrike(Actor a, out int strike)
        {
            var k = a.attack; float t = a.stateTime - k.windup;
            if (k.hitTimes != null)
            {
                strike = 0; while (strike + 1 < k.hitTimes.Length && t >= k.hitTimes[strike + 1]) strike++;
                return t >= 0 && t <= k.active && t - k.hitTimes[strike] < .12f;
            }
            strike = k.hits > 1 ? Mathf.Clamp(Mathf.FloorToInt(t / k.hitGap), 0, k.hits - 1) : 0;
            if (t < 0 || t > k.active) return false;
            return k.hits <= 1 || t - strike * k.hitGap < Mathf.Min(.12f, k.hitGap);
        }

        void PerformAttack(Actor a)
        {
            var k = a.attack;
            if (k == null || a.Dead || a.state == ActionState.Hurt) return;
            switch (k.kind)
            {
                case AttackKind.Melee: case AttackKind.Slam:
                    // Sıçrayarak gelen saldırı: hazırlığın son leapTime saniyesinde oyuncunun ~1 birim yanına iner (çukura ve oyuncunun ötesine değil)
                    if (k.lastRed) StormGlint(a, k);   // pala fırtınası: kırmızı son vuruştan önce kızıl parıltı
                    if (k.leap > 0 && !a.leapDone && a.state == ActionState.Light && a.stateTime >= k.windup - k.leapTime)
                    {
                        a.leapDone = true;
                        float gap = (player.position.x - a.position.x) * a.face, travel = Mathf.Min(k.leap, gap - 1f);
                        if (travel > .05f && GroundAhead(a, a.face * travel)) Leap(a, a.position.x + a.face * travel, k.leapTime);
                    }
                    if (a.state != ActionState.Light || !InStrike(a, out int strike)) return;
                    // Yanan sancak: savuruşun ilk etkin anında önüne (boss'un zemininde) kısa ömürlü ateş bırakır
                    if (k.patchLife > 0 && !a.attackConnected)
                    { a.attackConnected = true; SpawnFire(new Vector2(a.position.x + a.face * k.reach * .5f, a.position.y), k.patchWidth, k.patchLife, k.patchDamage, a); }
                    if (strike != a.strike) { a.strike = strike; a.hitTargets.Clear(); }
                    if (a.hitTargets.Contains(player.id) || !MeleeReach(a, k)) return;
                    a.hitTargets.Add(player.id);
                    // Yere vurma halkası: arkadaki oyuncu da dışa (kendi tarafına) itilir
                    int dir = k.kind == AttackKind.Slam ? (int)Mathf.Sign(player.position.x - a.position.x) : a.face;
                    bool avoided = player.invincible > 0;   // kaçışın dokunulmazlığı itmeyi de önler
                    float before = player.health;
                    // Son vuruşu kırmızı olan saldırı (pala fırtınası): son vuruş damage2 hasarlı ve blokla durmaz
                    bool lastRed = k.lastRed && strike == (k.hitTimes?.Length ?? k.hits) - 1;
                    Damage(player, lastRed ? k.damage2 : k.damage, dir, k.heavy, false, a, -1, k.red || lastRed);
                    // Savrulma yalnız gerçek isabette (can düştüyse): blok, savuşturma ya da dokunulmazlık savurmaz
                    if (k.push > 0 && player.health < before && player.state == ActionState.Hurt) player.knockback = dir * k.push;
                    // Kalkanla itme: blok ya da savuşturma da olsa geri iter ve dayanıklılığı düşürür
                    if (!avoided && !player.Dead && k.pushBack > 0) { player.pushTime = .2f; player.pushSpeed = dir * k.pushBack / .2f; }
                    if (!avoided && !player.Dead && k.staminaDrain > 0) { player.stamina = Mathf.Max(0, player.stamina - k.staminaDrain); player.staminaDelay = .7f; }
                    return;
                case AttackKind.LeapSlam:
                    // Hazırlık bitince oyuncunun bulunduğu yere (sağlam değilse bosa doğru en yakın sağlam yere) sıçrar;
                    // iniş yeri yoksa yerinde çakılır. Yere değdiği an çevresine kırmızı çakılma
                    if (a.state != ActionState.Light) return;
                    if (!a.attackConnected && a.stateTime >= k.windup)
                    {
                        a.attackConnected = true; float spot = LandingSpot(a, player.position.x);
                        if (!float.IsNaN(spot)) Leap(a, spot, .8f);
                        return;
                    }
                    if (a.attackConnected && a.strike < 0 && a.grounded && a.stateTime > k.windup + .1f)
                    {
                        a.strike = 0; effects.cameraShake = Mathf.Max(effects.cameraShake, .12f);
                        effects.GlowBurst(a.position + Vector2.up * .3f, new Color(1, .8f, .55f));
                        if (Mathf.Abs(player.position.x - a.position.x) <= k.radius && Mathf.Abs(player.position.y - a.position.y) < 1.2f)
                            Damage(player, k.damage, (int)Mathf.Sign(player.position.x - a.position.x), true, false, a, -1, k.red);
                    }
                    return;
                case AttackKind.LeapOver:
                    return;
                case AttackKind.Charge:
                {
                    // Koşarken oyuncuya değerse bir kez vurur (kırmızı: kaçış ya da zıplama atlatır); yüksekte zıplayan oyuncu altından geçilir
                    if (a.state != ActionState.Light || a.stateTime < k.windup || a.stateTime > k.windup + a.chargeTime + .1f || a.hitTargets.Contains(player.id)) return;
                    if (Mathf.Abs(player.position.x - a.position.x) > (k.hitReach > 0 ? k.hitReach : ChargeHit) || Mathf.Abs(player.position.y - a.position.y) > 1.2f) return;
                    a.hitTargets.Add(player.id);
                    float hp0 = player.health;
                    Damage(player, k.damage, a.face, k.heavy, false, a, -1, k.red);
                    if (k.push > 0 && player.health < hp0 && player.state == ActionState.Hurt) player.knockback = a.face * k.push;
                    return;
                }
                case AttackKind.Pounce:
                    if (a.state != ActionState.Light) return;
                    if (!a.attackConnected)
                    {
                        if (a.stateTime >= k.windup) { a.attackConnected = true; StartPounce(a, k); }   // uyarı bitti
                        return;
                    }
                    if (a.strike >= 0 || !a.grounded) return;   // havada uçuyor ya da yere çakılıp toparlanıyor
                    // İniş: oyuncunun x'ine (yatayda .6 içinde) ve ayakları Pusucu'nun hizasında ya da altındaysa vurur (kırmızı: yalnız
                    // kaçışın dokunulmazlığı ya da yeterince yüksek bir zıplama atlatır). Ayakları .9'dan fazla yukarıdaysa üstünden aşmıştır
                    a.strike = 0;
                    float rise = player.position.y - a.position.y;
                    if (Mathf.Abs(player.position.x - a.position.x) < .6f && rise < .9f && rise > -1.9f)
                    {
                        float healthBefore = player.health;
                        Damage(player, k.damage, a.position.x <= player.position.x ? 1 : -1, k.heavy, false, a, -1, k.red);
                        a.pounceHit = player.health < healthBefore;
                    }
                    // Yere çakılma: ıskaladıysa (vurmadıysa) recovery (1 sn) boyunca açık kalır ve saldırmaz; vurduysa kısa toparlanır
                    a.duration = a.stateTime + (a.pounceHit ? .35f : k.recovery);
                    effects.Dust(a.position, a.face); effects.Dust(a.position, -a.face); effects.cameraShake = Mathf.Max(effects.cameraShake, .05f); sound?.Invoke("land");
                    return;
                case AttackKind.Pull when k.spell:
                    PullSpell(a, k);
                    return;
                case AttackKind.Triangle:
                    TickTriangle(a, k);
                    return;
                case AttackKind.RockLeap:
                    TickRockLeap(a, k);
                    return;
                case AttackKind.Blink:
                    if (a.stateTime >= k.windup && !a.attackConnected) { a.attackConnected = true; Blink(a, k); }
                    return;
                case AttackKind.Pull:
                {
                    if (a.state != ActionState.Light || !InStrike(a, out _) || a.hitTargets.Contains(player.id)) return;
                    float d = (player.position.x - a.position.x) * a.face;
                    if (d < -.2f || d > k.reach || Mathf.Abs(player.position.y - a.position.y) > 1.2f) return;
                    a.hitTargets.Add(player.id);
                    float hpBefore = player.health;
                    Damage(player, k.damage, a.face, false, false, a, -1, k.red);
                    // Kanca yalnız gerçekten tuttuysa (can düştüyse; blok, savuşturma ya da dokunulmazlık değilse) ayağının dibine çeker
                    if (player.health < hpBefore && !player.Dead) { player.pushTime = .25f; player.pushSpeed = -a.face * Mathf.Max(0, d - 1.1f) / .25f; }
                    return;
                }
                case AttackKind.Teleport:
                    if (a.stateTime >= k.windup && !a.attackConnected) { a.attackConnected = true; Teleport(a, k); }
                    return;
                case AttackKind.Reload: case AttackKind.Backstep:
                    return;
                default:   // mermi ve büyüler: hazırlık bittiği an bir kez
                    if (a.state == ActionState.Light && a.stateTime >= k.windup && !a.attackConnected) { a.attackConnected = true; Release(a, k); }
                    return;
            }
        }

        void Release(Actor a, EnemyAttack k)
        {
            Vector2 hand = a.position + new Vector2(a.face * .5f, 1.35f * a.size);
            Vector2 chest = player.position + Vector2.up * 1.2f;
            switch (k.kind)
            {
                case AttackKind.Bullet: case AttackKind.Arrow:
                {
                    float speed = k.kind == AttackKind.Bullet ? 22 : 13;
                    Vector2 aim = chest - hand, velocity = aim.x * a.face > 0 ? aim.normalized * speed : Vector2.right * a.face * speed;
                    AddShot(k.kind == AttackKind.Bullet ? ShotKind.Bullet : ShotKind.Arrow, hand, velocity, 1.4f, k, a);
                    sound?.Invoke("shot"); effects.GlowBurst(hand, new Color(1, .62f, .25f, .65f));
                    // Tüfek boş kalır: doldurma bölünse de atış + toparlanma + doldurma süresi dolmadan yeniden nişan alınmaz
                    var reload = k.then != null ? EnemyProfile.For(a.role).Find(k.then) : null;
                    if (k.kind == AttackKind.Bullet && reload != null) a.attackReady[k.name] = clock + k.active + k.recovery + reload.Duration;
                    break;
                }
                case AttackKind.Volley:
                {
                    // Düşeceği yer önceden kırmızı işaretle belli olur; oklar .8 sn sonra yukarıdan iner
                    float x = player.position.x, y = player.position.y;
                    AddShot(ShotKind.VolleyMark, new Vector2(x, y + .05f), Vector2.zero, .8f + 5f / 16 + .05f, k, a);   // işaret oklar inene dek görünür kalır
                    for (int i = -1; i <= 1; i++) AddShot(ShotKind.VolleyArrow, new Vector2(x + i * .8f, y + 5), new Vector2(0, -16), 5f / 16 + .05f, k, a, .8f);
                    break;
                }
                case AttackKind.FlameWave:
                {
                    // Yerde ilerleyen kara alev; ikinci evrede yarım saniye arayla iki dalga
                    Vector2 start = new Vector2(a.position.x + a.face * .6f, a.position.y);
                    int waves = a.phase > 1 ? 2 : 1;
                    for (int i = 0; i < waves; i++) AddShot(ShotKind.Wave, start, new Vector2(a.face * 6, 0), 2, k, a, i * .5f);
                    break;
                }
                case AttackKind.Orbs:
                    for (int i = 0; i < 3; i++) AddShot(ShotKind.Orb, hand + new Vector2(0, .4f * (i - 1)), new Vector2(a.face * (1 + i * .4f), .6f * (i - 1)), 4, k, a);
                    break;
                case AttackKind.Curse:
                    CastCurse(a, k);
                    // İkinci evre: ikinci lanet .6 sn sonra, o anki oyuncu yerinde (vuruşları .6 sn arayla: dokunulmazlıktan sonra)
                    if (a.phase > 1) AddShot(ShotKind.CurseCall, a.position, Vector2.zero, 1, k, a, CurseGap);
                    break;
                case AttackKind.Heal:
                    foreach (var e in enemies)
                    {
                        if (!BondTarget(a, e)) continue;
                        e.health = Mathf.Min(e.maxHealth, e.health + e.maxHealth * BondHeal);
                        effects.GlowBurst(e.position + Vector2.up * 1.1f * e.size, new Color(.85f, .1f, .12f));
                    }
                    effects.GlowBurst(a.position + Vector2.up * 1.4f, new Color(.85f, .1f, .12f));
                    break;
                case AttackKind.Summon when k.summon == EnemyRole.RuhKurdu:
                    // Ruh kurtları: iki yanında, kendi hizasındaki zeminde; ikinci evrede x1.3 hızlı
                    for (int i = 0; i < k.summonCount; i++)
                    {
                        float x = a.position.x + (i % 2 == 0 ? -1.3f : 1.3f) * (1 + i / 2);
                        if (!FloorAt(x, a.position.y, out float y)) { x = a.position.x; y = a.position.y; }
                        spawnQueue.Add((new Vector2(x, y), k.summon, a.phase > 1 ? WolfBoost : 1));
                    }
                    break;
                case AttackKind.Summon:
                    // Sancağı diker: iki yanında, yalnız sağlam zeminde birer nefer; döngü bitince doğarlar
                    for (int i = 0; i < k.summonCount; i++)
                    {
                        float x = a.position.x + (i % 2 == 0 ? -2.2f : 2.2f) * (1 + i / 2);
                        if (Standable(x, out float y)) spawnQueue.Add((new Vector2(x, y), k.summon, 1));
                    }
                    break;
                case AttackKind.Rage:
                    effects.GlowBurst(a.position + Vector2.up * 1.4f, new Color(1, .35f, .15f));
                    break;
                case AttackKind.SkyFire:
                    CastSkyFire(a, k);
                    break;
                case AttackKind.Dismount:
                {
                    // Çatal binekten atlar: domuzun 1.5 birim yanına (önce oyuncu yanına, olmazsa öbür yana; ikisi de sağlam değilse yerinde);
                    // domuz bulunduğu yerde ayrı bir düşman olarak doğar
                    var from = a.position; float side = player.position.x >= a.position.x ? 1 : -1, land = a.position.x;
                    foreach (float s in new[] { side, -side })
                        if (FloorAt(a.position.x + s * DismountGap, a.position.y, out _)) { land = a.position.x + s * DismountGap; break; }
                    spawnQueue.Add((from, EnemyRole.Domuz, 1));
                    if (land != a.position.x) Leap(a, land, k.active);
                    effects.GlowBurst(from + Vector2.up * .8f, new Color(.8f, .65f, .45f, .7f)); effects.Dust(from, 1); effects.Dust(from, -1);
                    break;
                }
                case AttackKind.Grenade:
                {
                    // Kavisli atış: .9 sn'de oyuncunun altındaki zemine düşer (zıplayan oyuncunun havadaki yerine değil);
                    // düşeceği yer önceden kızıl işaretli; işaret, patlama ve ateş bu yeri kullanır
                    const float flight = .9f;
                    Vector2 target = new Vector2(player.position.x, GroundBelow(player.position));
                    var mark = AddShot(ShotKind.VolleyMark, target + Vector2.up * .05f, Vector2.zero, flight, k, a);
                    mark.renderer.transform.localScale = new Vector3(Mathf.Max(1.6f, k.patchWidth), .35f, 1);
                    var v = new Vector2((target.x - hand.x) / flight, (target.y - hand.y) / flight + 10 * flight);
                    var pot = AddShot(ShotKind.Grenade, hand, v, flight, k, a); pot.target = target; pot.attack = k;
                    break;
                }
                case AttackKind.ArenaFire:
                {
                    // Arenanın yarısı tutuşur: boss'un arkası (home+1.5 … +7) ve giriş yanı (home-8 … -5); ortada dar alan kalır.
                    // Ateş .8 sn önce kızıl işaretle belli olur. Çıkış (x > zone.length - 3) hiç tutuşmaz: şerit zone.length - 3.5'te biter
                    (float from, float to)[] spans = { (a.home + 1.5f, a.home + 7), (a.home - 8, a.home - 5) };
                    foreach (var (from, end) in spans)
                    {
                        float to = Mathf.Min(end, zone.length - 3.5f);
                        if (to <= from) continue;
                        var at = new Vector2((from + to) * .5f, zone.floor); float width = to - from;
                        var mark = AddShot(ShotKind.VolleyMark, at + Vector2.up * .05f, Vector2.zero, .8f, k, a);
                        mark.renderer.transform.localScale = new Vector3(width, .35f, 1);
                        SpawnFire(at, width, 999, k.patchDamage, a, .8f);
                    }
                    break;
                }
            }
        }

        // Kara lanet (spec §4.1): oyuncunun altındaki zeminde kırmızı işaret, CurseDelay sonra halka yükselir
        public const float CurseDelay = .8f, CurseGap = .6f, CurseRise = .35f, WolfBoost = 1.3f, WolfLife = 6;

        void CastCurse(Actor a, EnemyAttack k)
        {
            var at = new Vector2(player.position.x, GroundBelow(player.position));
            var mark = AddShot(ShotKind.VolleyMark, at + Vector2.up * .05f, Vector2.zero, CurseDelay, k, a);
            mark.renderer.transform.localScale = new Vector3(k.radius * 2, .35f, 1);
            var thorn = AddShot(ShotKind.Thorn, at, Vector2.zero, CurseRise, k, a, CurseDelay);
            thorn.renderer.transform.localScale = new Vector3(k.radius * 2, 1.1f, 1);
        }

        // Duman olup oyuncunun arkasına, olmazsa uzağa geçer; yalnız sağlam (tek yönlü olmayan) zemine iner
        void Teleport(Actor a, EnemyAttack k)
        {
            var smoke = k.far ? new Color(.78f, .76f, .68f) : new Color(.35f, .1f, .45f);   // kemik sisi açık, büyücünün dumanı mor
            effects.GlowBurst(a.position + Vector2.up, smoke);
            float away = -Mathf.Sign(player.position.x - a.position.x);
            if (k.far)
            {
                // Kemik sisi: sisle kaybolup uzakta belirir; yalnız kendi hizasındaki sağlam zemine (duvar üstüne ya da çukura değil)
                float[] far = { a.position.x + away * 6, a.position.x + away * 4, player.position.x - away * 5, a.position.x + away * 2.5f };
                foreach (float x in far)
                    if (FloorAt(x, a.position.y, out float y)) { a.position = new Vector2(x, y); a.velocity = Vector2.zero; a.view.ResetContacts(); break; }
            }
            else
            {
                float[] options = { player.position.x - player.face * 2.2f, a.position.x + away * 5, player.position.x + player.face * 3 };
                foreach (float x in options)
                    if (Standable(x, out float y)) { a.position = new Vector2(x, y); a.velocity = Vector2.zero; a.view.ResetContacts(); break; }
            }
            a.face = player.position.x > a.position.x ? 1 : -1;
            effects.GlowBurst(a.position + Vector2.up, smoke);
        }

        // x'te, verilen yüksekliğe (.3 içinde) yakın, sağlam (tek yönlü olmayan) zemin
        bool FloorAt(float x, float near, out float y)
        {
            foreach (var s in zone.surfaces) if (!s.oneWay && x >= s.left + .3f && x <= s.right - .3f && Mathf.Abs(s.y - near) < .3f) { y = s.y; return true; }
            y = 0; return false;
        }

        bool Standable(float x, out float y)
        {
            foreach (var s in zone.surfaces) if (!s.oneWay && x >= s.left + .3f && x <= s.right - .3f) { y = s.y; return true; }
            y = 0; return false;
        }

        // Bir noktanın altındaki zemin: o x'te, noktanın hizasında ya da altındaki en yüksek yüzey (tek yönlü platform da); yoksa bölüm zemini
        float GroundBelow(Vector2 at)
        {
            float best = float.NegativeInfinity;
            foreach (var s in zone.surfaces) if (at.x >= s.left && at.x <= s.right && s.y <= at.y + .05f && s.y > best) best = s.y;
            return float.IsNegativeInfinity(best) ? zone.floor : best;
        }

        // Arayüzün can çubuğu: yakındaki boss ya da yarı-boss; mühürlü bekçi odasında uzaklık ne olursa olsun bekçi
        public Actor BarTarget
        {
            get
            {
                if (Sealed) foreach (var e in enemies) if (e.boss && !e.Dead) return e;
                Actor best = null; float near = 9;
                foreach (var e in enemies)
                {
                    if (e.Dead || !(e.boss || EnemyProfile.For(e.role).halfBoss)) continue;
                    float d = Mathf.Abs(e.position.x - player.position.x); if (d < near) { near = d; best = e; }
                }
                return best;
            }
        }

        Projectile AddShot(ShotKind kind, Vector2 position, Vector2 velocity, float life, EnemyAttack k, Actor source, float delay = 0)
        {
            var (sprite, color, scale) = kind switch
            {
                ShotKind.Bullet => (ArtLibrary.White, new Color(1, .86f, .55f), new Vector3(.32f, .035f, 1)),
                ShotKind.Arrow or ShotKind.VolleyArrow => (ArtLibrary.White, new Color(.7f, .59f, .43f), new Vector3(.36f, .03f, 1)),
                ShotKind.VolleyMark => (ArtLibrary.Glow, new Color(1, .15f, .1f, .55f), new Vector3(2.2f, .35f, 1)),
                ShotKind.Wave => (ArtLibrary.Glow, new Color(.3f, .02f, .08f, .9f), new Vector3(.7f, 1.1f, 1)),
                ShotKind.Thorn => (ArtLibrary.Glow, new Color(.1f, 0, .12f, .95f), new Vector3(3, 1.1f, 1)),
                ShotKind.Grenade => (ArtLibrary.Glow, new Color(.55f, .35f, .2f, 1), new Vector3(.3f, .3f, 1)),
                ShotKind.Fireball => (ArtLibrary.Glow, new Color(1, .45f, .12f, .95f), new Vector3(.55f, .55f, 1)),
                _ => (ArtLibrary.Glow, new Color(.55f, .1f, .8f, .9f), new Vector3(.45f, .45f, 1)),
            };
            var sr = ArtLibrary.Draw(kind.ToString(), sprite, actorsRoot, position, 170, color);
            sr.transform.localScale = scale;
            if (kind is ShotKind.Bullet or ShotKind.Arrow or ShotKind.VolleyArrow)
                sr.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg);
            sr.enabled = delay <= 0;
            var shot = new Projectile { kind = kind, position = position, velocity = velocity, life = life, delay = delay, damage = k.damage, red = k.red, renderer = sr, source = source, attack = k };
            projectiles.Add(shot); return shot;
        }

        bool MeleeReach(Actor a, EnemyAttack k)
        {
            float d = (player.position.x - a.position.x) * a.face;
            float r = k.hitReach > 0 ? k.hitReach : k.reach;
            // Yükselen kesik: önündeki ve üstündeki oyuncuya (üstünden aşmaya çalışan da) yukarı doğru
            if (k.above) { float up = player.position.y - a.position.y; return d >= -.4f && d <= r + .23f && up > -.2f && up < 3.2f; }
            if (Mathf.Abs(player.position.y - a.position.y) > 1.2f) return false;
            return k.kind == AttackKind.Slam ? Mathf.Abs(d) <= r : d >= -.2f && d <= r + .23f;
        }
    }
}
