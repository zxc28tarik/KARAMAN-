using System;
using System.Collections.Generic;
using UnityEngine;

namespace KaramaniReborn
{
    // Oda sisteminin çalışma zamanı (veri: Rooms.cs; spec §8.2). Odalı bölümde zone.surfaces / walls / perches / floor bulunulan
    // odanınkidir. Geçit: .25 sn kararma (ortasında oda değişir), bu sürede simülasyon durur. Düşmanlar odaya bağlıdır: çıkınca
    // kaldırılır (sağ kalanın canı hatırlanır), girince doğar; ölen hiçbir düşman bir daha doğmaz (kullanıcı kararı).
    // Bekçi odası girince mühürlenir, bekçi ölünce açılır; sonraki bölgeye giden geçit bölgenin bekçisi ölmeden açılmaz.
    public sealed partial class GameWorld
    {
        public const float RoomFade = .25f, RopeSpeed = 2.2f, CrumbleTime = .6f, AbyssDamage = 25, SafeGroundTime = .3f;
        // İpte ellerin üst uçtan uzaklığı: ayaklar en çok top - RopeHands'e çıkar
        public const float RopeHands = RoomMap.RopeHands;
        // Üst geçitten çıkış: ayaklar odanın tavan çizgisine bu kadar yaklaşınca (baş geçitten geçmiştir)
        const float UpExitDepth = RoomMap.UpExitDepth;
        // Etkin yüzey işaretleri (activeIndex): duvar üstü ve kapalı alt geçidin kapısı
        const int WallTop = -1, GateFloor = -2;

        public Room room;
        public RoomProgress progress;
        public int roomVersion;
        // Yol taşı noktası (odalı bölüm): oda, x (checkpoint) ve y
        public string checkpointRoom;
        public float checkpointY;
        // Ölüm, düşen kaya ya da yeni oda kayda geçmeli (GameRoot kaydı yazar)
        public Action progressChanged;
        public float transition;
        RoomExit pendingExit; Vector2 carriedVelocity; bool swapped;
        // Uçurumdan dönülecek son sağlam zemin: üstünde en az .3 sn durulan, kenardan .3 içeride
        public Vector2 safeGround;
        float safeTime;
        readonly Transform artParent;
        // Titreyen ufalanan kayalar: odanın yüzey sırası -> geçen süre
        readonly Dictionary<int, float> crumbling = new();
        int[] activeIndex = Array.Empty<int>();
        // Bu can boyunca odadan çıkarken sağ kalanlar: can ve tüneğini bırakmış mı
        readonly Dictionary<string, (float health, bool leftPerch)> remembered = new();
        Transform roomArt;
        readonly Dictionary<int, (Transform t, Vector2 home)> crumbleArt = new();
        public readonly List<SpriteRenderer> gateArt = new();

        // 0 → 1 (oda değişir) → 0
        public float FadeAlpha => transition > 0 ? 1 - Mathf.Abs(transition / RoomFade * 2 - 1) : 0;

        void StartRooms(RoomProgress state, string roomId, float x, float y)
        {
            progress = state ?? new RoomProgress();
            var map = zone.rooms; var target = roomId != null ? map.Find(roomId) : null;
            Vector2 at = target != null ? new Vector2(x, y) : map.startAt;
            target ??= map.Find(map.start);
            checkpointRoom = target.id; checkpoint = at.x; checkpointY = at.y;
            MoveToRoom(target.id, at);
            // Final kayıtta: Kara Diş öldükten sonra (ölüp yeniden doğunca ya da kayıttan dönünce) yolculuğun sonu kaybolmaz
            if (map.finale != null && progress.killed.Contains(map.finale)) finaleTimer = FinaleDelay;
        }

