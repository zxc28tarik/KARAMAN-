using System;
using System.Collections.Generic;
using UnityEngine;

namespace KaramaniReborn
{
    // SotN tarzı oda sistemi (Docs/specs/2026-10-12-goblin-part2-design.md §8.2): bir harita, birbirine kenarlarındaki
    // geçitlerle bağlı odalardan oluşur. Bu dosya yalnız veriyi tutar; çalışma zamanı GameWorld.Rooms.cs'te.
    // Bütün konumlar dünya birimidir; odalar ekran ızgarasına (28.8 x 21.6) oturur.
    public enum ExitSide { L, R, U, D }

    // Geçit: odanın bir kenarında, o kenar boyunca from..to aralığı (L/R'de y, U/D'de x). Oyuncu aralıktan çıkınca
    // hedef odanın arrival noktasına geçer. Aralığın dışı duvardır.
    public sealed class RoomExit
    {
        public ExitSide side;
        public float from, to;
        public string target;
        public Vector2 arrival;
        public RoomExit(ExitSide side, float from, float to, string target, Vector2 arrival)
        { this.side = side; this.from = from; this.to = to; this.target = target; this.arrival = arrival; }
    }

    // Odadaki düşman: tür, doğduğu yer, isteğe bağlı pusu noktası (odanın perches sırası) ve bekçi bayrağı.
    // id odanın kimliği ve sırasından kurulur ("oda.sıra"); ölümler bu adla kayda geçer
    public sealed class RoomSpawn
    {
        public string id;
        public EnemyRole role;
        public Vector2 position;
        public int perch = -1;
        public bool keeper;
        public RoomSpawn(EnemyRole role, float x, float y, int perch = -1, bool keeper = false)
        { this.role = role; position = new Vector2(x, y); this.perch = perch; this.keeper = keeper; }
    }

    // Dikey ip (goblinlerin ip merdiveni): x, alt ve üst uç. Yukarıya basınca tutunulur, 2.2 birim/sn tırmanılır
    public sealed class Rope
    {
        public float x, bottom, top;
        public Rope(float x, float bottom, float top) { this.x = x; this.bottom = bottom; this.top = top; }
    }

    public sealed class Room
    {
        public string id;
        // Haritada ve taslakta görünen ad (Türkçe)
        public string name;
        public int region;
        public Rect bounds;
        public Surface[] surfaces = Array.Empty<Surface>();
        // İç duvarlar (kaya sütunu gibi); üstlerinde durulabilir. Odanın kenar duvarları ve tavanı otomatik kurulur
        public Rect[] walls = Array.Empty<Rect>();
        public Vector2[] perches = Array.Empty<Vector2>();
        public RoomSpawn[] spawns = Array.Empty<RoomSpawn>();
        public Rope[] ropes = Array.Empty<Rope>();
        public RoomExit[] exits = Array.Empty<RoomExit>();
        // Yol taşı odası: rest noktasında dinlenilir. Bekçi odası: girince geçitler bekçi ölene dek mühürlenir
        public bool shrine, keeper;
        public Vector2 rest;
        // Ganimet kovuğu (çıkmaz yan oda): ganimetin yeri
        public bool loot;
        public Vector2 lootAt;
        // Ufalanan kayanın kalıcı kimliği (düşmüş olması bu adla kayda geçer): verilmiş key, yoksa yüzeyin sırası
        public string SurfaceKey(int index) => id + "#" + (string.IsNullOrEmpty(surfaces[index].key) ? index.ToString() : surfaces[index].key);
    }

    // Haritanın bir bölgesi: ad (bölüm kartının başlığı) ve giriş odası / noktası (kart buradan başlatır)
    public sealed class RoomRegion
    {
        public string name, entry;
        public Vector2 at;
    }

