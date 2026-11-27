using System.Collections.Generic;
using UnityEngine;

namespace KaramaniReborn
{
    public sealed class StageArt
    {
        public readonly Transform root;
        public float MaxWalkEdgeError { get; private set; }
        readonly SpriteRenderer background;
        readonly ZoneDefinition zone;
        readonly EnvironmentArt environment;
        // Görünüş (ışık, pus, toz renkleri): 2. kısım yeniden düzenlenince bölgeler eski görünüşlerini taşır.
        // 4 Yağma Yolu: sıcak kül (eski 6), 5 Sisli Koru: yeşil sis (eski 4), 6 mağara: soğuk koyu mavi (eski 5)
        readonly int look;
        readonly Color plane;
        readonly List<Weather> particles = new();
        readonly List<Light> lights = new();
        readonly List<Transform> banners = new();
        readonly List<Layer> foreground = new();
        readonly List<SpriteRenderer> shafts = new();
        readonly SpriteRenderer haze, horizon;
        readonly System.Random rng;
        sealed class Weather { public Transform transform; public Vector2 position, velocity; public float phase; public bool mist; }
        sealed class Layer { public Transform transform; public Vector2 home; public float parallax; }
        sealed class Light { public SpriteRenderer glow; public float phase; public Vector2 point; }