        // Odaya geçer (geçitte, yeniden doğuşta ve testlerde aynı yol): eski odanın düşmanları kalkar, yenisininkiler doğar
        public void MoveToRoom(string id, Vector2 at)
        {
            var target = zone.rooms.Find(id) ?? throw new ArgumentException("Oda yok: " + id);
            if (float.IsNaN(at.x) || float.IsInfinity(at.x) || float.IsNaN(at.y) || float.IsInfinity(at.y) ||
                !RoomMap.FindSafeGround(target, at, progress.fallen, out var recovery))
                throw new ArgumentException("Oda girişinde güvenli zemin yok: " + id);
            LeaveRoom();
            room = target;
            bool fresh = progress.visited.Add(room.id);
            zone.perches = room.perches; zone.floor = room.bounds.yMin; spentPerches.Clear(); crumbling.Clear();
            // İpteyken oda değişirse ip bırakılır (yeni odada o ip yok): düşüşe geçer
            if (player.state is ActionState.Rope or ActionState.Hang or ActionState.Climb) player.Enter(ActionState.Fall);
            player.ledge = player.climbFrom = Vector2.zero; player.coyote = player.jumpBuffer = 0;
            player.position = at; player.rope = -1; player.view?.ResetContacts();
            RefreshRoom();
            foreach (var s in room.spawns)
            {
                if (progress.killed.Contains(s.id)) continue;
                bool known = remembered.TryGetValue(s.id, out var memory);
                Actor a;
                if (s.perch >= 0 && s.role == EnemyRole.Pusucu && !(known && memory.leftPerch)) a = SpawnAmbusher(s.perch);
                else
                {
                    // Tüneğini bırakmış pusucu tüneğin altındaki zeminde bekler
                    Vector2 p = s.perch >= 0 ? new Vector2(room.perches[s.perch].x, GroundBelow(room.perches[s.perch])) : s.position;
                    a = Spawn(p.x, p.y, s.role, s.keeper); a.perch = s.perch;
                }
                if (a == null) continue;
                a.spawnId = s.id;
                if (known) a.health = memory.health;
            }
            safeGround = recovery; safeTime = 0;
            roomVersion++;
            if (fresh) progressChanged?.Invoke();
        }

        void LeaveRoom()
        {
            if (room == null) return;
            foreach (var e in enemies)
            {
                if (e.spawnId != null && !e.Dead) remembered[e.spawnId] = (e.health, e.perch >= 0 && !e.perched);
                e.view.Destroy();
            }
            enemies.Clear(); spawnQueue.Clear();
            for (int i = projectiles.Count - 1; i >= 0; i--) RemoveShot(i);
        }

        // Etkin yüzeyler (düşmüş kayalar hariç, duvar üstleri, kapalı alt geçidin kapısı), duvarlar ve odanın çizimi yeniden kurulur
        public void RefreshRoom()
        {
            var list = new List<Surface>(); var index = new List<int>();
            for (int i = 0; i < room.surfaces.Length; i++)
            {
                if (room.surfaces[i].crumble && progress.fallen.Contains(room.SurfaceKey(i))) continue;
                list.Add(room.surfaces[i]); index.Add(i);
            }
            foreach (var w in room.walls) { list.Add(new Surface(w.xMin, w.xMax, w.yMax, .3f)); index.Add(WallTop); }
            foreach (var e in room.exits)
                if (e.side == ExitSide.D && !ExitOpen(e)) { list.Add(new Surface(e.from - .1f, e.to + .1f, GateLevel(e), .6f)); index.Add(GateFloor); }
            var walls = new List<Rect>(room.walls);
            Side(walls, ExitSide.L); Side(walls, ExitSide.R); Side(walls, ExitSide.U);
            zone.surfaces = list.ToArray(); activeIndex = index.ToArray(); zone.walls = walls.ToArray();
            BuildRoomArt();
        }