    public sealed partial class RoomMap
    {
        public const float ScreenWidth = 28.8f, ScreenHeight = 21.6f;
        // Kenar duvarının ve tavanın odanın içine taşan kalınlığı (görünür taş şerit)
        public const float WallInset = .6f;
        // Üst geçitten çıkış: ayaklar tavan çizgisine bu kadar yaklaşınca. İpin üst ucu tavandan en az bu kadar aşağıda
        public const float UpExitDepth = 1.2f, RopeHeadroom = 1.2f;
        // İpte ellerin üst uçtan uzaklığı (ayaklar en çok top - RopeHands)
        public const float RopeHands = 1.4f;
        // Zıplama erimi (GameWorld / KinematicMotor ile aynı değerler): zıplama 8.7, havada ikinci zıplama 7.6, yerçekimi 20,
        // koşu 4.25. Tek zıplamanın tepesi 1.89, çift zıplamanınki 3.34. Basamak sınırı 1.8; işaretli çift zıplama noktası 3.2.
        // Yatay erim parabolden hesaplanır ve .85 payla kısılır (oyuncu kusursuz zıplamak zorunda kalmasın)
        public const float JumpSpeed = 8.7f, AirJumpSpeed = 7.6f, Gravity = 20, RunSpeed = 4.25f, ReachMargin = .85f;
        public const float MaxStep = 1.8f, MaxDoubleStep = 3.2f;
        public Room[] rooms = Array.Empty<Room>();
        public string start;
        public Vector2 startAt;
        // Bölgeler (kartlar) ve finali: bu düşman ölünce yolculuk tamamlanır (mağara haritasında Kara Diş)
        public RoomRegion[] regions = Array.Empty<RoomRegion>();
        public string finale;
        // Kalıcı kimlikler zorunlu (veri dosyasından gelen haritalar): her düşmanın adı ve her ufalanan kayanın key'i
        // veride yazılıdır; sonradan eklenen yüzey ya da düşman kayıttaki ölüleri ve düşmüş kayaları kaydırmaz
        public bool stableKeys;

        public Room Find(string id) { foreach (var r in rooms) if (r.id == id) return r; return null; }

        // Izgaradaki oda: (gx, gy) hücresinden başlayan w x h ekran
        public static Rect Cell(int gx, int gy, int w, int h) => new Rect(gx * ScreenWidth, gy * ScreenHeight, w * ScreenWidth, h * ScreenHeight);

        // Düşmanlara kimlik verir ("oda.sıra"); harita kurulduktan sonra bir kez
        public RoomMap Seal()
        {
            foreach (var r in rooms) for (int i = 0; i < r.spawns.Length; i++) r.spawns[i].id ??= r.id + "." + i;
            return this;
        }

        // Bir bölgenin bekçileri (bekçi odalarındaki keeper düşmanlar)
        public IEnumerable<RoomSpawn> KeepersOf(int region)
        {
            foreach (var r in rooms) if (r.region == region) foreach (var s in r.spawns) if (s.keeper) yield return s;
        }

        // Bütün odaların kapladığı alan (harita ekranı ve küçük harita ölçeği)
        public Rect Extent
        {
            get
            {
                if (rooms.Length == 0) return new Rect();
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                foreach (var r in rooms) { x0 = Mathf.Min(x0, r.bounds.xMin); y0 = Mathf.Min(y0, r.bounds.yMin); x1 = Mathf.Max(x1, r.bounds.xMax); y1 = Mathf.Max(y1, r.bounds.yMax); }
                return Rect.MinMaxRect(x0, y0, x1, y1);
            }
        }