        public StageArt(ZoneDefinition definition, Transform parent, EnvironmentArt environment = null)
        {
            this.environment = environment;
            zone = definition; rng = new System.Random(1566 + zone.index); look = ZoneDefinition.LookFor(zone.index);
            // Oyun düzlemindeki taş ve eşyalar biraz koyulaşır; aydınlatılan karakterler bunların önünde okunur
            plane = zone.ambient * .78f; plane.a = 1;
            root = new GameObject(zone.title + " · Painted stage").transform; root.SetParent(parent, false);
            // Işıksız yerde: ilk bölümde batan güneşin sıcak ışığı sağdan, diğerlerinde soğuk ay ışığı üstten
            // 2. kısım (görünüşe göre): sisli koruda yeşilimsi dağınık ışık, mağarada soğuk ve zayıf tavan ışığı, yağma yolunda kül ve ateş sıcaklığı
            if (look == 0) LightField.Reset(new Vector2(1, .35f), new Color(1, .6f, .3f), .42f);
            else if (look == 4) LightField.Reset(new Vector2(-.2f, 1), new Color(.6f, .8f, .68f), .30f);
            else if (look == 5) LightField.Reset(new Vector2(-.1f, 1), new Color(.5f, .65f, .9f), .26f);
            else if (look == 6) LightField.Reset(new Vector2(.6f, .5f), new Color(1, .68f, .32f), .40f);
            else LightField.Reset(new Vector2(-.35f, 1), new Color(.62f, .72f, 1f), .32f);
            // Arka plan önceden piksellenmiş halde, birebir ölçekle çizilir (her doku pikseli bir oyun pikseli)
            background = ArtLibrary.Draw("Distant painted vista", ArtLibrary.PixelBackground(zone.artIndex, ArtLibrary.BackgroundHeight, environment?.backgroundPath), root, Vector2.zero, -100);
            // Mağara (odalı bölüm): uzak resim yer tutucu olarak koyulaşır; bölge sanatı ayrı iş
            if (zone.rooms != null) background.color = new Color(.58f, .62f, .70f);
            // Uzaklık pusu: arka plan sisin rengine karışır, oynanan düzlem öne çıkar
            Color hazeColor = look switch { 0 => new Color(.42f, .28f, .38f), 1 => new Color(.27f, .24f, .25f), 2 => new Color(.22f, .30f, .37f), 4 => new Color(.27f, .38f, .33f), 5 => new Color(.13f, .18f, .27f), 6 => new Color(.40f, .28f, .15f), _ => new Color(.50f, .53f, .62f) };
            Color mistColor = look switch { 0 => new Color(.62f, .45f, .48f), 1 => new Color(.42f, .38f, .38f), 2 => new Color(.42f, .54f, .62f), 4 => new Color(.55f, .68f, .60f), 5 => new Color(.30f, .38f, .52f), 6 => new Color(.62f, .46f, .26f), _ => new Color(.7f, .74f, .84f) };
            Color shade = look switch { 0 => new Color(.05f, .035f, .055f), 1 => new Color(.03f, .028f, .03f), 2 => new Color(.02f, .035f, .045f), 4 => new Color(.015f, .03f, .022f), 5 => new Color(.012f, .018f, .03f), 6 => new Color(.04f, .028f, .015f), _ => new Color(.04f, .045f, .065f) };
            Color shaft = look switch { 0 => new Color(1, .72f, .5f, .05f), 1 => new Color(1, .6f, .36f, .04f), 2 => new Color(.62f, .8f, 1, .06f), 4 => new Color(.7f, .95f, .78f, .05f), 5 => new Color(.55f, .72f, 1, .03f), 6 => new Color(1, .74f, .38f, .05f), _ => new Color(.85f, .9f, 1, .06f) };
            haze = ArtLibrary.Draw("Distance haze", ArtLibrary.Haze, root, Vector2.zero, -96, new Color(hazeColor.r, hazeColor.g, hazeColor.b, look == 1 ? .36f : .55f));
            haze.transform.localScale = new Vector3(56, 26, 1);
            horizon = ArtLibrary.Draw("Horizon mist", ArtLibrary.Fog, root, Vector2.zero, -95, new Color(mistColor.r, mistColor.g, mistColor.b, .3f));
            horizon.transform.localScale = new Vector3(46, 4.6f, 1);
            Sprite stone = ArtLibrary.LoadWhole("stone"); var props = ArtLibrary.Props();
            // Odalı bölümde yürünen yerler, yol taşı ve kapılar odayla birlikte GameWorld'de çizilir (GameWorld.Rooms.cs);
            // burada yalnız uzak resim, pus, toz ve ön plan kalır
            if (zone.rooms == null)
            {
                foreach (var surface in zone.surfaces)
                {
                    if (surface.wood)
                    {
                        if (environment?.customPlatforms == true) continue;
                        var wood = ArtLibrary.Draw("Walkable timber", props[6], root, new Vector2((surface.left + surface.right) * .5f, surface.y - 1.4f), 65, plane);
                        float ws = (surface.right - surface.left) / wood.sprite.bounds.size.x;
                        wood.transform.localScale = new Vector3(ws, ws, 1);
                        // The upper edge of the painting is the physical platform plane.
                        wood.transform.position = new Vector2((surface.left + surface.right) * .5f, surface.y - wood.sprite.bounds.size.y * ws);
                    }
                    else if (surface.oneWay)
                    {
                        // Yeni parkurda katı duvar aynı veriden ayrıca çizilir; dar üstüne geniş taş taşırtma.
                        if (environment == null || !SolidTop(surface)) TileStone(stone, surface);
                    }
                    else if (environment != null) TileEnvironmentGround(environment.Ground(), surface);
                    else TileRampart(ArtLibrary.LoadWhole("rampart"), surface, props[3]);
                }
                if (environment == null)
                {
                for (int i = 0; i < 14; i++)
                {
                    float x = -2 + i * 4.35f;
                    float y = zone.floor;
                    if (!GroundAt(x)) continue;
                    var obj = ArtLibrary.Draw(i % 2 == 0 ? "Wood crate" : "Barrel", props[i % 2], root, new Vector2(x, y), 74, plane);
                    float size = (i % 2 == 0 ? .92f : 1.05f) / obj.sprite.bounds.size.y;
                    obj.transform.localScale = new Vector3(size, size, 1);
                    if (i % 3 == 0)
                    {
                        var barrel = ArtLibrary.Draw("Second barrel", props[1], root, new Vector2(x + .8f, y), 73, plane);
                        float bs = .95f / barrel.sprite.bounds.size.y; barrel.transform.localScale = new Vector3(bs, bs, 1);
                    }
                }
                for (int i = 0; i < 10; i++)
                {
                    float x = -3 + i * 6.4f;
                    Prop(props[2], "Brazier", x, zone.floor, 1.15f, 78);
                    Torch(new Vector2(x, zone.floor + .94f));
                    var banner = Prop(props[4], "Crescent banner", x + 1.65f, zone.floor + .1f, 2.4f, 46);
                    banners.Add(banner.transform);
                }
                foreach (float x in new[] { 2f, 21f, 39f })
                {
                    Prop(props[7], "Yol taşı", x, zone.floor, 1.45f, 66);
                    LightField.Add(new Vector2(x, zone.floor + .72f), 2.2f, .55f, new Color(1, .78f, .38f), x);
                    var glow = ArtLibrary.Draw("Shrine glow", ArtLibrary.Glow, root, new Vector2(x, zone.floor + .72f), 72, new Color(1, .74f, .30f, .3f));
                    glow.transform.localScale = new Vector3(2, 2, 1);
                }
                foreach (float x in new[] { 8.8f, 25f, 39f, 45.3f }) Prop(props[5], "Ladder", x, zone.floor, 1.48f, 61);
                // Pusu noktaları: yarı karanlıkta koyu bir dal / çıkıntı siluet; oyuncu "orası tehlikeli" diye öğrenir
                for (int i = 0; i < zone.perches.Length; i++) PerchMarker(props[6], zone.perches[i], shade);
                Prop(props[4], "Inner gate banner", zone.length - .8f, zone.floor, 3.9f, 62);
                Prop(props[3], "Gate lantern", zone.length - .8f, zone.floor + 2.85f, .70f, 65);
                }
            }
            // Katmanlı sis: yerde sürünen bantlar, bir kısmı karakterlerin önünden geçer
            for (int i = 0; i < 30; i++)
            {
                Vector2 at = new Vector2(Rand(-8, 64), Rand(-3.4f, .2f));
                var mist = ArtLibrary.Draw("Layered mist", ArtLibrary.Fog, root, at, i % 3 == 0 ? 155 : 58, new Color(mistColor.r, mistColor.g, mistColor.b, i % 3 == 0 ? .07f : .11f));
                mist.transform.localScale = new Vector3(Rand(4, 9), Rand(.6f, 1.5f), 1);
                particles.Add(new Weather { transform = mist.transform, position = at, velocity = new Vector2(Rand(.03f, .11f), 0), phase = Rand(0, 6), mist = true });
            }
            // Kar, kül ve kıvılcım: tek ya da iki oyun pikseli boyunda, piksel ızgarasına oturur
            for (int i = 0; i < (zone.snow ? 190 : 90); i++)
            {
                Vector2 at = new Vector2(Rand(-8, 64), Rand(-3, 5.5f));
                bool ash = look == 1 && i % 2 == 0;
                // 4: soluk yeşil sporlar, 5: soğuk mavi damlacık tozu, diğerleri: kor
                Color color = zone.snow ? new Color(.86f, .92f, 1f, Rand(.55f, 1f)) : ash ? new Color(.55f, .52f, .5f, Rand(.5f, .9f))
                    : look == 4 ? new Color(.72f, .92f, .62f, Rand(.4f, .8f)) : look == 5 ? new Color(.62f, .78f, .95f, Rand(.35f, .7f)) : new Color(1, Rand(.45f, .8f), .2f, Rand(.7f, 1f));
                var p = ArtLibrary.Draw(zone.snow ? "Falling snow" : ash ? "Falling ash" : "Floating ember", ArtLibrary.White, root, at, 158, color);
                float size = PixelPipeline.PixelSize * (zone.snow && Rand(0, 1) > .72f ? 2 : 1); p.transform.localScale = new Vector3(size, size, 1);
                Vector2 velocity = zone.snow ? new Vector2(Rand(-.25f, .05f), Rand(-.75f, -.35f)) : ash || look == 5 ? new Vector2(Rand(-.1f, .15f), Rand(-.35f, -.12f)) : new Vector2(Rand(-.13f, .13f), Rand(.15f, .45f));
                particles.Add(new Weather { transform = p.transform, position = at, velocity = velocity, phase = Rand(0, 8) });
            }
            // Ön plan siluetleri: oyun düzleminin önünde, kameradan hızlı kayar; neredeyse siyah
            for (int i = 0; i < (environment == null ? 13 : 0); i++)
            {
                var s = ArtLibrary.Draw("Foreground silhouette", ArtLibrary.Silhouette((i * 7 + zone.index) % 3, zone.index * 31 + i), root, Vector2.zero, 205, shade);
                s.gameObject.layer = PixelPipeline.UILayer;   // HD karakterin önünde kalsın (doku zaten oyun pikseli ölçeğinde)
                foreground.Add(new Layer { transform = s.transform, home = new Vector2(-8 + i * 6.1f + Rand(-1, 1), -5.95f), parallax = 1.32f });
            }
            // Gökten süzülen ışık huzmeleri
            for (int i = 0; i < 6; i++)
            {
                var ray = ArtLibrary.Draw("Light shaft", ArtLibrary.Fog, root, new Vector2(2 + i * 10.5f + Rand(-2, 2), 4.5f), 150, shaft);
                ray.transform.localScale = new Vector3(Rand(1.4f, 2.6f), 26, 1); ray.transform.localRotation = Quaternion.Euler(0, 0, look == 0 ? 24 : -20);
                shafts.Add(ray);
            }
        }