        // Kenar duvarı: açık geçit aralıkları dışında, odanın içine WallInset taşan ve köşelerden 4 birim dışarı uzanan katı şerit
        void Side(List<Rect> walls, ExitSide side)
        {
            var b = room.bounds; const float inset = RoomMap.WallInset, outer = 4;
            bool vertical = side != ExitSide.U;
            float at = (vertical ? b.yMin : b.xMin) - outer, end = (vertical ? b.yMax : b.xMax) + outer;
            var open = new List<RoomExit>();
            foreach (var e in room.exits) if (e.side == side && ExitOpen(e)) open.Add(e);
            open.Sort((p, q) => p.from.CompareTo(q.from));
            foreach (var e in open) { Add(at, e.from); at = Mathf.Max(at, e.to); }
            Add(at, end);

            void Add(float from, float to)
            {
                if (to - from < .001f) return;
                walls.Add(side switch
                {
                    ExitSide.L => Rect.MinMaxRect(b.xMin - outer, from, b.xMin + inset, to),
                    ExitSide.R => Rect.MinMaxRect(b.xMax - inset, from, b.xMax + outer, to),
                    _ => Rect.MinMaxRect(from, b.yMax - inset, to, b.yMax + outer),
                });
            }
        }

        // Kapalı alt geçidin kapısı: geçidin iki yanındaki zeminin yüksekliğinde; yan zemin yoksa odanın tabanının 1 üstünde
        float GateLevel(RoomExit e)
        {
            float best = float.NaN;
            foreach (var s in room.surfaces)
                if ((Mathf.Abs(s.right - e.from) < .25f || Mathf.Abs(s.left - e.to) < .25f) && (float.IsNaN(best) || s.y > best)) best = s.y;
            return float.IsNaN(best) ? room.bounds.yMin + 1 : best;
        }

        // Final bekçisi öldü ve final odasındayız: geçitler kapalı kalır (alt geçidin kapı zemini kalkmaz, oyuncu ve ceset düşmez; final oda içinde biter)
        bool FinaleRoomDone
        {
            get
            {
                if (room == null || zone.rooms.finale == null || !progress.killed.Contains(zone.rooms.finale)) return false;
                foreach (var s in room.spawns) if (s.id == zone.rooms.finale) return true;
                return false;
            }
        }

        // Bekçi odası mühürlü: odanın bekçilerinden biri yaşıyor
        public bool Sealed => room != null && room.keeper && KeeperAlive(room);
        bool KeeperAlive(Room r) { foreach (var s in r.spawns) if (s.keeper && !progress.killed.Contains(s.id)) return true; return false; }
        // Bölgenin bütün bekçileri öldü (bekçisiz bölge açıktır)
        public bool RegionCleared(int region) { foreach (var k in zone.rooms.KeepersOf(region)) if (!progress.killed.Contains(k.id)) return false; return true; }

        // Geçit açık mı: mühürlü bekçi odasında hiçbiri; sonraki bölgeye giden yalnız bu bölgenin bekçisi öldükten sonra
        public bool ExitOpen(RoomExit e)
        {
            if (Sealed || FinaleRoomDone) return false;
            var t = zone.rooms.Find(e.target);
            return t != null && (t.region <= room.region || RegionCleared(room.region));
        }

        // Her kare (odalı bölüm): düşmanlar odada kalır, ufalanan kayalar, son sağlam zemin, geçit ve uçurum
        void TickRoom(float dt)
        {
            var b = room.bounds;
            foreach (var a in enemies)
            {
                a.position.x = Mathf.Clamp(a.position.x, b.xMin + RoomMap.WallInset + KinematicMotor.BodyHalf, b.xMax - RoomMap.WallInset - KinematicMotor.BodyHalf);
                if (a.position.y < b.yMin - 1 && !a.Dead) Damage(a, 1000, 0, false, true);
            }
            TickCrumble(dt);
            if (player.Dead) return;
            TrackSafeGround(dt);
            var exit = Crossing();
            if (exit != null) { transition = RoomFade; pendingExit = exit; swapped = false; carriedVelocity = player.velocity; return; }
            if (player.position.y < b.yMin - .2f) Abyss();
        }

        // Oyuncunun açık bir geçitten çıktığı geçit (yoksa null)
        RoomExit Crossing()
        {
            Vector2 p = player.position; var b = room.bounds;
            foreach (var e in room.exits)
            {
                bool across = e.side switch
                {
                    ExitSide.L => p.x < b.xMin && p.y >= e.from - .1f && p.y <= e.to,
                    ExitSide.R => p.x > b.xMax && p.y >= e.from - .1f && p.y <= e.to,
                    ExitSide.U => p.y > b.yMax - UpExitDepth && p.x >= e.from && p.x <= e.to,
                    _ => p.y < b.yMin && p.x >= e.from && p.x <= e.to,
                };
                if (across && ExitOpen(e) && RoomMap.Standable(zone.rooms.Find(e.target), e.arrival)) return e;
            }
            return null;
        }

