using System.Collections.Generic;
using UnityEngine;

namespace KaramaniReborn
{
    // Oymak Beyi Kara Diş (Docs/specs/2026-10-12-goblin-part2-design.md §5, birinci evre): saldırı seçimi, geri ışınlanma,
    // üçgen hava saldırısı, kaya sekmesi, çekme büyüsü ve gök ateşi. Değerler EnemyProfiles.cs'te.
    // Bütün iniş ve varış noktaları sağlamdır: kendi hizasında kesintisiz zemin, duvarın içinde değil.
    public sealed partial class GameWorld
    {
        // Oyuncu üstünde sayılır: ayakları 1.2'den yukarıda ve yatayda 2 içinde (yükselen kesik)
        public const float RiseAbove = 1.2f, RiseReach = 2;
        // Yatay kesik tercihi: oyuncu 1 birim içinde ya da üst üste 2 vuruş yedi
        public const float SpinNear = 1, SpinStreak = 2;
        public const float SpinStreakWindow = 1.2f;   // oyuncunun yakın aralıklı kombo darbeleri; ayrı dürtmeler birikmez
        // Çekme büyüsü: en çok 6 birim, oyuncu ayağının 1.1 önünde durur; kaçışla boşa çıkarsa .8 sn açık
        public const float PullMax = 6, PullStop = 1.1f, PullOpen = .8f;
        // Gök ateşi: toplar arası süre ve halkanın çarpıştan önce görünme süresi
        public const float SkyFireGap = .5f, SkyFireWarn = .7f, SkyFireHeight = 6;
        // Üçgen: geri-yukarı sıçrama (geri 2.2, yukarı 2.6), sekme yüksekliği 2.2, asılı kalış .25.
        // Zaman çizelgesi (hazırlıktan sonra): sıçrama .4, asılı .25, dalış .3, sekme .4, asılı .25, çakılma .25 = 1.85
        public const float TriBack = 2.2f, TriRise = 2.6f, TriBounce = 2.2f, TriHang = .25f;
        public static readonly float[] TriEdges = { .4f, .65f, .95f, 1.35f, 1.6f, 1.85f };
        // İkinci evre (§5.4): üçgen iki tur arka arkaya; 4-5 saldırıda bir (RestEvery + 0/1) nefeslenme; fırtınanın kırmızı son
        // vuruşundan StormWarn sn önce kızıl parıltı
        public const int TriRounds2 = 2, RestEvery = 4;
        public const float StormWarn = .3f;

        // Bir saldırının bitince zincirlediği saldırı başlıyor (çekmeden sonra kombo, kaya sekmesinden sonra üçgen)
        bool followUp;

        // Kara Diş bir saldırıya başlarken (Begin): ikinci evrede üçgen iki tur sürer; kükreme ve nefeslenme sayacı sıfırlar
        // (bir sonraki nefeslenme 4 ya da 5 saldırı sonra, dünyanın tohumuna bağlı). Sayılan, seçtiği saldırılardır: zincirlenen devamı
        // (çekmeden sonraki kombo, kaya sekmesinden sonraki üçgen) aynı saldırının parçasıdır; geri ışınlanma hareket sayılır, saldırı değil
        void KaraDisBegins(Actor a, EnemyAttack k)
        {
            if (a.phase < 2) return;
            if (k.kind == AttackKind.Triangle) a.duration += TriEdges[^1] * (TriRounds2 - 1);
            if (k.name == EnemyProfile.For(a.role).phaseShift || k.kind == AttackKind.Rest) { a.restCount = 0; a.restAfter = RestEvery + rng.Next(2); return; }
            if (followUp || k.kind == AttackKind.Blink) return;
            a.restCount++;
        }

        // Nefeslenme sırası geldi mi (ikinci evre, sayaç doldu)
        bool RestDue(Actor a) => a.role == EnemyRole.KaraDis && a.phase > 1 && !a.Dead && a.restAfter > 0 && a.restCount >= a.restAfter;