        // Haritanın yapısal denetimi. Boş liste: sorun yok. Denetlenenler:
        // - oda boyları (1x1, 2x1, 3x1, 1x2) ve kimlikler (oda, düşman; stableKeys'te ufalanan kaya key'leri)
        // - geçitler: hedef var, aralık kenarın içinde, hedef oda o kenarda bitişik ve karşı geçit aynı aralıkta (dönüş yolu);
        //   her varış noktasının altında sağlam zemin var (alt ve üst geçitler dahil; ufalanan kaya sayılmaz)
        // - düşmanlar odada, yol taşı ve bekçi
        // - ufalanan kaya tek yönlüdür; ip odanın içinde, tavandan RopeHeadroom aşağıda, alt ucu bir zıplamada tutulur
        // - basamak: her çıkıntıya altındaki (ya da aynı hizadaki) bir yüzeyden ya da ipten zıplanır; yükseklik en çok 1.8,
        //   işaretli çift zıplama noktasında 3.2; yatay boşluk zıplama parabolünden (CanJump)
        // - her üst geçide altındaki bir yüzeyden ya da ipten çıkılabilir
        public List<string> Validate()
        {
            var errors = new List<string>(); var ids = new HashSet<string>(); var spawnIds = new HashSet<string>();
            if (Find(start) == null) errors.Add("start room missing: " + start);
            else if (!CheckpointSafe(Find(start), startAt)) errors.Add("start point outside the start room or not on safe ground");
            foreach (var g in regions)
                if (Find(g.entry) == null || !CheckpointSafe(Find(g.entry), g.at)) errors.Add("region " + g.name + ": entry point not on ground in " + g.entry);
            for (int i = 0; i < regions.Length; i++)
                if (Find(regions[i].entry) is Room entry && entry.region != i) errors.Add("region " + i + ": entry belongs to another region");
            foreach (var r in rooms)
            {
                if (!ids.Add(r.id)) errors.Add("duplicate room id " + r.id);
                if (regions.Length > 0 && (r.region < 0 || r.region >= regions.Length)) errors.Add(r.id + ": region index missing: " + r.region);
                foreach (var o in rooms)
                    if (o != r && string.CompareOrdinal(o.id, r.id) > 0 && o.bounds.xMin < r.bounds.xMax - .01f && r.bounds.xMin < o.bounds.xMax - .01f
                        && o.bounds.yMin < r.bounds.yMax - .01f && r.bounds.yMin < o.bounds.yMax - .01f) errors.Add(r.id + " overlaps " + o.id);
                float w = r.bounds.width / ScreenWidth, h = r.bounds.height / ScreenHeight;
                bool sized = Mathf.Abs(w - Mathf.Round(w)) < .001f && Mathf.Abs(h - Mathf.Round(h)) < .001f
                    && (Mathf.RoundToInt(h) == 1 && Mathf.RoundToInt(w) is 1 or 2 or 3 || Mathf.RoundToInt(w) == 1 && Mathf.RoundToInt(h) == 2);
                if (!sized) errors.Add(r.id + ": size must be 1x1, 2x1, 3x1 or 1x2 screens, is " + w + "x" + h);
                foreach (var e in r.exits)
                {
                    var t = Find(e.target);
                    if (t == null) { errors.Add(r.id + ": exit to missing room " + e.target); continue; }
                    bool vertical = e.side is ExitSide.L or ExitSide.R;
                    float lo = vertical ? r.bounds.yMin : r.bounds.xMin, hi = vertical ? r.bounds.yMax : r.bounds.xMax;
                    if (e.from < lo || e.to > hi || e.to - e.from < (vertical ? 2.2f : 1.2f)) errors.Add(r.id + ": exit " + e.side + " span " + e.from + ".." + e.to + " outside the side or too narrow");
                    if (!t.bounds.Contains(e.arrival)) errors.Add(r.id + ": arrival " + e.arrival + " outside " + t.id);
                    else if (!Standable(t, e.arrival)) errors.Add(r.id + ": arrival " + e.arrival + " in " + t.id + " has no standable ground below");
                    bool back = false; foreach (var b in t.exits) back |= b.target == r.id;
                    if (!back) errors.Add(r.id + " -> " + t.id + " has no way back");
                    else if (!Matches(r, e, t)) errors.Add(r.id + " -> " + t.id + ": exit " + e.side + " is not on a shared side with a matching return exit");
                }
                foreach (var s in r.spawns)
                {
                    if (!r.bounds.Contains(s.perch >= 0 && s.perch < r.perches.Length ? r.perches[s.perch] : s.position)) errors.Add(r.id + ": spawn " + s.role + " outside the room");
                    if (s.perch >= r.perches.Length) errors.Add(r.id + ": spawn perch " + s.perch + " missing");
                    if (string.IsNullOrEmpty(s.id) || !spawnIds.Add(s.id)) errors.Add(r.id + ": spawn id missing or duplicate: " + s.id);
                }
                if (r.shrine && (!r.bounds.Contains(r.rest) || !CheckpointSafe(r, r.rest))) errors.Add(r.id + ": shrine rest point not on ground");
                if (r.keeper && !Array.Exists(r.spawns, s => s.keeper)) errors.Add(r.id + ": keeper room without a keeper");
                var keys = new HashSet<string>();
                for (int i = 0; i < r.surfaces.Length; i++)
                {
                    var s = r.surfaces[i];
                    if (!s.crumble) continue;
                    if (!s.oneWay) errors.Add(r.id + ": crumbling surface " + i + " must be one-way");
                    if (stableKeys && string.IsNullOrEmpty(s.key)) errors.Add(r.id + ": crumbling surface " + i + " has no stable key");
                    if (!keys.Add(r.SurfaceKey(i))) errors.Add(r.id + ": duplicate surface key " + r.SurfaceKey(i));
                }
                var ledges = Ledges(r, false);
                for (int i = 0; i < r.ropes.Length; i++)
                {
                    var p = r.ropes[i];
                    if (p.x < r.bounds.xMin + WallInset || p.x > r.bounds.xMax - WallInset || p.bottom < r.bounds.yMin || p.top > r.bounds.yMax - RopeHeadroom || p.top - p.bottom < RopeHands)
                        errors.Add(r.id + ": rope " + i + " must lie inside the room and end " + RopeHeadroom + " below the ceiling");
                    bool held = false;
                    foreach (var g in ledges) held |= !g.crumble && p.x >= g.left && p.x <= g.right && p.bottom - g.y >= -.05f && p.bottom - g.y <= MaxStep;
                    if (!held) errors.Add(r.id + ": rope " + i + " bottom is not reachable from standable ground");
                }
                float lowest = LowestFloor(r);
                for (int i = 0; i < r.surfaces.Length; i++)
                {
                    var s = r.surfaces[i]; if (s.y <= lowest + .01f) continue;
                    bool reach = false;
                    foreach (var o in ledges)
                        if (o.y <= s.y + .01f && !Same(o, s) && (!o.crumble || s.crumble) && CanJump(r, o, s)) reach = true;
                    foreach (var p in r.ropes) reach |= RopeReaches(p, s);
                    if (!reach) errors.Add(r.id + ": surface " + i + " at y " + s.y + " is out of reach" + (s.y - lowest > MaxStep ? " (rise over " + MaxStep + " needs a ledge below or a marked double-jump spot)" : ""));
                }
                foreach (var e in r.exits)
                {
                    if (e.side != ExitSide.U) continue;
                    bool up = false;
                    foreach (var o in ledges) up |= !o.crumble && UpThrough(r, e, o);
                    foreach (var p in r.ropes) up |= RopeUpThrough(r, e, p);
                    if (!up) errors.Add(r.id + ": up exit " + e.from + ".." + e.to + " cannot be reached by a jump");
                }
            }
            if (!string.IsNullOrEmpty(finale) && !spawnIds.Contains(finale)) errors.Add("finale: missing spawn " + finale);
            return errors;
        }