        // Geçiş sürerken: düşmanlar ve oyuncu donar; kararmanın ortasında oda değişir
        void TickTransition(float dt)
        {
            transition = Mathf.Max(0, transition - dt);
            if (!swapped && transition <= RoomFade * .5f) { swapped = true; Arrive(pendingExit); }
            if (transition <= 0) pendingExit = null;
        }

        // Varış: hedef odanın varış noktasına; yatay hız ve dikey hız korunur (yukarı çıkan yükselmeye, aşağı düşen düşmeye devam eder)
        void Arrive(RoomExit e)
        {
            Vector2 v = carriedVelocity; bool grounded = player.grounded;
            if (e.side == ExitSide.U) v.y = Mathf.Max(v.y, 4);
            else if (e.side == ExitSide.D) v.y = Mathf.Min(v.y, 0);
            MoveToRoom(e.target, e.arrival);
            float ground = RoomMap.GroundUnder(room, e.arrival);
            player.velocity = v;
            player.grounded = e.side is ExitSide.L or ExitSide.R && grounded && !float.IsNaN(ground) && Mathf.Abs(ground - e.arrival.y) < .01f;
            if (player.grounded) player.velocity.y = 0;
            player.view.ResetContacts();
        }

        // Uçurum: 25 hasar (geri itme yok) ve son sağlam zemine dönüş. Doğrusal bölümlerde çukur eskisi gibi öldürür
        void Abyss()
        {
            if (!RoomMap.TrySafeGround(room, safeGround, progress.fallen, true, out var safe) &&
                !RoomMap.FindSafeGround(room, player.position, progress.fallen, out safe))
                throw new InvalidOperationException("Uçurum dönüşü için sağlam zemin yok: " + room.id);
            safeGround = safe;
            Damage(player, AbyssDamage, 0, false, true);
            if (player.state is ActionState.Rope or ActionState.Hang or ActionState.Climb) player.Enter(ActionState.Fall);
            player.ledge = player.climbFrom = Vector2.zero; player.coyote = player.jumpBuffer = 0;
            player.position = safeGround; player.velocity = Vector2.zero; player.grounded = true; player.rope = -1; player.knockback = 0;
            player.view.ResetContacts(); effects.Dust(player.position, player.face); sound?.Invoke("land");
            safeTime = 0;
        }

        // Ayakların bastığı etkin yüzeyin sırası (-1: havada ya da bulunamadı)
        int StandingIndex(Actor a)
        {
            if (!a.grounded) return -1;
            for (int i = 0; i < zone.surfaces.Length; i++)
            {
                var s = zone.surfaces[i];
                if (a.position.x >= s.left - .08f && a.position.x <= s.right + .08f && Mathf.Abs(s.y - a.position.y) < .01f) return i;
            }
            return -1;
        }

        // Aşağı + zıplama ile inilebilir mi: doğrusal bölümde zeminin üstündeyse, odada tek yönlü yüzeyde duruyorsa
        bool CanDrop(Actor a)
        {
            if (zone.rooms == null) return a.position.y > zone.floor + .2f;
            int i = StandingIndex(a); return i >= 0 && zone.surfaces[i].oneWay;
        }

        void TrackSafeGround(float dt)
        {
            int i = StandingIndex(player);
            bool safe = i >= 0 && activeIndex[i] != GateFloor && !zone.surfaces[i].crumble
                && player.position.x >= zone.surfaces[i].left + .3f && player.position.x <= zone.surfaces[i].right - .3f;
            safeTime = safe ? safeTime + dt : 0;
            if (safeTime >= SafeGroundTime) safeGround = player.position;
        }

