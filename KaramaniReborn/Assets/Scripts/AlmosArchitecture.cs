using System;
using System.Collections.Generic;
using UnityEngine;

namespace KaramaniReborn
{
    // Parkurun yüzeyleri binanın döşeme/kirişlerine bağlıdır. Ham PNG'ler değiştirilmez.
    public static class AlmosArchitecture
    {
        public const string AssetRoot = "Environment/Almos01/architecture-v2/";
        public static readonly string[] Assets = { "house-shell", "timber-gallery", "limestone-ruin" };
        static readonly Dictionary<string, Sprite> sprites = new();
        static Sprite footing, post;

        public static Sprite Load(string name)
        {
            if (sprites.TryGetValue(name, out var cached)) return cached;
            var texture = Resources.Load<Texture2D>(AssetRoot + name);
            if (!texture) throw new InvalidOperationException("Kasaba mimari kaynağı eksik: " + name);
            var rgba = texture.GetPixels32();
            int left = texture.width, bottom = texture.height, right = -1, top = -1;
            for (int y = 0; y < texture.height; y++)
                for (int x = 0; x < texture.width; x++)
                    if (rgba[y * texture.width + x].a > 16)
                    { left = Math.Min(left, x); right = Math.Max(right, x); bottom = Math.Min(bottom, y); top = Math.Max(top, y); }
            if (right < left) throw new InvalidOperationException("Mimari kaynak saydam: " + name);
            var sprite = Sprite.Create(texture, Rect.MinMaxRect(left, bottom, right + 1, top + 1), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
            sprite.name = name; sprites.Add(name, sprite); return sprite;
        }

        public static void Draw(ZoneDefinition zone, Transform parent)
        {
            var root = new GameObject("Álmos · kasabaya bağlı mimari parkur").transform; root.SetParent(parent, false);
            float floor = AlmosTraversal.Floor;
            var house = Load("house-shell"); var oak = Load("timber-gallery"); var stone = Load("limestone-ruin");
            var tint = new Color(.85f, .9f, .96f);
            foreach (var building in AlmosTraversal.Houses)
                Paint("Architectural house shell", house, new Rect(building.xMin, floor - .15f, building.width, building.height + 1.7f), -75, tint);

            // Yıkıntı bir kapı ayağı; yüksek duvar da evin galerisine bağlanan eski istinat duvarıdır.
            foreach (var wall in zone.walls)
            {
                bool roof = wall.width > 10;
                Paint(roof ? "House roof beam" : "Solid limestone architecture", roof ? Beam() : stone, wall, 66, tint);
                if (!roof && wall.yMin <= floor + .01f)
                    Paint("Limestone ledge cap", stone, new Rect(wall.xMin, wall.yMax - .12f, wall.width, .12f), 67, tint);
            }
            foreach (var s in zone.surfaces)
            {
                if (!s.wood) continue;
                float width = s.right - s.left;
                // Geniş mahzen üstü kirişlerin HD alt-yol baş mesafesini daraltma.
                float depth = Mathf.Min(s.y - floor >= AlmosTraversal.GalleryHeight - .01f ? .85f : 1.15f, width * oak.bounds.size.y / oak.bounds.size.x);
                Paint("Attached oak gallery", oak, new Rect(s.left, s.y - depth, width, depth), 64, tint);
                Paint("Timber walking cap", Beam(), new Rect(s.left, s.y - .1f, width, .1f), 68, tint);
                // Her döşeme iki gerçek zemin ayağına veya mevcut taş duvara dayanır.
                foreach (float x in new[] { s.left + .18f, s.right - .18f })
                {
                    bool ground = false;
                    foreach (var support in zone.surfaces)
                        if (!support.oneWay && x >= support.left + .1f && x <= support.right - .1f) ground = true;
                    if (!ground) continue;
                    float height = s.y - floor - .08f;
                    var column = Paint("Grounded gallery timber post", Post(), new Rect(x - .11f, floor, .22f, height), -65, tint * .85f);
                    column.transform.localScale = new Vector3(height / column.sprite.bounds.size.x, .22f / column.sprite.bounds.size.y, 1);
                    column.transform.localRotation = Quaternion.Euler(0, 0, 90);
                }
            }
            // İçeride görünen zemin evin döşemesidir; açık kalan orta parça çökmüş mahzendir.
            foreach (var building in AlmosTraversal.Houses)
                foreach (var surface in zone.surfaces)
                {
                    if (surface.oneWay) continue;
                    float left = Mathf.Max(building.xMin, surface.left), right = Mathf.Min(building.xMax, surface.right);
                    if (right > left) Paint("House lower floor", Beam(), new Rect(left, floor - .12f, right - left, .12f), 68, tint);
                }
            foreach (var gap in AlmosTraversal.Gaps)
            {
                if (AlmosTraversal.Inside(new Vector2(gap.x, floor)))
                {
                    var cellar = new GameObject("Collapsed house cellar").transform; cellar.SetParent(root, false);
                    Paint("Cellar darkness", ArtLibrary.White, new Rect(gap.x, floor - 2.5f, gap.y - gap.x, 2.5f), 53, new Color(.045f, .055f, .065f));
                    Paint("Cellar stone west", stone, new Rect(gap.x - .5f, floor - 2.2f, .5f, 2.2f), 64, tint * .75f);
                    Paint("Cellar stone east", stone, new Rect(gap.y, floor - 2.2f, .5f, 2.2f), 64, tint * .75f);
                }
                else
                {
                    bool bridge = gap.x == 74 || gap.x >= 174 && gap.x < 230.4f || gap.x == 361 || gap.x == 385 || gap.x == 459;
                    Drainage(gap, bridge);
                    if (bridge)
                    {
                        float reach = gap.x >= 174 ? 6 : 3;
                        Paint("Bridge decking west", Beam(), new Rect(gap.x - reach, floor - .12f, reach, .12f), 68, tint);
                        Paint("Bridge decking east", Beam(), new Rect(gap.y, floor - .12f, reach, .12f), 68, tint);
                    }
                }
            }

            foreach (var point in AlmosTraversal.RecoveryPoints)
            {
                Paint("Safe shelter cairn", stone, new Rect(point.x - .3f, floor, .6f, .28f), 70, tint);
                Paint("Safe shelter cairn top", stone, new Rect(point.x - .17f, floor + .24f, .34f, .18f), 71, tint);
            }

            SpriteRenderer Paint(string name, Sprite sprite, Rect bounds, int order, Color color)
            {
                var renderer = ArtLibrary.Draw(name, sprite, root, Vector2.zero, order, color);
                var source = sprite.bounds;
                renderer.transform.localScale = new Vector3(bounds.width / source.size.x, bounds.height / source.size.y, 1);
                renderer.transform.localPosition = new Vector3(bounds.center.x - source.center.x * renderer.transform.localScale.x, bounds.center.y - source.center.y * renderer.transform.localScale.y, 0);
                return renderer;
            }

            void Drainage(Vector2 gap, bool bridge)
            {
                var site = new GameObject(bridge ? "Broken courtyard bridge" : "Town drainage culvert").transform; site.SetParent(root, false);
                Paint("Water below broken crossing", ArtLibrary.White, new Rect(gap.x - 1.5f, floor - 2.4f, gap.y - gap.x + 3, .65f), 54, new Color(.13f, .19f, .22f));
                for (int ripple = 0; ripple < 5; ripple++)
                    Paint("Crossing water ripple", ArtLibrary.Fog, new Rect(gap.x + .12f + ripple * .4f, floor - 1.82f - (ripple % 2) * .16f, .35f, .06f), 56, new Color(.4f, .46f, .48f, .65f));
                Paint("Crossing abutment west", stone, new Rect(gap.x - .7f, floor - 2.6f, .7f, 2.6f), 64, tint * .8f);
                Paint("Crossing abutment east", stone, new Rect(gap.y, floor - 2.6f, .7f, 2.6f), 64, tint * .8f);
                // Kayıp kilit taşı ve kopan döşeme boşluğu açık bırakır; kemer altta, geri plandadır.
                float center = (gap.x + gap.y) * .5f;
                foreach (int side in new[] { -1, 1 })
                    for (int i = 0; i < 4; i++)
                    {
                        float angle = (12 + i * 14) * Mathf.Deg2Rad;
                        var brick = Paint("Broken culvert voussoir", stone, new Rect(center + side * Mathf.Cos(angle) * 1.6f - .25f, floor - 2.6f + Mathf.Sin(angle) * 1.6f, .5f, .35f), 55, tint * .55f);
                        brick.transform.localRotation = Quaternion.Euler(0, 0, side * (90 - angle * Mathf.Rad2Deg));
                    }
            }
        }

        static Sprite Beam()
        {
            if (footing) return footing;
            var source = Load("timber-gallery"); var r = source.rect;
            // Kaynak PNG'ye dokunmadan, merkezdeki düz tahta bandını yeniden kullan.
            r.x += r.width * .15f; r.width *= .7f; r.y = r.yMax - r.height * .12f; r.height *= .12f;
            return footing = Sprite.Create(source.texture, r, new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
        }

        static Sprite Post()
        {
            if (post) return post;
            var source = Beam(); var r = source.rect;
            // İnce parçayı boyuna kullanmak ayrı uzuv/karakter rig'i değildir; mimari doku modülüdür.
            r.x += r.width * .4f; r.width *= .2f;
            return post = Sprite.Create(source.texture, r, new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
        }
    }

}