        static bool Same(Surface a, Surface b) => a.left == b.left && a.right == b.right && a.y == b.y;

        // Geçidin karşısı: hedef oda o kenarda bitişik ve hedefte bu odaya dönen, aralığı örtüşen bir karşı geçit var
        static bool Matches(Room r, RoomExit e, Room t)
        {
            var (side, edge, other) = e.side switch
            {
                ExitSide.L => (ExitSide.R, r.bounds.xMin, t.bounds.xMax),
                ExitSide.R => (ExitSide.L, r.bounds.xMax, t.bounds.xMin),
                ExitSide.U => (ExitSide.D, r.bounds.yMax, t.bounds.yMin),
                _ => (ExitSide.U, r.bounds.yMin, t.bounds.yMax),
            };
            if (Mathf.Abs(edge - other) > .01f) return false;
            foreach (var b in t.exits) if (b.target == r.id && b.side == side && b.from < e.to && e.from < b.to) return true;
            return false;
        }

        static float LowestFloor(Room r) { float y = float.MaxValue; foreach (var s in r.surfaces) y = Mathf.Min(y, s.y); return y; }

        // Odada durulabilen yerler: yüzeyler (istenirse ufalanan kayalar hariç) ve iç duvarların üstü
        public static List<Surface> Ledges(Room r, bool withoutCrumbles)
        {
            var list = new List<Surface>();
            foreach (var s in r.surfaces) if (!(withoutCrumbles && s.crumble)) list.Add(s);
            foreach (var w in r.walls) list.Add(new Surface(w.xMin, w.xMax, w.yMax, .3f));
            return list;
        }

        // Noktanın altındaki (ya da hizasındaki) en yüksek yüzey ya da duvar üstü; yoksa NaN
        public static float GroundUnder(Room r, Vector2 at)
        {
            float best = float.NaN;
            foreach (var s in Ledges(r, false))
                if (at.x >= s.left && at.x <= s.right && s.y <= at.y + .05f && (float.IsNaN(best) || s.y > best)) best = s.y;
            return best;
        }