        // Pala fırtınası: kırmızı son vuruştan StormWarn sn önce palasında kızıl parıltı (bir kez)
        void StormGlint(Actor a, EnemyAttack k)
        {
            if (a.lateGlint || a.state != ActionState.Light || k.hitTimes == null) return;
            if (a.stateTime - k.windup < k.hitTimes[^1] - StormWarn) return;
            a.lateGlint = true; effects.Glint(a.view.BladeTip, true, true);
        }

        // Test ve hata ayıklama için: yapay zekânın şu an seçeceği saldırı (beklemeler ve mesafe dahil)
        public EnemyAttack PickAttack(Actor a)
        {
            float dist = Mathf.Abs(player.position.x - a.position.x), height = Mathf.Abs(player.position.y - a.position.y);
            return Choose(a, EnemyProfile.For(a.role), dist, height);
        }

        bool Ready(Actor a, EnemyAttack k) => k != null && Allowed(a, k) && !(a.attackReady.TryGetValue(k.name, out float r) && clock < r);

        // Kara Diş'in seçimi (spec §5.1-5.3): oyuncu üstündeyse yükselen kesik; savuşturulduysa geri ışınlanma; ışınlanmadan sonra gök ateşi
        // ya da X atılışı; dibine girdiyse ya da iki vuruş yediyse yatay kesik (hazır değilse ışınlanma); yoksa uyanlardan biri
        EnemyAttack ChooseKaraDis(Actor a, EnemyProfile p, float dist, float height)
        {
            float rise = player.position.y - a.position.y;
            var rising = p.Find("risingcut"); var blink = p.Find("blink"); var spin = p.Find("spin");
            if (RestDue(a)) return p.Find("rest");   // ikinci evre: sayaç doldu, önce nefeslenir
            if (rise > RiseAbove && dist < RiseReach) return Ready(a, rising) ? rising : null;
            if (a.wasParried && Ready(a, blink) && a.grounded) return blink;
            if (a.blinked)
            {
                var after = new List<EnemyAttack>();
                foreach (var name in new[] { "xdash", "skyfire" }) { var k = p.Find(name); if (k != null && Fits(a, k, dist, height)) after.Add(k); }
                if (after.Count > 0) return after[rng.Next(after.Count)];
            }
            if (height <= .8f && (dist <= SpinNear || a.hitStreak >= SpinStreak && dist <= spin.reach))
            {
                if (Ready(a, spin)) return spin;
                if (dist <= SpinNear && Ready(a, blink) && a.grounded) return blink;
            }
            return ChooseFrom(a, p, dist, height, k => !k.above && k.kind != AttackKind.Blink);
        }

        // Savuşturulunca sendeleme süresi: saldırının kendi süresi (yoksa profilinki); yalnız son vuruşta sendeleyen saldırıda öncekiler 0
        float ParriedStagger(Actor source)
        {
            var k = source.attack; var p = EnemyProfile.For(source.role);
            if (k != null && k.lastParry && source.strike < (k.hitTimes?.Length ?? k.hits) - 1) return 0;
            return k != null && k.parryStagger > 0 ? k.parryStagger : p.parryStagger;
        }

        // ---------- Sağlam yer ----------
        // x'te, y hizasında (.3 içinde) bir yüzey var mı (tek yönlü dahil: üstünde duruyorsa orası da zemindir)
        bool Covered(float x, float y)
        { foreach (var s in zone.surfaces) if (x >= s.left && x <= s.right && Mathf.Abs(s.y - y) < .3f) return true; return false; }

        // Gövde duvarın (oda kenarı, iç duvar) içinde mi
        bool InWall(float x, float y, float height = 1.5f)
        {
            foreach (var r in zone.walls)
                if (r.yMin < y + height - .001f && r.yMax > y + .01f && x + KinematicMotor.BodyHalf > r.xMin + .001f && x - KinematicMotor.BodyHalf < r.xMax - .001f) return true;
            return false;
        }