        // Ufalanan kaya: oyuncu basınca .6 sn titrer, sonra düşer; düşmüş olması kayda geçer, bir daha gelmez
        void TickCrumble(float dt)
        {
            int i = player.Dead ? -1 : StandingIndex(player);
            if (i >= 0 && zone.surfaces[i].crumble && activeIndex[i] >= 0 && !crumbling.ContainsKey(activeIndex[i]))
            { crumbling[activeIndex[i]] = 0; sound?.Invoke("skid"); }
            if (crumbling.Count == 0) return;
            List<int> fell = null;
            foreach (int k in new List<int>(crumbling.Keys))
            {
                float t = crumbling[k] += dt;
                if (crumbleArt.TryGetValue(k, out var art)) art.t.position = art.home + new Vector2(Mathf.Sin(t * 80) * .05f, 0);
                if (t >= CrumbleTime) (fell ??= new List<int>()).Add(k);
            }
            if (fell == null) return;
            foreach (int k in fell)
            {
                crumbling.Remove(k); progress.fallen.Add(room.SurfaceKey(k));
                var s = room.surfaces[k]; var mid = new Vector2((s.left + s.right) * .5f, s.y);
                effects.Dust(mid, 1); effects.Dust(mid, -1); effects.cameraShake = Mathf.Max(effects.cameraShake, .05f);
            }
            sound?.Invoke("land");
            RefreshRoom(); progressChanged?.Invoke();
        }

        // ---------- İp ----------
        // Yukarıya basınca yakındaki ipe tutunur (ayaklar ipin boyunda)
        bool TryGrabRope(Actor a)
        {
            if (room == null || a.grabCooldown > 0) return false;
            for (int i = 0; i < room.ropes.Length; i++)
            {
                var r = room.ropes[i];
                if (Mathf.Abs(a.position.x - r.x) > .45f || a.position.y < r.bottom - .3f || a.position.y > r.top - RopeHands + .1f) continue;
                a.Enter(ActionState.Rope); a.rope = i;
                a.position = new Vector2(r.x, Mathf.Clamp(a.position.y, r.bottom, r.top - RopeHands));
                a.velocity = Vector2.zero; a.grounded = false; a.skid = 0; a.view.ResetContacts(); sound?.Invoke("grab");
                return true;
            }
            return false;
        }

        // İpte: yukarı / aşağı 2.2 birim/sn; zıplama normal zıplamayla bırakır; alt uçta aşağı basmak bırakır
        void OnRope(Actor a, InputFrame input, float dt)
        {
            var r = room.ropes[a.rope];
            a.grounded = false;
            if (Mathf.Abs(input.move) > .01f) a.face = input.move > 0 ? 1 : -1;
            if (input.jump && a.stateTime > .05f)
            {
                a.Enter(ActionState.Jump); a.rope = -1; a.velocity = new Vector2(input.move * 4.25f, 8.7f);
                a.grabCooldown = .3f; a.airJumps = 1; a.coyote = a.jumpBuffer = 0; a.view.ResetContacts(); sound?.Invoke("jump");
                return;
            }
            float climb = (input.up ? 1 : 0) - (input.down ? 1 : 0);
            if (climb < 0 && a.position.y <= r.bottom + .001f)
            { a.Enter(ActionState.Fall); a.rope = -1; a.grabCooldown = .3f; a.velocity = Vector2.zero; return; }
            a.velocity = new Vector2(0, climb * RopeSpeed);
            a.position = new Vector2(r.x, Mathf.Clamp(a.position.y + climb * RopeSpeed * dt, r.bottom, r.top - RopeHands));
            // Yer tutucu tırmanış klibi HD'de ele (kenar noktasına) göre çizilir: el ipte, asılmadaki gibi
            a.ledge = new Vector2(r.x + a.face * HangReach, a.position.y + HangDepth);
        }

        // ---------- Yol taşı ----------
        void RestInRoom()
        {
            if (!room.shrine || Mathf.Abs(player.position.x - room.rest.x) > 1.4f || Mathf.Abs(player.position.y - room.rest.y) > 1.5f) return;
            checkpointRoom = room.id; checkpoint = room.rest.x; checkpointY = room.rest.y;
            player.health = player.maxHealth; player.stamina = 100; player.potions = 3; player.poisonTicks = 0;
            effects.GlowBurst(player.position + Vector2.up, zone.accent);
            checkpointSaved?.Invoke(); Notify("YOL TAŞI · Nefes ve hatıra yenilendi."); sound?.Invoke("shrine");
        }