        // Varılabilir nokta: bir duvarın içinde değil ve altında ufalanmayan bir zemin var (kaya düşse de altında zemin kalır)
        public static bool Standable(Room r, Vector2 at)
        {
            return BodyClear(r, at) && TrySafeGround(r, at, null, false, out _, KinematicMotor.BodyHalf);
        }

        // ---------- Zıplama erimi ----------
        // dy yükseğe (eksi: aşağıya) tek zıplamayla varılan en uzun yatay boşluk; varılamıyorsa -1
        public static float SingleReach(float dy)
        {
            float d = JumpSpeed * JumpSpeed - 2 * Gravity * dy;
            return d < 0 ? -1 : RunSpeed * ReachMargin * (JumpSpeed + Mathf.Sqrt(d)) / Gravity;
        }

        // Çift zıplamayla (ikinci zıplama ilkinin tepesinde): dy yükseğe varılan en uzun yatay boşluk; varılamıyorsa -1
        public static float DoubleReach(float dy)
        {
            float t1 = JumpSpeed / Gravity, d = AirJumpSpeed * AirJumpSpeed - 2 * Gravity * (dy - JumpSpeed * t1 * .5f);
            return d < 0 ? -1 : RunSpeed * ReachMargin * (t1 + (AirJumpSpeed + Mathf.Sqrt(d)) / Gravity);
        }

        // a'dan b'ye zıplanabilir mi: yükseklik en çok 1.8 (işaretli çift zıplama noktasına 3.2), yatay boşluk eriminde
        public static bool CanJump(Surface a, Surface b)
        {
            float dy = b.y - a.y, gap = Mathf.Max(0, Mathf.Max(b.left - a.right, a.left - b.right));
            if (dy <= MaxStep && gap <= SingleReach(dy)) return true;
            return b.doubleJump && dy <= MaxDoubleStep && gap <= DoubleReach(dy);
        }

        // İpten (ayaklar bottom..top-RopeHands arasında) yüzeye zıplanabilir mi; iptan zıplayınca havada zıplama yenilenir
        public static bool RopeReaches(Rope p, Surface b)
        {
            float feet = Mathf.Clamp(b.y, p.bottom, p.top - RopeHands), dy = b.y - feet, gap = Mathf.Max(0, Mathf.Max(b.left - p.x, p.x - b.right));
            if (dy <= MaxStep && gap <= SingleReach(dy)) return true;
            return b.doubleJump && dy <= MaxDoubleStep && gap <= DoubleReach(dy);
        }

        // Yüzeyden ipe tutunulabilir mi: ipin tutunulan boyuna (alt uç -.3 .. üst uç - RopeHands + .1) bir zıplamada varılır
        public static bool CanGrab(Surface a, Rope p)
        {
            float hold = Mathf.Clamp(a.y, p.bottom - .3f, p.top - RopeHands + .1f), dy = hold - a.y;
            float gap = Mathf.Max(0, Mathf.Max(p.x - .45f - a.right, a.left - p.x - .45f));
            return dy <= MaxStep && gap <= SingleReach(dy);
        }

        // Üst geçit: aralığın altındaki yüzeyden zıplayıp ayaklar tavan çizgisine UpExitDepth yaklaşır (çift zıplama sayılır)
        static bool UpThrough(Room r, RoomExit e, Surface a)
        {
            float rise = r.bounds.yMax - UpExitDepth - a.y;
            float x = Mathf.Clamp((e.from + e.to) * .5f, a.left, a.right);
            return a.right >= e.from && a.left <= e.to && rise < JumpPeak(true) - .05f && rise > 0 &&
                ClearLine(r, new Vector2(x, a.y), new Vector2(x, r.bounds.yMax - UpExitDepth + .01f));
        }

        static bool RopeUpThrough(Room r, RoomExit e, Rope p)
        {
            float rise = r.bounds.yMax - UpExitDepth - (p.top - RopeHands);
            return p.x >= e.from && p.x <= e.to && rise < JumpPeak(true) - .05f &&
                ClearLine(r, new Vector2(p.x, p.top - RopeHands), new Vector2(p.x, r.bounds.yMax - UpExitDepth + .01f));
        }

        // Zıplamanın tepe yüksekliği: tek 1.89, çift 3.34
        public static float JumpPeak(bool twice)
        {
            float h = JumpSpeed * JumpSpeed / (2 * Gravity);
            return twice ? h + AirJumpSpeed * AirJumpSpeed / (2 * Gravity) : h;
        }