        // Sağlam: kendi hizasında, iki yanında .3 zemin olan ve duvarın içinde olmayan nokta
        public bool SolidSpot(float x, float y) => Covered(x - .3f, y) && Covered(x, y) && Covered(x + .3f, y) && !InWall(x, y);

        // Atılışın varışı: want'a doğru, kendi hizasındaki kesintisiz sağlam zeminin sonuna kadar (çukura inmez, duvara girmez)
        float DashSpot(Actor a, float want)
        {
            float dir = Mathf.Sign(want - a.position.x), span = Mathf.Abs(want - a.position.x), best = a.position.x;
            if (dir == 0) return best;
            for (float d = .1f; ; d += .1f)
            {
                float step = Mathf.Min(d, span);
                if (!SolidSpot(a.position.x + dir * step, a.position.y)) break;
                best = a.position.x + dir * step;
                if (step >= span) break;
            }
            return best;
        }

        // X atılışı oyuncunun içinden geçip en az .8 arkasında biter mi (duvar ya da çukur kısaltmıyorsa)
        bool DashPasses(Actor a, EnemyAttack k)
        {
            float side = player.position.x >= a.position.x ? 1 : -1;
            return (DashSpot(a, a.position.x + side * k.dashThrough) - player.position.x) * side >= .8f;
        }

        // Dalışın ineceği yer: x'te, kendinin altındaki en yüksek sağlam (tek yönlü olmayan) zemin; x sağlam değilse kendine doğru en yakın sağlam nokta
        Vector2 DiveSpot(Actor a, float x)
        {
            x = ClampX(x);
            float toward = a.position.x >= x ? 1 : -1;
            for (int i = 0; i <= 80; i++)
            {
                float probe = x + toward * i * .1f, best = float.NaN;
                foreach (var s in zone.surfaces)
                {
                    if (s.oneWay || probe < s.left + .3f || probe > s.right - .3f || s.y > a.position.y + .05f) continue;
                    if (float.IsNaN(best) || s.y > best) best = s.y;
                }
                if (!float.IsNaN(best) && !InWall(probe, best)) return new Vector2(probe, best);
            }
            return new Vector2(a.position.x, GroundBelow(a.position));
        }

        // Kaya sekmesi: yakındaki (yatayda 7 içinde) işaretli sıçrama kayasının üstü (kendinden 1.5-3.3 yukarıda); yoksa NaN
        Vector2 RockFor(Actor a)
        {
            var best = new Vector2(float.NaN, float.NaN); float near = 7.0001f;
            if (!a.grounded) return best;
            foreach (var s in zone.surfaces)
            {
                float rise = s.y - a.position.y;
                if (!s.oneWay || !s.doubleJump || s.crumble || rise < 1.5f || rise > 3.3f) continue;
                float x = Mathf.Clamp(a.position.x, s.left + .6f, s.right - .6f), d = Mathf.Abs(x - a.position.x);
                if (d < near && !InWall(x, s.y)) { near = d; best = new Vector2(x, s.y); }
            }
            return best;
        }

        // Odanın içinde kalan x (duvar şeridi ve gövde payı); doğrusal bölümde bölümün sınırları
        float ClampX(float x)
        {
            if (room == null) return Mathf.Clamp(x, -5, zone.length + 1.6f);
            var b = room.bounds; float pad = RoomMap.WallInset + KinematicMotor.BodyHalf + .05f;
            return Mathf.Clamp(x, b.xMin + pad, b.xMax - pad);
        }

        Vector2 ClampAir(Actor a, Vector2 at)
        {
            at.x = ClampX(at.x);
            if (room != null) at.y = Mathf.Min(at.y, room.bounds.yMax - RoomMap.WallInset - KinematicMotor.BodyHeight(a) - .1f);
            return at;
        }