        string RoomHint()
        {
            Vector2 p = player.position; var b = room.bounds;
            if (room.shrine && Mathf.Abs(p.x - room.rest.x) < 1.4f && Mathf.Abs(p.y - room.rest.y) < 1.5f) return "E · Yol taşında dinlen";
            foreach (var e in room.exits)
            {
                if (ExitOpen(e) || FinaleRoomDone) continue;
                bool near = e.side switch
                {
                    ExitSide.L => p.x < b.xMin + 2.5f && p.y >= e.from - .5f && p.y <= e.to,
                    ExitSide.R => p.x > b.xMax - 2.5f && p.y >= e.from - .5f && p.y <= e.to,
                    ExitSide.U => p.y > b.yMax - 4 && p.x >= e.from && p.x <= e.to,
                    _ => p.y < GateLevel(e) + 1 && p.x >= e.from - 1 && p.x <= e.to + 1,
                };
                if (near) return Sealed ? "Geçit mühürlü · Bekçiyi yen" : "Geçit kapalı · Bölgenin bekçisini yen";
            }
            return "";
        }

        // ---------- Çizim (yer tutucu: düz taş, ahşap, ip merdiveni ve kapı; asıl mağara sanatı ayrı iş) ----------
        void BuildRoomArt()
        {
            if (roomArt) { if (Application.isPlaying) UnityEngine.Object.Destroy(roomArt.gameObject); else UnityEngine.Object.DestroyImmediate(roomArt.gameObject); }
            roomArt = new GameObject("Room " + room.id).transform; roomArt.SetParent(artParent, false);
            crumbleArt.Clear(); gateArt.Clear();
            Color rock = new Color(zone.fog.r * .8f + .03f, zone.fog.g * .8f + .03f, zone.fog.b * .8f + .035f), lip = rock * 2.1f, wood = new Color(.36f, .24f, .14f), crumble = new Color(.42f, .38f, .32f);
            rock.a = lip.a = 1;
            // Yer tutucu taş: mevcut taş duvar resmi (StageArt'ın döşemesi) duvara, tavana ve zemine döşenir, mağarada koyulaşır
            Color stoneWall = zone.ambient * .85f, stoneFloor = zone.ambient; stoneWall.a = stoneFloor.a = 1;
            var b = room.bounds;
            Box("Cave hollow", b, -94, new Color(0, .006f, .012f, .5f));
            for (int i = 0; i < zone.surfaces.Length; i++)
            {
                var s = zone.surfaces[i]; int k = activeIndex[i];
                if (k == GateFloor) continue;
                if (!s.oneWay)
                {
                    Box("Cave floor", Rect.MinMaxRect(s.left, s.y - s.thickness, s.right, s.y), 59, rock);
                    StoneTiles(Rect.MinMaxRect(s.left, s.y - s.thickness, s.right, s.y), stoneFloor);
                    Box("Floor lip", Rect.MinMaxRect(s.left, s.y - .12f, s.right, s.y), 61, lip);
                    continue;
                }
                var slab = Box(s.crumble ? "Crumbling ledge" : s.wood ? "Timber scaffold" : "Rock ledge", Rect.MinMaxRect(s.left, s.y - .32f, s.right, s.y), 61, s.crumble ? crumble : s.wood ? wood : lip);
                if (s.crumble && k >= 0)
                {
                    // Çatlaklar: koyu iki yarık
                    for (int c = 1; c <= 2; c++) Box("Crack", new Rect(s.left + (s.right - s.left) * c / 3f, s.y - .3f, .06f, .26f), 62, rock).transform.SetParent(slab.transform, true);
                    crumbleArt[k] = (slab.transform, slab.transform.position);
                }
            }
            foreach (var w in zone.walls) { Box("Cave wall", w, 59, rock); StoneTiles(w, stoneWall); }
            var ropeColor = new Color(.5f, .38f, .22f);
            foreach (var r in room.ropes)
            {
                Box("Rope ladder", Rect.MinMaxRect(r.x - .2f, r.bottom, r.x - .14f, r.top), 62, ropeColor);
                Box("Rope ladder", Rect.MinMaxRect(r.x + .14f, r.bottom, r.x + .2f, r.top), 62, ropeColor);
                for (float y = r.bottom + .3f; y < r.top; y += .55f) Box("Rung", Rect.MinMaxRect(r.x - .2f, y, r.x + .2f, y + .05f), 62, ropeColor);
            }
            foreach (var e in room.exits) if (!ExitOpen(e)) Gate(e);
            if (room.shrine)
            {
                var props = ArtLibrary.Props();
                var stone = ArtLibrary.Draw("Yol taşı", props[7], roomArt, room.rest, 66, zone.ambient * .78f);
                float h = 1.45f / props[7].bounds.size.y; stone.transform.localScale = new Vector3(h, h, 1);
                var glow = ArtLibrary.Draw("Shrine glow", ArtLibrary.Glow, roomArt, room.rest + Vector2.up * .72f, 72, new Color(1, .74f, .30f, .3f));
                glow.transform.localScale = new Vector3(2, 2, 1);
            }
        }

