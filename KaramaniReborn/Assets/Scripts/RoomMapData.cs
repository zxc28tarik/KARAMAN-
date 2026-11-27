using System;
using System.Collections.Generic;
using UnityEngine;

namespace KaramaniReborn
{
    // Oda haritasının veri dosyası (Resources/Maps/*.json). Harita bir kez burada tanımlanır: oyun bu dosyayı okur,
    // taslak çizim betiği (Tools/cave_map.py) de aynı dosyayı okur; böylece Review/cave-map.png oyundan hiç sapmaz.
    // Dosyadaki konumlar odaya göredir (odanın sol alt köşesi 0,0); yükleyici dünya konumuna çevirir. Geçidin "at"
    // noktası hedef odaya göredir. Eksik alanlar sıfır / false / boş kalır (kalınlık 0: tek yönlüde .5, zeminde 3.4).
    public static class RoomMapData
    {
        public const string CavePath = "Maps/cave";
        sealed class CachedMap { public string text; public RoomMap map; public string error; }
        static readonly Dictionary<string, CachedMap> cache = new();
        public static int ParseCount { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() { cache.Clear(); ParseCount = 0; }

        // Çatlak Kaya Mağaraları (2. kısım, bölüm 7-9; spec §8.3)
        public static RoomMap Cave()
        {
            var asset = Resources.Load<TextAsset>(CavePath);
            var map = LoadCached(asset ? asset.text : null, "Resources/" + CavePath + ".json");
            if (map.regions.Length != 3 || string.IsNullOrEmpty(map.finale)) throw new RoomMapLoadException(CavePath, "regions/finale: üç bölge girişi ve final bekçisi gerekli.");
            return map;
        }

        // Başarısız veri de önbelleğe alınır; eski sağlam harita yeni bozuk verinin yerine sessizce kullanılmaz.
        public static RoomMap LoadCached(string json, string source)
        {
            if (!cache.TryGetValue(source, out var entry) || entry.text != json)
            {
                entry = new CachedMap { text = json }; cache[source] = entry; ParseCount++;
                try { entry.map = FromJson(json, source); }
                catch (RoomMapLoadException e) { entry.error = e.Message; }
            }
            if (entry.error != null) throw new RoomMapLoadException(entry.error);
            // Oyun/test haritası değiştirilebilir; önbellekteki şablon hiçbir çağırana verilmez.
            return Copy(entry.map);
        }

        public static RoomMap FromJson(string json, string source = "harita JSON")
        {
            try
            {
                Need(!string.IsNullOrWhiteSpace(json) && json.TrimStart().StartsWith("{") && json.TrimEnd().EndsWith("}"), "JSON: nesne eksik veya yarım.");
                return ParseMap(json);
            }
            catch (RoomMapLoadException) { throw; }
            catch (Exception e) when (e is ArgumentException || e is FormatException)
            { throw new RoomMapLoadException(source, e.Message); }
        }

        static RoomMap ParseMap(string json)
        {
            var data = JsonUtility.FromJson<MapData>(json);
            Need(data != null && data.rooms != null && data.rooms.Length > 0, "rooms: en az bir oda gerekli.");
            Need(!string.IsNullOrWhiteSpace(data.start), "start: başlangıç odası gerekli.");
            Pair(data.startAt, "startAt");
            var map = new RoomMap { start = data.start, finale = data.finale, stableKeys = true };
            var origins = new Dictionary<string, Vector2>();
            foreach (var r in data.rooms)
            {
                Need(r != null && !string.IsNullOrWhiteSpace(r.id), "rooms.id: boş oda kimliği.");
                Need(!origins.ContainsKey(r.id), r.id + ": yinelenen oda kimliği.");
                Need(r.cell != null && r.cell.Length == 2 && r.size != null && r.size.Length == 2, r.id + ": cell/size iki sayı olmalı.");
                Need(r.size[0] > 0 && r.size[1] > 0, r.id + ": size pozitif olmalı.");
                origins.Add(r.id, Origin(r));
            }
            Need(origins.ContainsKey(data.start), "start: bulunamayan oda " + data.start);
            var rooms = new List<Room>();
            foreach (var r in data.rooms)
            {
                if (r.shrine) Pair(r.rest, r.id + ".rest");
                if (r.loot) Pair(r.lootAt, r.id + ".lootAt");
                Vector2 o = origins[r.id];
                var room = new Room
                {
                    id = r.id, name = r.name, region = r.region,
                    bounds = RoomMap.Cell(Int(r.cell, 0), Int(r.cell, 1), Mathf.Max(1, Int(r.size, 0)), Mathf.Max(1, Int(r.size, 1))),
                    shrine = r.shrine, keeper = r.keeper, loot = r.loot,
                    rest = o + Point(r.rest), lootAt = o + Point(r.lootAt),
                };
                var surfaces = new List<Surface>();
                foreach (var s in r.surfaces ?? Array.Empty<SurfaceData>())
                {
                    Need(s != null && Finite(s.l, s.r, s.y, s.t) && s.l < s.r && s.t >= 0, r.id + ".surfaces: geçersiz sınır/kalınlık.");
                    surfaces.Add(new Surface(o.x + s.l, o.x + s.r, o.y + s.y, s.t > 0 ? s.t : s.oneWay ? .5f : 3.4f, s.oneWay, s.wood)
                    { crumble = s.crumble, doubleJump = s.doubleJump, key = string.IsNullOrEmpty(s.key) ? null : s.key });
                }
                room.surfaces = surfaces.ToArray();
                var walls = new List<Rect>();
                foreach (var w in r.walls ?? Array.Empty<WallData>())
                {
                    Need(w != null && Finite(w.x0, w.x1, w.y0, w.y1) && w.x0 < w.x1 && w.y0 < w.y1, r.id + ".walls: geçersiz dikdörtgen.");
                    walls.Add(Rect.MinMaxRect(o.x + w.x0, o.y + w.y0, o.x + w.x1, o.y + w.y1));
                }
                room.walls = walls.ToArray();
                var ropes = new List<Rope>();
                foreach (var p in r.ropes ?? Array.Empty<RopeData>())
                {
                    Need(p != null && Finite(p.x, p.bottom, p.top) && p.top > p.bottom, r.id + ".ropes: geçersiz ip.");
                    ropes.Add(new Rope(o.x + p.x, o.y + p.bottom, o.y + p.top));
                }
                room.ropes = ropes.ToArray();
                // Pusu noktası düşmanın kendi konumudur (perch: true); odanın perches listesine sırayla eklenir
                var perches = new List<Vector2>(); var spawns = new List<RoomSpawn>();
                foreach (var s in r.spawns ?? Array.Empty<SpawnData>())
                {
                    Need(s != null && Finite(s.x, s.y), r.id + ".spawns: geçersiz konum.");
                    var role = Named<EnemyRole>(s.role, r.id + ".spawns.role");
                    int perch = -1;
                    if (s.perch) { perch = perches.Count; perches.Add(o + new Vector2(s.x, s.y)); }
                    spawns.Add(new RoomSpawn(role, o.x + s.x, o.y + s.y, perch, s.keeper) { id = string.IsNullOrEmpty(s.id) ? null : r.id + "." + s.id });
                }
                room.perches = perches.ToArray(); room.spawns = spawns.ToArray();
                var exits = new List<RoomExit>();
                foreach (var e in r.exits ?? Array.Empty<ExitData>())
                {
                    Need(e != null && Finite(e.from, e.to), r.id + ".exits: geçersiz aralık.");
                    var side = Named<ExitSide>(e.side, r.id + ".exits.side"); Pair(e.at, r.id + ".exits.at");
                    Need(e.target != null && origins.ContainsKey(e.target), r.id + ".exits.target: bulunamayan oda " + e.target);
                    float shift = side is ExitSide.L or ExitSide.R ? o.y : o.x;
                    Vector2 target = origins.TryGetValue(e.target ?? "", out var t) ? t : Vector2.zero;
                    exits.Add(new RoomExit(side, shift + e.from, shift + e.to, e.target, target + Point(e.at)));
                }
                room.exits = exits.ToArray();
                rooms.Add(room);
            }
            map.rooms = rooms.ToArray();
            map.startAt = (origins.TryGetValue(data.start ?? "", out var so) ? so : Vector2.zero) + Point(data.startAt);
            var regions = new List<RoomRegion>();
            Need(data.regions != null && data.regions.Length > 0, "regions: bölge girişleri gerekli.");
            foreach (var g in data.regions)
            {
                Need(g != null && g.entry != null && origins.ContainsKey(g.entry), "regions.entry: bulunamayan oda.");
                Pair(g.at, "regions." + g.entry + ".at");
                regions.Add(new RoomRegion { name = g.name, entry = g.entry, at = (origins.TryGetValue(g.entry ?? "", out var go) ? go : Vector2.zero) + Point(g.at) });
            }
            map.regions = regions.ToArray();
            // Adsız düşman kalmasın (denetim stableKeys'te adı zorunlu tutar; Seal yalnız eksikleri sırayla doldurur)
            foreach (var r in map.rooms) foreach (var s in r.spawns) if (s.id == null) s.id = "";
            var errors = map.Validate();
            Need(errors.Count == 0, string.Join("; ", errors));
            foreach (bool fallen in new[] { false, true }) foreach (var region in map.regions)
            {
                var reached = map.Reachable(region.entry, region.at, fallen);
                var missing = new List<string>(); foreach (var room in map.rooms) if (!reached.Contains(room.id)) missing.Add(room.id);
                Need(missing.Count == 0, "regions." + region.entry + ": erişilmeyen odalar (ufalanan kayalar düşmüş=" + fallen + "): " + string.Join(",", missing));
            }
            return map;
        }

        static void Need(bool valid, string field) { if (!valid) throw new FormatException(field); }
        static bool Finite(params float[] values) { foreach (float v in values) if (float.IsNaN(v) || float.IsInfinity(v)) return false; return true; }
        static void Pair(float[] values, string field) => Need(values != null && values.Length == 2 && Finite(values), field + ": iki sonlu sayı gerekli.");
        static T Named<T>(string value, string field) where T : struct
        {
            Need(Enum.TryParse<T>(value, out var result) && Enum.IsDefined(typeof(T), result) && Enum.GetName(typeof(T), result) == value,
                field + ": tanınmayan değer " + value);
            return result;
        }

        static RoomMap Copy(RoomMap source)
        {
            var map = new RoomMap { start = source.start, startAt = source.startAt, finale = source.finale, stableKeys = source.stableKeys,
                rooms = new Room[source.rooms.Length], regions = new RoomRegion[source.regions.Length] };
            for (int i = 0; i < map.regions.Length; i++)
            { var g = source.regions[i]; map.regions[i] = new RoomRegion { name = g.name, entry = g.entry, at = g.at }; }
            for (int i = 0; i < map.rooms.Length; i++)
            {
                var r = source.rooms[i]; var c = new Room { id = r.id, name = r.name, region = r.region, bounds = r.bounds,
                    shrine = r.shrine, rest = r.rest, keeper = r.keeper, loot = r.loot, lootAt = r.lootAt,
                    surfaces = (Surface[])r.surfaces.Clone(), walls = (Rect[])r.walls.Clone(), perches = (Vector2[])r.perches.Clone(),
                    spawns = new RoomSpawn[r.spawns.Length], ropes = new Rope[r.ropes.Length], exits = new RoomExit[r.exits.Length] };
                for (int k = 0; k < c.spawns.Length; k++) { var s = r.spawns[k]; c.spawns[k] = new RoomSpawn(s.role, s.position.x, s.position.y, s.perch, s.keeper) { id = s.id }; }
                for (int k = 0; k < c.ropes.Length; k++) { var p = r.ropes[k]; c.ropes[k] = new Rope(p.x, p.bottom, p.top); }
                for (int k = 0; k < c.exits.Length; k++) { var e = r.exits[k]; c.exits[k] = new RoomExit(e.side, e.from, e.to, e.target, e.arrival); }
                map.rooms[i] = c;
            }
            return map;
        }

        static Vector2 Origin(RoomData r) => RoomMap.Cell(Int(r.cell, 0), Int(r.cell, 1), 1, 1).position;
        static int Int(int[] a, int i) => a != null && a.Length > i ? a[i] : 0;
        static Vector2 Point(float[] a) => a != null && a.Length >= 2 ? new Vector2(a[0], a[1]) : Vector2.zero;

        // ---------- Dosya biçimi (JsonUtility) ----------
        // Alanları JsonUtility doldurur (derleyici atanmadı sanır)
#pragma warning disable 0649
        [Serializable] class MapData { public string id, start, finale; public float[] startAt; public RegionData[] regions; public RoomData[] rooms; }
        [Serializable] class RegionData { public string name, entry; public float[] at; }
        [Serializable]
        class RoomData
        {
            public string id, name, note; public int region; public int[] cell, size;
            public bool shrine, keeper, loot; public float[] rest, lootAt;
            public SurfaceData[] surfaces; public WallData[] walls; public RopeData[] ropes; public SpawnData[] spawns; public ExitData[] exits;
        }
        [Serializable] class SurfaceData { public float l, r, y, t; public bool oneWay, wood, crumble, doubleJump; public string key, name; }
        [Serializable] class WallData { public float x0, y0, x1, y1; }
        [Serializable] class RopeData { public float x, bottom, top; }
        [Serializable] class SpawnData { public string id, role; public float x, y; public bool perch, keeper; }
        [Serializable] class ExitData { public string side, target; public float from, to; public float[] at; }
#pragma warning restore 0649
    }

    public sealed class RoomMapLoadException : Exception
    {
        public RoomMapLoadException(string source, string detail) : base(source + ": " + detail) { }
        internal RoomMapLoadException(string detail) : base(detail) { }
    }
}