        // ---------- Betikli yay ----------
        void Arc(Actor a, Vector2 to, float time, float bump)
        {
            // Uç noktalar sağlam olsa da arada iç duvar/tavan olabilir; bütün gövdenin yolu açık olmalı.
            int samples = Mathf.Max(1, Mathf.CeilToInt((Vector2.Distance(a.position, to) + 2 * Mathf.Abs(bump)) / .05f));
            for (int i = 1; i <= samples; i++)
            {
                float u = (float)i / samples;
                var point = Vector2.Lerp(a.position, to, u) + Vector2.up * (bump * 4 * u * (1 - u));
                if (!InWall(point.x, point.y, KinematicMotor.BodyHeight(a))) continue;
                float recovery = a.attack?.recovery ?? .46f;
                a.Enter(ActionState.Idle); a.velocity = Vector2.zero; a.cooldown = Mathf.Max(.46f, recovery); return;
            }
            a.arcFrom = a.position; a.arcTo = to; a.arcStart = a.stateTime; a.arcTime = Mathf.Max(.01f, time); a.arcBump = bump;
            a.grounded = false; a.view.ResetContacts();
        }

        // Yay boyunca yerçekimi yok; tüm gövde yolu Arc başında duvar/tavana karşı denetlenmiştir.
        void FollowArc(Actor a, float dt)
        {
            float u = Mathf.Clamp01((a.stateTime - a.arcStart) / a.arcTime);
            var at = Vector2.Lerp(a.arcFrom, a.arcTo, u) + Vector2.up * (a.arcBump * 4 * u * (1 - u));
            a.velocity = dt > 0 ? (at - a.position) / dt : Vector2.zero;
            a.position = at; a.grounded = false;
        }

        // Yere oturur: yay biter, hız sıfırlanır
        void Land(Actor a, Vector2 at)
        {
            a.arcTime = 0; a.position = at; a.velocity = Vector2.zero; a.grounded = true; a.view.ResetContacts();
            effects.Dust(at, 1); effects.Dust(at, -1); sound?.Invoke("land");
        }

        // ---------- Geri ışınlanma ----------
        // Kızıl kor tozu bırakıp oyuncudan uzağa landGap (3) birim; orası sağlam değilse yarımşar birim kısaltır (en az 1.5), hiçbiri değilse yerinde kalır
        void Blink(Actor a, EnemyAttack k)
        {
            var ember = new Color(1, .32f, .08f);
            effects.GlowBurst(a.position + Vector2.up * .9f, ember); effects.Dust(a.position, 1); effects.Dust(a.position, -1);
            float back = player.position.x >= a.position.x ? -1 : 1;
            for (float d = k.landGap; d >= 1.5f - 1e-3f; d -= .5f)
            {
                float x = a.position.x + back * d;
                if (!SolidSpot(x, a.position.y)) continue;
                a.position = new Vector2(x, a.position.y); a.velocity = Vector2.zero; a.view.ResetContacts();
                break;
            }
            a.face = player.position.x > a.position.x ? 1 : -1;
            effects.GlowBurst(a.position + Vector2.up * .9f, ember);
        }

        // ---------- Kaya sekmesi ----------
        void TickRockLeap(Actor a, EnemyAttack k)
        {
            if (a.state != ActionState.Light || a.stateTime < k.windup) return;
            if (!a.attackConnected)
            {
                a.attackConnected = true; var rock = RockFor(a);
                if (float.IsNaN(rock.x)) { a.chain = ""; return; }   // kaya yok (yerden kalkmadı): üçgene zincirlenmez
                a.diveAt = rock; a.strike = 0; Arc(a, rock, k.active, 1.2f); sound?.Invoke("jump");
                return;
            }
            if (a.strike == 0 && a.stateTime >= k.windup + k.active) { a.strike = 1; Land(a, a.diveAt); }
        }