        // Kapalı geçidin kapısı: geçit boyunca koyu demir parmaklık
        void Gate(RoomExit e)
        {
            var b = room.bounds; Color iron = new Color(.16f, .13f, .12f), bar = new Color(.34f, .28f, .22f);
            Rect r = e.side switch
            {
                ExitSide.L => Rect.MinMaxRect(b.xMin, e.from, b.xMin + RoomMap.WallInset, e.to),
                ExitSide.R => Rect.MinMaxRect(b.xMax - RoomMap.WallInset, e.from, b.xMax, e.to),
                ExitSide.U => Rect.MinMaxRect(e.from, b.yMax - RoomMap.WallInset, e.to, b.yMax),
                _ => Rect.MinMaxRect(e.from - .1f, GateLevel(e) - .6f, e.to + .1f, GateLevel(e)),
            };
            gateArt.Add(Box("Sealed gate", r, 63, iron));
            bool upright = e.side is ExitSide.L or ExitSide.R;
            for (float t = (upright ? r.yMin : r.xMin) + .25f; t < (upright ? r.yMax : r.xMax); t += .5f)
                gateArt.Add(Box("Gate bar", upright ? new Rect(r.xMin, t, r.width, .08f) : new Rect(t, r.yMin, .08f, r.height), 64, bar));
        }

        // Dikdörtgeni taş döşemeyle kaplar: sütunlar ve satırlar dikdörtgenin içinde kalır (sonuncusu kenara yaslanır)
        void StoneTiles(Rect r, Color tint)
        {
            if (r.width < .3f || r.height < .3f) return;
            var stone = ArtLibrary.LoadWhole("stone");
            float tile = Mathf.Min(2.4f, r.width), scale = tile / stone.bounds.size.x, height = stone.bounds.size.y * scale;
            if (height > r.height) { scale *= r.height / height; tile *= r.height / height; height = r.height; }
            int columns = Mathf.CeilToInt(r.width / tile - .01f), rows = Mathf.CeilToInt(r.height / height - .01f);
            for (int row = 0; row < rows; row++)
                for (int col = 0; col < columns; col++)
                {
                    float x = col == columns - 1 ? r.xMax - tile * .5f : r.xMin + tile * (.5f + col);
                    float y = row == rows - 1 ? r.yMin + height * .5f : r.yMax - height * (.5f + row);
                    var sr = ArtLibrary.Draw("Cave stone", stone, roomArt, new Vector2(x, y), 60, tint);
                    sr.transform.localScale = new Vector3(scale, scale, 1);
                }
        }

        SpriteRenderer Box(string name, Rect r, int order, Color color)
        {
            var sr = ArtLibrary.Draw(name, ArtLibrary.White, roomArt, r.center, order, color);
            sr.transform.localScale = new Vector3(r.width, r.height, 1);
            return sr;
        }
    }
}