        bool SolidTop(Surface surface)
        {
            foreach (var wall in zone.walls)
                if (Mathf.Abs(wall.yMax - surface.y) < .001f && wall.xMin <= surface.left && wall.xMax >= surface.right) return true;
            return false;
        }

        void TileEnvironmentGround(Sprite sprite, Surface surface)
        {
            float tileWidth = environment.moduleWidth, scale = tileWidth / sprite.bounds.size.x;
            float height = sprite.bounds.size.y * scale;
            float insetPixels = ArtLibrary.FlatTopInset(sprite), inset = insetPixels / sprite.pixelsPerUnit * scale;
            var below = ArtLibrary.Draw("Environment deep footing", ArtLibrary.White, root,
                new Vector2((surface.left + surface.right) * .5f, surface.y - height - 4), 56, new Color(.025f, .024f, .027f));
            below.transform.localScale = new Vector3(surface.right - surface.left, 8.2f, 1);
            // Bir oyun piksellik örtüşme alfa kenarından arka plan sızmasını önler.
            for (float left = surface.left; left < surface.right - .001f; left += tileWidth - PixelPipeline.PixelSize)
            {
                float width = Mathf.Min(tileWidth, surface.right - left);
                var rect = sprite.rect; rect.width *= width / tileWidth;
                var piece = Sprite.Create(sprite.texture, rect, new Vector2(0, 1), sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                var ground = ArtLibrary.Draw("Modular environment ground", piece, root, new Vector2(left, surface.y + inset), 60, plane);
                ground.transform.localScale = new Vector3(scale, scale, 1);
                float paintedEdge = ground.transform.TransformPoint(new Vector3(0, -insetPixels / sprite.pixelsPerUnit, 0)).y;
                MaxWalkEdgeError = Mathf.Max(MaxWalkEdgeError, Mathf.Abs(paintedEdge - surface.y));
            }
        }

        void TileStone(Sprite sprite, Surface s)
        {
            float tileWidth = s.oneWay ? 3.2f : 4.9f;
            float scale = tileWidth / sprite.bounds.size.x, height = sprite.bounds.size.y * scale;
            int rows = s.oneWay ? 1 : Mathf.CeilToInt(s.thickness / height);
            for (int row = 0; row < rows; row++)
            {
                float width = s.right - s.left;
                int columns = Mathf.CeilToInt(width / (tileWidth - .07f));
                for (int col = 0; col < columns; col++)
                {
                    float x = s.left + tileWidth * .5f + col * (tileWidth - .07f);
                    if (col == columns - 1) x = s.right - tileWidth * .5f;
                    var tile = ArtLibrary.Draw("Painted stone masonry", sprite, root, new Vector2(x, s.y - height * (.5f + row)), 60, plane * Mathf.Lerp(1, .28f, row / 4f));
                    tile.transform.localScale = new Vector3(scale, scale, 1);
                }
            }
        }

        void TileRampart(Sprite sprite, Surface surface, Sprite lantern)
        {
            const float tileWidth = 11;
            float scale = tileWidth / sprite.bounds.size.x, height = sprite.bounds.size.y * scale;
            float topInset = ArtLibrary.FlatTopInset(sprite) / sprite.pixelsPerUnit * scale;
            var depth = ArtLibrary.Draw("Undercroft depth", ArtLibrary.White, root,
                new Vector2((surface.left + surface.right) * .5f, surface.y - height * .5f), 57, new Color(.009f, .016f, .028f, .62f));
            depth.transform.localScale = new Vector3(surface.right - surface.left, height, 1);
            // Kemerlerin altı: geniş görüşte ekranın altına kadar koyu taş dolgu (boşluk görünmez)
            var below = ArtLibrary.Draw("Undercroft footing", ArtLibrary.White, root,
                new Vector2((surface.left + surface.right) * .5f, surface.y - height - 4), 56, new Color(.035f, .03f, .04f, 1) * plane);
            below.transform.localScale = new Vector3(surface.right - surface.left, 8.2f, 1);
            for (float left = surface.left; left < surface.right - .01f; left += tileWidth)
            {
                // The last module is a native rectangle into the source painting, never a
                // squeezed copy. The walkable painted edge and physical surface coincide.
                float width = Mathf.Min(tileWidth, surface.right - left);
                var rect = sprite.rect; rect.width *= width / tileWidth;
                var piece = Sprite.Create(sprite.texture, rect, new Vector2(0, 1), 100, 0, SpriteMeshType.FullRect);
                var masonry = ArtLibrary.Draw("Arched painted rampart", piece, root, new Vector2(left, surface.y + topInset), 60, plane);
                masonry.transform.localScale = new Vector3(scale, scale, 1);
                float paintedEdge = masonry.transform.TransformPoint(new Vector3(0, -ArtLibrary.FlatTopInset(sprite) / sprite.pixelsPerUnit, 0)).y;
                MaxWalkEdgeError = Mathf.Max(MaxWalkEdgeError, Mathf.Abs(paintedEdge - surface.y));
                for (int arch = 0; arch < 3; arch++)
                {
                    float x = left + tileWidth * (.19f + arch * .31f);
                    if (x > surface.right - .4f) continue;
                    Prop(lantern, "Undercroft lantern", x, surface.y - 2.75f, .43f, 58);
                    var light = ArtLibrary.Draw("Undercroft warmth", ArtLibrary.Glow, root, new Vector2(x, surface.y - 2.58f), 59, new Color(1, .47f, .15f, .38f));
                    light.transform.localScale = new Vector3(2.1f, 2.1f, 1);
                }
            }
        }

        // Pusu noktası işareti: koyu karanlık bir cep (yumuşak gölge) ve üstünde dal / kiriş silueti (mevcut ahşap prop, koyu tonlu).
        // Platformdan geniş ve ince çizilir; yürünebilir ahşaptan renk ve sürekli koyuluğuyla ayrılır.
        void PerchMarker(Sprite beam, Vector2 at, Color shade)
        {
            var pocket = ArtLibrary.Draw("Perch shadow", ArtLibrary.Glow, root, at + Vector2.down * .25f, 63, new Color(.0f, .005f, .01f, .55f));
            pocket.transform.localScale = new Vector3(3.2f, 1.9f, 1);
            var branch = ArtLibrary.Draw("Ambush perch", beam, root, at + Vector2.down * .2f, 64, new Color(shade.r * 2.2f + .03f, shade.g * 2.2f + .035f, shade.b * 2.2f + .04f, 1));
            float scale = 2.6f / beam.bounds.size.x; branch.transform.localScale = new Vector3(scale, scale, 1);
        }

        bool GroundAt(float x)
        { foreach (var s in zone.surfaces) if (!s.oneWay && x > s.left + .45f && x < s.right - .45f) return true; return false; }

        SpriteRenderer Prop(Sprite sprite, string name, float x, float y, float height, int order)
        {
            var sr = ArtLibrary.Draw(name, sprite, root, new Vector2(x, y), order, plane);
            float s = height / sprite.bounds.size.y; sr.transform.localScale = new Vector3(s, s, 1); return sr;
        }
        void Torch(Vector2 point)
        {
            var glow = ArtLibrary.Draw("Warm brazier light", ArtLibrary.Glow, root, point, 156, new Color(1, .47f, .11f, .22f));
            glow.transform.localScale = new Vector3(3.4f, 3.4f, 1); var light = new Light { glow = glow, point = point, phase = Rand(0, 8) }; lights.Add(light);
            LightField.Add(point + Vector2.up * .25f, 3.4f, 1f, new Color(1, .55f, .22f), light.phase);
            for (int i = 0; i < 4; i++)
            {
                var flame = ArtLibrary.Draw("Flame tongue", ArtLibrary.Fog, root, point + Vector2.up * .17f, 160, new Color(1, i == 0 ? .83f : .44f, .13f, .65f));
                flame.transform.localScale = new Vector3(.12f + i * .025f, .42f - i * .04f, 1); lights.Add(new Light { glow = flame, point = point + Vector2.up * .17f, phase = Rand(0, 6) });
            }
        }
        float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        public void Tick(float dt, float clock, Vector2 camera)
        {
            // Her şey piksel ızgarasına oturur: kamera ızgaraya kilitli olduğundan kayarken pikseller titremez
            float backgroundOffset = -(camera.x - 25) * (environment?.backgroundParallax ?? .09f);
            if (environment != null)
            {
                float margin = Mathf.Max(0, background.bounds.extents.x - GameView.OrthographicSize * GameView.Aspect - PixelPipeline.PixelSize * 2);
                backgroundOffset = Mathf.Clamp(backgroundOffset, -margin, margin);
            }
            background.transform.position = PixelPipeline.Snap(new Vector2(camera.x + backgroundOffset, camera.y + (environment == null ? .85f : .7f)));
            haze.transform.position = PixelPipeline.Snap(camera);
            horizon.transform.position = PixelPipeline.Snap(new Vector2(camera.x, zone.floor + 1.9f));
            foreach (var p in particles)
            {
                p.position += p.velocity * dt;
                if (!p.mist)
                {
                    p.position.x += Mathf.Sin(clock * .6f + p.phase) * dt * .05f;
                    if (p.position.y > 14f) p.position.y = -3; if (p.position.y < -3.1f) p.position.y = 13.7f;
                }
                else if (environment == null && p.position.x > 66) p.position.x = -9;
                // Yeni uzun çevrede aynı sınırlı parçacık havuzu kameranın çevresinde dolaşır.
                // Eski bölgelerin konumları ve rastgele sayı sırası korunur.
                if (environment != null) p.position.x = Mathf.Repeat(p.position.x + 8, 72) - 8;
                p.transform.position = PixelPipeline.Snap(p.position + (environment != null ? new Vector2(camera.x - 28, 0) : Vector2.zero));
            }
            float lift = camera.y - GameView.GroundCameraY;
            foreach (var l in foreground)
                l.transform.position = PixelPipeline.Snap(new Vector2(camera.x + (l.home.x - camera.x) * l.parallax, l.home.y - lift * (l.parallax - 1)));
            float shaftAlpha = look == 0 || look == 4 || look == 6 ? .05f : look == 1 ? .04f : look == 5 ? .03f : .06f;
            for (int i = 0; i < shafts.Count; i++)
            {
                var c = shafts[i].color; c.a = shaftAlpha * (.7f + .3f * Mathf.Sin(clock * .35f + i * 1.7f)); shafts[i].color = c;
                if (environment != null) shafts[i].transform.position = PixelPipeline.Snap(new Vector2(camera.x - 26 + i * 10.5f, 4.5f));
            }
            foreach (var l in lights)
            {
                float flicker = .8f + .2f * Mathf.Sin(clock * 11 + l.phase) + .05f * Mathf.Sin(clock * 23 + l.phase);
                l.glow.color = new Color(l.glow.color.r, l.glow.color.g, l.glow.color.b, l.glow.name == "Warm brazier light" ? .23f * flicker : .62f * flicker);
                l.glow.transform.position = l.point + Vector2.right * Mathf.Sin(clock * 7 + l.phase) * .028f;
            }
            for (int i = 0; i < banners.Count; i++) banners[i].localRotation = Quaternion.Euler(0, 0, Mathf.Sin(clock * 1.4f + i) * 1.5f);
        }
    }
}