        // ---------- Üçgen hava saldırısı ----------
        // a.strike aşama sayacı: -1 hazırlık, 0 sıçrama, 1 asılı, 2 dalış, 3 sekme, 4 asılı, 5 çakılma, 6 yerde açık
        void TickTriangle(Actor a, EnemyAttack k)
        {
            if (a.state != ActionState.Light) return;
            float t = a.stateTime - k.windup - a.triBase;   // triBase: ikinci turun başladığı an
            if (t < 0) return;
            int side = player.position.x >= a.position.x ? 1 : -1;
            switch (a.strike)
            {
                case -1:   // (a) geriye ve yukarı sıçrar
                    a.strike = 0; a.face = side;
                    Arc(a, ClampAir(a, new Vector2(a.position.x - side * TriBack, a.position.y + TriRise)), TriEdges[0], .5f);
                    effects.Dust(a.position, -side); sound?.Invoke("jump");
                    return;
                case 0 when t >= TriEdges[0]:   // asılı kalır, palaları parlar
                    a.strike = 1; a.face = side; Arc(a, a.arcTo, TriHang, 0);
                    effects.Glint(a.view.BladeTip, true, true);
                    return;
                case 1 when t >= TriEdges[1]:   // (b) oyuncunun o anki yerine çapraz dalar
                    a.strike = 2; a.face = side; a.diveAt = DiveSpot(a, player.position.x); a.hitTargets.Clear();
                    Arc(a, a.diveAt, TriEdges[2] - TriEdges[1], 0); sound?.Invoke("heavy");
                    return;
                case 2:
                    DiveHit(a, k);
                    if (t < TriEdges[2]) return;
                    // (c) yere değer, sekip yeniden havaya fırlar (dalışın yönünde biraz ileri)
                    a.position = a.diveAt; DiveHit(a, k);
                    effects.Dust(a.position, 1); effects.Dust(a.position, -1); effects.cameraShake = Mathf.Max(effects.cameraShake, .06f); sound?.Invoke("land");
                    a.strike = 3; float ahead = Mathf.Sign(a.diveAt.x - a.arcFrom.x); if (ahead == 0) ahead = a.face;
                    Arc(a, ClampAir(a, new Vector2(a.diveAt.x + ahead, a.diveAt.y + TriBounce)), TriEdges[3] - TriEdges[2], .3f);
                    return;
                case 3 when t >= TriEdges[3]:   // üçüncü köşe: yine asılı kalır, parlar
                    a.strike = 4; a.face = side; Arc(a, a.arcTo, TriHang, 0);
                    effects.Glint(a.view.BladeTip, true, true);
                    return;
                case 4 when t >= TriEdges[4]:   // (d) oyuncunun yeni yerine çakılır
                    a.strike = 5; a.face = side; a.diveAt = DiveSpot(a, player.position.x);
                    Arc(a, a.diveAt, TriEdges[5] - TriEdges[4], 0); sound?.Invoke("heavy");
                    return;
                case 5 when t >= TriEdges[5]:
                    a.strike = 6; Land(a, a.diveAt);
                    // Çakıldığı yerde küçük şok: yarıçap içinde ve yerde (zıplayan üstünden aşar) olana kırmızı damage2
                    effects.cameraShake = Mathf.Max(effects.cameraShake, .12f); effects.GlowBurst(a.position + Vector2.up * .3f, new Color(1, .55f, .3f));
                    float rise = player.position.y - a.position.y;
                    if (!player.Dead && Mathf.Abs(player.position.x - a.position.x) <= k.radius && rise < 1 && rise > -1.2f)
                        Damage(player, k.damage2, player.position.x >= a.position.x ? 1 : -1, true, false, a, -1, k.red);
                    // İkinci evre: üçgen hemen ikinci kez; yerde açık kalış (recovery) ikinci turdan sonra
                    if (a.phase > 1 && a.triRound + 1 < TriRounds2) { a.triRound++; a.triBase += TriEdges[^1]; a.strike = -1; }
                    return;
            }
        }

        // Dalış vuruşu: gövdesi oyuncuya değerse bir kez (kırmızı); yeterince yüksekte zıplayan altından kurtulur
        void DiveHit(Actor a, EnemyAttack k)
        {
            if (player.Dead || a.hitTargets.Contains(player.id)) return;
            float rise = player.position.y - a.position.y;
            if (Mathf.Abs(player.position.x - a.position.x) > .9f || rise > 1.2f || rise < -1.6f) return;
            a.hitTargets.Add(player.id);
            Damage(player, k.damage, player.position.x >= a.position.x ? 1 : -1, false, false, a, -1, k.red);
        }