        // ---------- Erişim ----------
        // Bir noktadan yürüyüş, zıplama (tek ve işaretli çift), ip ve geçitlerle varılabilen odalar. Bekçi kapıları açık sayılır
        // (bütün bekçiler ölmüş). withoutCrumbles: bütün ufalanan kayalar düşmüş ("harita hiç kilitlenmez" denetimi)
        public HashSet<string> Reachable(string fromRoom, Vector2 at, bool withoutCrumbles)
        {
            var rooms = new HashSet<string>(); var seen = new HashSet<(string, int)>(); var queue = new Queue<(Room, int)>();
            var places = new Dictionary<string, List<Surface>>();
            List<Surface> Places(Room r) { if (!places.TryGetValue(r.id, out var l)) places[r.id] = l = NavigationLedges(r, withoutCrumbles); return l; }
            void Push(Room r, int i) { if (seen.Add((r.id, i))) { rooms.Add(r.id); queue.Enqueue((r, i)); } }
            void Enter(Room r, Vector2 p)
            {
                if (r == null) return;
                var l = Places(r); int best = -1;
                for (int i = 0; i < l.Count; i++)
                    if (p.x >= l[i].left && p.x <= l[i].right && l[i].y <= p.y + .05f && (best < 0 || l[i].y > l[best].y)) best = i;
                if (best >= 0) Push(r, best);
            }
            Enter(Find(fromRoom), at);
            while (queue.Count > 0)
            {
                var (r, i) = queue.Dequeue(); var l = Places(r); int n = l.Count;
                if (i < n)
                {
                    var a = l[i];
                    for (int j = 0; j < n; j++) if (j != i && CanJump(r, a, l[j])) Push(r, j);
                    for (int k = 0; k < r.ropes.Length; k++) if (CanGrab(a, r.ropes[k]) && ClearLine(r,
                        new Vector2(Mathf.Clamp(r.ropes[k].x, a.left, a.right), a.y),
                        new Vector2(r.ropes[k].x, Mathf.Clamp(a.y, r.ropes[k].bottom, r.ropes[k].top - RopeHands)))) Push(r, n + k);
                    foreach (var e in r.exits) if (Leaves(r, e, a)) Enter(Find(e.target), e.arrival);
                }
                else
                {
                    var p = r.ropes[i - n];
                    for (int j = 0; j < n; j++) if (RopeReaches(p, l[j]) && CanJump(r,
                        new Surface(p.x - .05f, p.x + .05f, Mathf.Clamp(l[j].y, p.bottom, p.top - RopeHands)), l[j])) Push(r, j);
                    foreach (var e in r.exits)
                        if (e.side == ExitSide.U && RopeUpThrough(r, e, p) || e.side == ExitSide.D && p.x >= e.from && p.x <= e.to) Enter(Find(e.target), e.arrival);
                }
            }
            return rooms;
        }

        // Yüzeyden geçide çıkılabilir mi: yan geçitte yüzey kenara değer ve aralığın boyunda; altta deliğin kenarında ya da
        // üstünde; üstte aralığın altından zıplanır
        static bool Leaves(Room r, RoomExit e, Surface a) => e.side switch
        {
            ExitSide.L => a.left <= r.bounds.xMin + 1 && a.y >= e.from - .1f && a.y <= e.to,
            ExitSide.R => a.right >= r.bounds.xMax - 1 && a.y >= e.from - .1f && a.y <= e.to,
            ExitSide.U => UpThrough(r, e, a),
            _ => a.right >= e.from - .3f && a.left <= e.to + .3f && a.y > r.bounds.yMin,
        };

        // Bir bölgedeki düşmanların türlere göre sayısı (bekçiler dahil)
        public Dictionary<EnemyRole, int> Census(int region)
        {
            var count = new Dictionary<EnemyRole, int>();
            foreach (var r in rooms) if (r.region == region) foreach (var s in r.spawns) count[s.role] = count.TryGetValue(s.role, out var c) ? c + 1 : 1;
            return count;
        }