        // ---------- Çekme büyüsü (kara zincir) ----------
        // Hazırlıkta kaçış yapılırsa boşa çıkar ve .8 sn açık kalır; tutarsa oyuncuyu en çok 6 birim çeker ve ardından yatay kesik ya da kombo gelir
        void PullSpell(Actor a, EnemyAttack k)
        {
            if (a.state != ActionState.Light || a.attackConnected) return;
            if (player.state == ActionState.Dodge) a.pullFailed = true;
            if (a.stateTime < k.windup) return;
            a.attackConnected = true;
            float d = player.position.x - a.position.x, pull = Mathf.Min(PullMax, Mathf.Max(0, Mathf.Abs(d) - PullStop));
            if (a.pullFailed || player.Dead || pull <= 0 || Mathf.Abs(player.position.y - a.position.y) > 1.2f)
            {
                a.pullFailed = true;
                a.duration = a.stateTime + PullOpen;   // boşa çıktı: yerinde açık kalır, ardından saldırı gelmez
                effects.GlowBurst(a.position + new Vector2(a.face * .6f, 1.2f), new Color(.3f, .05f, .05f, .6f));
                return;
            }
            player.pushTime = k.active; player.pushSpeed = -Mathf.Sign(d) * pull / k.active;
            effects.GlowBurst(player.position + Vector2.up * 1.1f, new Color(.45f, .04f, .06f, .8f)); sound?.Invoke("heavy");
            a.chain = a.phase > 1 ? "combo" : rng.Next(2) == 0 ? "spin" : "combo";   // ikinci evrede ardından kesin kombo
        }

        // ---------- Gök ateşi ----------
        // Topları sırayla çağırır: her biri SkyFireGap arayla, çağrıldığı anki oyuncu yerine
        void CastSkyFire(Actor a, EnemyAttack k)
        {
            effects.GlowBurst(a.position + Vector2.up * 2.4f * a.size, new Color(1, .4f, .12f));
            int balls = a.phase > 1 && k.phase2Hits > 0 ? k.phase2Hits : k.hits;   // ikinci evrede 5 top
            for (int i = 0; i < Mathf.Max(1, balls); i++) AddShot(ShotKind.FireCall, a.position, Vector2.zero, 1, k, a, i * SkyFireGap + 1e-4f);
        }

        // Halka oyuncunun altındaki zeminde; top yukarıdan iner ve SkyFireWarn sonra yere çarpar
        void CallFireball(Actor a, EnemyAttack k)
        {
            var at = new Vector2(player.position.x, GroundBelow(player.position));
            var mark = AddShot(ShotKind.VolleyMark, at + Vector2.up * .05f, Vector2.zero, SkyFireWarn, k, a);
            mark.renderer.transform.localScale = new Vector3(k.radius * 2, .35f, 1);
            var ball = AddShot(ShotKind.Fireball, at + Vector2.up * SkyFireHeight, new Vector2(0, -SkyFireHeight / SkyFireWarn), SkyFireWarn, k, a);
            ball.target = at;
        }

        // Çarpış: yarıçap içinde ve yerde (yeterince yüksek zıplayan kurtulur) olana kırmızı hasar
        void FireballLands(Projectile p)
        {
            effects.GlowBurst(p.target + Vector2.up * .3f, new Color(1, .45f, .12f)); effects.cameraShake = Mathf.Max(effects.cameraShake, .05f);
            float reach = p.attack != null ? p.attack.radius : .9f, rise = player.position.y - p.target.y;
            if (!player.Dead && Mathf.Abs(player.position.x - p.target.x) <= reach && rise < 1 && rise > -1.2f)
                Damage(player, p.damage, player.position.x >= p.target.x ? 1 : -1, false, false, p.source, -1, true);
        }
    }
}