        // ---------- Deneme haritası: yalnız testler kullanır (RoomTests) ----------
        // start (1x1, yol taşı) -> corridor (2x1, iki Bıçakçı, çukur, ufalanan kaya) -> shaft (1x2, yukarı kuyu, ip) -> keeper (1x1, Kırçıl)
        public static RoomMap Test()
        {
            const float S = ScreenWidth, H = ScreenHeight;
            var start = new Room
            {
                id = "start", region = 0, bounds = Cell(0, 0, 1, 1), shrine = true, rest = new Vector2(14, 3),
                surfaces = new[] { new Surface(-1, S + 1, 3, 3.4f), new Surface(12, 16, 4.7f, .5f, true), new Surface(17, 21, 6.4f, .5f, true), new Surface(22.5f, S, 8.1f, .5f, true) },
                exits = new[] { new RoomExit(ExitSide.R, 3, 8, "corridor", new Vector2(S + 1.5f, 3)) },
            };
            var crumble = new Surface(62, 65, 4.6f, .5f, true) { crumble = true };
            var corridor = new Room
            {
                id = "corridor", region = 0, bounds = Cell(1, 0, 2, 1),
                // Çukur 50-52.6 (alt geçit yok: uçurum); ufalanan kaya 62-65 yolun üstünde (yol ona bağlı değil)
                surfaces = new[] { new Surface(S - 1, 50, 3, 3.4f), new Surface(52.6f, 3 * S + 1, 3, 3.4f), crumble },
                spawns = new[] { new RoomSpawn(EnemyRole.Bicakci, 40, 3), new RoomSpawn(EnemyRole.Bicakci, 75, 3) },
                exits = new[] { new RoomExit(ExitSide.L, 3, 8, "start", new Vector2(S - 1.5f, 3)), new RoomExit(ExitSide.R, 3, 8, "shaft", new Vector2(3 * S + 1.5f, 3)) },
            };
            // Kuyu: üst üste tek yönlü basamaklar (1.65 ve 1.6 arayla; 19.5 -> 22.3 çift zıplama), tepede 96-104 üst geçit; yanda ip
            var steps = new List<Surface> { new Surface(3 * S - 1, 4 * S + 1, 3, 3.4f) };
            for (int k = 1; k <= 10; k++) steps.Add(new Surface(97, 103, 3 + 1.65f * k, .4f, true));
            steps.Add(new Surface(97, 103, 22.3f, .4f, true) { doubleJump = true });   // işaretli çift zıplama basamağı (2.8)
            for (int k = 1; k <= 12; k++) steps.Add(new Surface(97, 103, 22.3f + 1.6f * k, .4f, true));
            steps.Add(new Surface(111, 4 * S, 14.6f, .4f, true, true));   // ipin tepesindeki iskele
            var shaft = new Room
            {
                id = "shaft", region = 0, bounds = Cell(3, 0, 1, 2), surfaces = steps.ToArray(),
                ropes = new[] { new Rope(110, 3, 16) },
                exits = new[] { new RoomExit(ExitSide.L, 3, 8, "corridor", new Vector2(3 * S - 1.5f, 3)), new RoomExit(ExitSide.U, 96, 104, "keeper", new Vector2(106, 2 * H + 3)) },
            };
            var keeper = new Room
            {
                id = "keeper", region = 0, bounds = Cell(3, 2, 1, 1), keeper = true,
                surfaces = new[] { new Surface(3 * S - 1, 96, 2 * H + 3, 3.4f), new Surface(104, 4 * S + 1, 2 * H + 3, 3.4f) },
                spawns = new[] { new RoomSpawn(EnemyRole.Kircil, 90, 2 * H + 3, -1, true) },
                exits = new[] { new RoomExit(ExitSide.D, 96, 104, "shaft", new Vector2(100, 41.5f)) },
            };
            return new RoomMap { rooms = new[] { start, corridor, shaft, keeper }, start = "start", startAt = new Vector2(4, 3) }.Seal();
        }
    }

    // Kalıcı oda ilerlemesi: ölen düşmanlar, düşen kayalar, gezilen odalar. Oyuncunun ölümünden etkilenmez; kayda yazılır
    public sealed class RoomProgress
    {
        public readonly HashSet<string> killed = new(), fallen = new(), visited = new();

        public static RoomProgress From(string[] killed, string[] fallen, string[] visited)
        {
            var p = new RoomProgress();
            foreach (var k in killed ?? Array.Empty<string>()) p.killed.Add(k);
            foreach (var f in fallen ?? Array.Empty<string>()) p.fallen.Add(f);
            foreach (var v in visited ?? Array.Empty<string>()) p.visited.Add(v);
            return p;
        }
    }
}
