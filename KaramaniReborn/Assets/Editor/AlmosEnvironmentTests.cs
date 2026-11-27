using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KaramaniReborn.Editor
{
    public static class AlmosEnvironmentTests
    {
        const string Output = "Review/maps/almos-01/screens-19-v4";

        public static void Prepare()
        {
            foreach (string name in new[] { "background-v1", "ground-v1" }.Concat(AlmosArchitecture.Assets.Select(a => "architecture-v2/" + a)))
            {
                string path = "Assets/Resources/Environment/Almos01/" + name + ".png";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Default; importer.isReadable = true; importer.mipmapEnabled = false;
                importer.alphaIsTransparency = name != "background-v1"; importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed; importer.maxTextureSize = 4096;
                importer.wrapMode = TextureWrapMode.Clamp; importer.filterMode = FilterMode.Bilinear; importer.SaveAndReimport();
                var header = File.ReadAllBytes(path); var image = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                int w = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
                int h = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
                Check(image.width == w && image.height == h, "Kaynak görsel Unity'de yeniden boyutlandırılmadı: " + name);
            }
        }

        [MenuItem("Karamani/Alan Denemeleri/Álmos kasaba girişi")]
        public static void Preview()
        {
            Prepare(); ArtValidation.PrepareArt(); ArtValidation.PrepareCharacters();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Álmos çevre denemesi").AddComponent<GameRoot>(); root.Initialize(true);
            AlmosEnvironmentTrial.Apply(root); root.pixels.Render(); Selection.activeGameObject = root.gameObject;
        }

        public static void Run()
        {
            Prepare(); ArtValidation.PrepareArt(); ArtValidation.PrepareCharacters();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Almos environment verification").AddComponent<GameRoot>(); root.Initialize(true);
            Verify(root); Debug.Log("KARAMANI_ENVIRONMENT_SUCCESS");
        }

        public static void Verify(GameRoot root)
        {
            Prepare(); int oldCard = root.selectedCard;
            try
            {
                var progress = AlmosEnvironmentTrial.Apply(root);
                Check(root.reviewMode && !root.menu && root.world.enemies.Count == 0, "Kayıtsız ve düşmansız ayrı deneme");
                Check(GameRoot.CardCount == 9 && ZoneDefinition.Count == 7, "Mevcut kampanya kartları ve bölgeler korunur");
                var w = root.world; var a = w.player; var stage = root.stage;
                var grounds = stage.root.GetComponentsInChildren<SpriteRenderer>().Where(s => s.name == "Modular environment ground").OrderBy(s => s.transform.position.x).ToArray();
                var background = stage.root.GetComponentsInChildren<SpriteRenderer>().Single(s => s.name == "Distant painted vista");
                var caps = stage.root.GetComponentsInChildren<SpriteRenderer>().Where(s => s.name == "Timber walking cap").OrderBy(s => s.bounds.min.x).ToArray();
                var timber = w.zone.surfaces.Where(s => s.wood).OrderBy(s => s.left).ToArray();
                Check(caps.Length == timber.Length && caps.Length == 24, "Yirmi dört bağlı döşemenin ahşap yürüme kenarları var");
                for (int i = 0; i < caps.Length; i++)
                    Check(Mathf.Abs(caps[i].bounds.max.y - timber[i].y) < .001f && Mathf.Abs(caps[i].bounds.min.x - timber[i].left) < .001f && Mathf.Abs(caps[i].bounds.max.x - timber[i].right) < .001f,
                        "Ahşabın görünen basma çizgisi gerçek Surface aralığı/yüksekliğiyle aynı");
                foreach (string asset in AlmosArchitecture.Assets)
                {
                    var rgbaAsset = AlmosArchitecture.Load(asset).texture.GetPixels32();
                    Check(rgbaAsset.Any(p => p.a == 0) && rgbaAsset.Any(p => p.a == 255), "Mimari kaynak gerçek alfa içerir: " + asset);
                }
                var shells = stage.root.GetComponentsInChildren<SpriteRenderer>().Where(s => s.name == "Architectural house shell").OrderBy(s => s.bounds.min.x).ToArray();
                Check(shells.Length == 4, "Dört ayrı geçilebilir yapı çizilir");
                for (int i = 0; i < shells.Length; i++)
                    Check(shells[i].sprite.texture.name == "house-shell" && Mathf.Abs(shells[i].bounds.min.x - AlmosTraversal.Houses[i].xMin) < .001f && Mathf.Abs(shells[i].bounds.max.x - AlmosTraversal.Houses[i].xMax) < .001f,
                        "Her iç mekân kendi fiziksel giriş/çıkış aralığına bağlı boyalı yapıdır");
                var posts = stage.root.GetComponentsInChildren<SpriteRenderer>().Where(s => s.name == "Grounded gallery timber post").ToArray();
                Check(posts.Length == timber.Length * 2, "Her galeri iki taşıyıcıyla zemine bağlanır");
                foreach (var p in posts)
                {
                    var b = p.bounds;
                    Check(Mathf.Abs(b.min.y - AlmosTraversal.Floor) < .001f && w.zone.surfaces.Any(s => !s.oneWay && b.min.x >= s.left && b.max.x <= s.right),
                        "Taşıyıcı ayağı boşlukta değil gerçek kalıcı zeminde");
                    Check(timber.Any(s => b.center.x >= s.left && b.center.x <= s.right && Mathf.Abs(b.max.y + .08f - s.y) < .001f), "Taşıyıcı üstü gerçek döşemenin altına bağlı");
                }
                foreach (var overhead in stage.root.GetComponentsInChildren<SpriteRenderer>().Where(s => s.name == "Attached oak gallery" && s.bounds.max.y > AlmosTraversal.Floor + 3.5f))
                {
                    Check(AlmosTraversal.Floor + a.view.VisibleHeight + .1f < overhead.bounds.min.y,
                        "Bütün yüksek döşemelerin altında dik HD karaktere görsel baş mesafesi kalır");
                }
                Check(grounds.Length >= 3 && grounds.Select(s => s.sprite.texture).Distinct().Count() == 1, "Tek kaynak doku farklı zemin modüllerinde tekrar kullanılır");
                Check(stage.MaxWalkEdgeError < .001f, "Boyalı üst kenar fiziksel Surface yüksekliğinde");
                foreach (var surface in w.zone.surfaces.Where(s => !s.oneWay))
                {
                    var segment = grounds.Where(g => g.bounds.center.x >= surface.left && g.bounds.center.x <= surface.right).ToArray();
                    Check(segment.Length > 0 && Mathf.Abs(segment[0].bounds.min.x - surface.left) < .001f && Mathf.Abs(segment.Last().bounds.max.x - surface.right) < .001f,
                        "Her ayrı zemin parçası kendi fiziksel aralığını taşmadan kaplar");
                    for (int i = 1; i < segment.Length; i++)
                        Check(segment[i].bounds.min.x <= segment[i - 1].bounds.max.x && segment[i - 1].bounds.max.x - segment[i].bounds.min.x <= PixelPipeline.PixelSize + .001f,
                            "Aynı parçada en çok bir oyun pikseli örtüşme ve sıfır geometrik boşluk");
                }
                foreach (var gap in AlmosTraversal.Gaps)
                    Check(!grounds.Any(g => g.bounds.min.x < gap.y - .01f && g.bounds.max.x > gap.x + .01f), "Gerçek atlama boşluğuna zemin resmi taşmıyor");
                // Üstteki gerçek alfa sırası bütün modül boyunca yüzeyle uyumlu olmalı.
                var full = new EnvironmentArt(AlmosEnvironmentTrial.BackgroundPath, AlmosEnvironmentTrial.GroundPath).Ground();
                var tex = full.texture; var rgba = tex.GetPixels32(); var rect = full.rect;
                int referenceRow = Mathf.RoundToInt(rect.yMax - ArtLibrary.FlatTopInset(full) - 1);
                int opaque = 0, samples = 0;
                for (int x = (int)rect.x + 3; x < rect.xMax - 3; x += 3)
                { samples++; if (rgba[referenceRow * tex.width + x].a > 220) opaque++; }
                Check(opaque >= samples * .95f, "Hizalama sırasının gerçek alfa kaplaması en az yüzde95");
                Check(rgba.Any(p => p.a == 0) && rgba.Any(p => p.a == 255), "Zemin dosyasında gerçek saydamlık ve opak gövde var");
                Vector3 groundHome = grounds[0].transform.position;
                root.gameCamera.transform.position = new Vector3(10, GameView.GroundCameraY, -10); stage.Tick(0, 0, root.gameCamera.transform.position);
                float startOffset = background.transform.position.x - root.gameCamera.transform.position.x;
                root.gameCamera.transform.position = new Vector3(40, GameView.GroundCameraY, -10); stage.Tick(0, 0, root.gameCamera.transform.position);
                float endOffset = background.transform.position.x - root.gameCamera.transform.position.x;
                Check(Mathf.Abs((endOffset - startOffset) + 30 * .04f) <= PixelPipeline.PixelSize * 2 && grounds[0].transform.position == groundHome,
                    "Uzak manzara ayrı kayar; fiziksel zemin dünyada sabittir");

                VerifyTraversal(root, progress);
                Check(root.hud.TraversalMode && !root.hud.root.GetComponentsInChildren<UnityEngine.UI.Image>().Any(i => i.name == "Equipment painting"),
                    "Parkur arayüzü kapalı savaş becerilerini göstermez");
                w.notification = ""; w.notificationTime = 0;

                Directory.CreateDirectory(Output);
                int count = 0;
                foreach (var shot in new (float x, float h, string name)[] {
                    (7f,0f,"entrance"), (36f,0f,"ledge"), (61f,4.2f,"gallery"), (105f,0f,"market"),
                    (136f,2.8f,"workshop-entry"), (155f,4.2f,"workshop-upper"), (191f,1.7f,"waterway-jump"), (224f,0f,"waterway-exit"),
                    (247f,0f,"stone-passage"), (278f,0f,"stone-lower"), (286f,3.6f,"stone-upper"),
                    (320f,0f,"warehouse-lower"), (334f,4.2f,"warehouse-upper"), (369f,0f,"aqueduct"), (397f,0f,"aqueduct-exit"),
                    (420f,0f,"gatehouse-lower"), (434f,4.2f,"gatehouse-upper"), (488f,0f,"wall-foot"), (542f,0f,"east-exit") })
                {
                    a.position = new Vector2(shot.x, w.zone.floor + shot.h); a.velocity = Vector2.zero; a.grounded = shot.x != 191; a.Enter(shot.x == 191 ? ActionState.Jump : ActionState.Idle);
                    // Hareket testinin sonundaki havada kalışın iniş çökmesini bitir; ölçek dik beklemede ölçülür.
                    a.view.ResetContacts(); a.view.Render(a, .2f, count + 1);
                    root.TickCamera(0, true); stage.Tick(0, count + 1, root.gameCamera.transform.position);
                    AlmosEnvironmentTrial.UpdateHUD(root, new AlmosTraversalProgress());
                    root.hud.Tick(0); root.hud.Follow(root.gameCamera); root.pixels.Render();
                    Check(root.hud.root.GetComponentsInChildren<UnityEngine.UI.Text>().Any(t => t.text == root.hud.ObjectiveOverride),
                        "Deneme açıklaması gerçek arayüzde gösterilir; eski kapı göreviyle karışmaz");
                    Check(Mathf.Abs(root.gameCamera.aspect - 4f / 3) < .0001f && a.view.ScalePreserved,
                        "4:3 kamera ve karakterin çizim ölçeği korunur");
                    float occupancy = a.view.VisibleHeight / 21.6f;
                    if (a.grounded)
                        Check(a.view.Clip == "idle" && occupancy > .10f && occupancy < .14f,
                            "Bekleme pozunda yaklaşık yüzde12 karakter boyu: " + a.view.VisibleHeight);
                    else
                        Check(a.view.Clip == "apex" && occupancy > 0 && occupancy < .14f,
                            "Toplanan sıçrama tepesi pozu gerçek klipten ve esnetilmeden çizilir");
                    float half = GameView.OrthographicSize * GameView.Aspect;
                    Check(background.bounds.min.x <= root.gameCamera.transform.position.x - half && background.bounds.max.x >= root.gameCamera.transform.position.x + half,
                        "Kamera uçlarında uzak resmin yatay kenarı açılmaz");
                    Check(background.bounds.min.y <= root.gameCamera.transform.position.y - GameView.OrthographicSize && background.bounds.max.y >= root.gameCamera.transform.position.y + GameView.OrthographicSize,
                        "Boşluklarda uzak resmin alt/üst kenarı açılmaz");
                    var weather = stage.root.GetComponentsInChildren<SpriteRenderer>().Where(s => s.name == "Layered mist" || s.name == "Floating ember" || s.name == "Falling ash").ToArray();
                    Check(weather.Length == 120 && weather.All(s => Mathf.Abs(s.transform.position.x - root.gameCamera.transform.position.x) <= 36 + PixelPipeline.PixelSize),
                        "Uzun haritada sabit120 atmosfer parçacığı kameranın çevresindedir");
                    ArtValidation.Capture(root.gameCamera, Output + "/" + shot.name + ".png"); count++;
                }
                ReviewOutput.WriteText(Output + "/cases.txt", "PASS: 547.2 units / nineteen camera widths\nPASS: four painted interiors / twenty-four aligned timber floors / forty-eight grounded supports\nPASS: eighteen contextual gaps crossed with actual single jumps\nPASS: nineteen solid ruins / five high ledges grabbed-climbed-released\nPASS: five lower-upper choices covered in eight full routes, zero falls (not all32combinations)\nPASS: all interiors, lintels and HD headroom\nPASS: thirty-six safe recoveries / stale attachments cleared\nPASS: fixed120 camera-relative weather particles\nPASS: source dimensions-alpha / painted surface alignment\nPASS: 4:3 / approximately12percent HD proxy unchanged\nPASS: all19screen-boundary camera positions and end background coverage\nPASS: existing9cards /7zones and normal HUD unchanged\n");
                Debug.Log("KARAMANI_ENVIRONMENT_PASS · length547.2 /19screens /18gaps /19ruins /4interiors /8full-routes /36recoveries /fixed weather and modular checks");
            }
            finally { root.PreviewCard(oldCard); Check(root.hud.ObjectiveOverride == null && !root.hud.TraversalMode, "Normal bölüme dönüş deneme arayüzünü temizler"); }
        }

        static void VerifyTraversal(GameRoot root, AlmosTraversalProgress progress)
        {
            var w = root.world; var a = w.player; const float dt = 1f / 120;
            void Reset(float x, float y, bool grounded = true)
            {
                a.position = new Vector2(x, y); a.velocity = Vector2.zero; a.grounded = grounded; a.health = a.maxHealth;
                a.Enter(ActionState.Idle); a.coyote = a.jumpBuffer = a.dropTimer = a.grabCooldown = a.skid = a.airFlip = 0;
                a.view.ResetContacts();
            }
            void Step(InputFrame input) => progress.Step(w, dt, input);

            foreach (var gap in AlmosTraversal.Gaps)
            {
                Reset(gap.x - .65f, AlmosTraversal.Floor); a.velocity.x = 4.25f;
                bool landed = false;
                for (int i = 0; i < 170; i++)
                {
                    Step(new InputFrame { move = 1, jump = i == 0, jumpHeld = true });
                    if (a.grounded && a.position.x > gap.y + .1f) { landed = true; break; }
                }
                Check(landed && progress.Falls == 0, "Tek gerçek sıçrama boşluğu aşar: " + gap);
            }
            foreach (var ruin in AlmosTraversal.Ruins)
            {
                Reset(ruin.xMin - .8f, AlmosTraversal.Floor);
                for (int i = 0; i < 100; i++) Step(new InputFrame { move = 1 });
                Check(a.position.x <= ruin.xMin - KinematicMotor.BodyHalf + .001f, "Her taş yıkıntının gövdesi yürüyüşü keser: " + ruin.xMin);
            }
            Reset(20.8f, AlmosTraversal.Floor);
            for (int i = 0; i < 100; i++) Step(new InputFrame { move = 1 });
            Check(a.position.x <= 21.751f && a.grounded, "Yıkıntının yan gövdesi yürüyüşü durdurur");
            bool cleared = false;
            for (int i = 0; i < 180; i++)
            {
                Step(new InputFrame { move = 1, jump = i == 0, jumpHeld = true });
                if (a.position.x > 24.3f) { cleared = true; break; }
            }
            Check(cleared && progress.Falls == 0, "Alçak yıkıntı tek sıçramayla aşılır");
            Reset(23, AlmosTraversal.Floor + 1.1f);
            Step(new InputFrame { down = true, jump = true, jumpHeld = true });
            Check(a.dropTimer <= 0 && a.velocity.y > 0, "Katı yıkıntıdan aşağı komutuyla duvarın içine düşülmez");

            foreach (float launch in new[] { 36.2f, 130.2f, 266.2f, 307.2f, 407.2f })
            {
                Reset(launch, AlmosTraversal.Floor); a.velocity.x = 4.25f;
                bool grabbed = false, climbed = false;
                for (int i = 0; i < 300; i++)
                {
                    Step(new InputFrame { move = 1, jump = i == 0, jumpHeld = true, up = grabbed });
                    grabbed |= a.state == ActionState.Hang; climbed |= a.state == ActionState.Climb;
                    if (a.grounded && a.position.y > AlmosTraversal.Floor + 2.7f) break;
                }
                Check(grabbed && climbed && a.grounded && Mathf.Abs(a.position.y - (AlmosTraversal.Floor + 2.8f)) < .02f,
                    "Yüksek çıkıntı gerçek sıçrama/tutunma/tırmanma ile aşılır");
                Reset(launch, AlmosTraversal.Floor); a.velocity.x = 4.25f;
                for (int i = 0; i < 200 && a.state != ActionState.Hang; i++) Step(new InputFrame { move = 1, jump = i == 0, jumpHeld = true });
                Check(a.state == ActionState.Hang, "Bırakma deneyi gerçek kenarı yakalar");
                for (int i = 0; i < 80; i++) Step(new InputFrame { down = true });
                Check(a.grounded && a.state != ActionState.Hang && a.position.x < launch + .8f, "Kenardan bırakınca güvenli alt zemine iner");
            }

            foreach (var house in AlmosTraversal.Houses)
            foreach (float x in new[] { house.xMin + .3f, house.center.x, house.xMax - .4f })
            {
                float ceiling = AlmosTraversal.Floor + (x == house.center.x ? AlmosTraversal.RoofHeight : AlmosTraversal.DoorHeight);
                Reset(x, ceiling - KinematicMotor.BodyHeight(a) - .1f, false); a.velocity.y = 8.7f;
                for (int i = 0; i < 7; i++)
                {
                    Step(default);
                    Check(a.position.y + KinematicMotor.BodyHeight(a) <= ceiling + .001f, "İç mekân tavanı/lentosu başın geçmesini önler");
                }
            }
            foreach (var target in new[] { new Vector4(45.35f, 2.8f, 49.5f, AlmosTraversal.GalleryHeight), new Vector4(51.85f, AlmosTraversal.GalleryHeight, 55.5f, AlmosTraversal.GalleryHeight), new Vector4(57.4f, AlmosTraversal.GalleryHeight, 60, AlmosTraversal.UpperGalleryHeight) })
            {
                float startY = AlmosTraversal.Floor + target.y;
                Reset(target.x, startY); a.velocity.x = 4.25f;
                bool arrived = false;
                for (int i = 0; i < 160; i++)
                {
                    Step(new InputFrame { move = a.position.x < target.z ? 1 : 0, jump = i == 0, jumpHeld = true });
                    if (a.grounded && a.position.x > target.x + .5f && Mathf.Abs(a.position.y - (AlmosTraversal.Floor + target.w)) < .02f) { arrived = true; break; }
                }
                Check(arrived, "Bağlı galeri geçişi tek sıçramayla erişilir: " + target);
            }
            foreach (float galleryX in new[] { 60f, 155f, 334f, 434f })
            {
                Reset(galleryX, AlmosTraversal.Floor + AlmosTraversal.UpperGalleryHeight); w.notification = ""; w.notificationTime = 0;
                for (int i = 0; i < 105; i++)
                {
                    Step(new InputFrame { jump = i == 0, jumpHeld = true });
                    Check(a.position.y + a.view.VisibleHeight + .2f < AlmosTraversal.Floor + AlmosTraversal.RoofHeight,
                        "Üst galeriden tek sıçramada HD çizime de tavan altında baş mesafesi kalır");
                    if (i == 52)
                    {
                        Directory.CreateDirectory(Output); root.TickCamera(0, true); root.stage.Tick(0, w.clock, root.gameCamera.transform.position);
                        AlmosEnvironmentTrial.UpdateHUD(root, progress); root.hud.Tick(0); root.hud.Follow(root.gameCamera); root.pixels.Render();
                        ArtValidation.Capture(root.gameCamera, Output + "/jump-" + galleryX + ".png");
                    }
                }
            }

            // Baştan sona aynı Step ile, ışınlanmadan/çift sıçramadan/özel atılıştan bağımsız.
            // Eski dört seçim + yeni üç dalın ayrı üst seçimi + bütün üst yollar.
            // Bağımsız beş dalın iki yönünü kapsar;32birleşimin tamamı sınandı denmez.
            foreach (int choice in new[] { 0, 1, 2, 3, 4, 8, 16, 31 })
            {
                bool upper = (choice & 1) != 0, workshopUpper = (choice & 2) != 0, stoneUpper = (choice & 4) != 0, warehouseUpper = (choice & 8) != 0, gateUpper = (choice & 16) != 0;
                progress = new AlmosTraversalProgress(); Reset(4, AlmosTraversal.Floor);
                var launches = (upper ? new[] { 11.35f, 21.25f, 36.2f, 45.35f, 51.85f, 57.4f, 73.35f } : new[] { 11.35f, 21.25f, 36.2f, 49.35f, 73.35f })
                    .Concat(new[] { 95.25f, 107.35f, 112.25f, 119.25f, 130.2f })
                    .Concat(workshopUpper ? new[] { 139.35f, 145.85f, 151.4f } : new[] { 147.35f })
                    .Concat(new[] { 175.25f, 189.35f, 203.25f, 212.35f, 239.25f, 250.35f, 266.2f })
                    .Concat(stoneUpper ? new[] { 275.35f, 282.35f } : new[] { 279.35f })
                    .Concat(new[] { 291.25f, 301.35f, 307.2f })
                    .Concat(warehouseUpper ? new[] { 316.35f, 324.35f, 329.9f, 341.85f } : new[] { 321.35f })
                    .Concat(new[] { 351.25f, 360.35f, 372.25f, 384.35f, 407.2f })
                    .Concat(gateUpper ? new[] { 416.35f, 424.35f, 429.9f } : new[] { 421.35f })
                    .Concat(new[] { 449.25f, 458.35f, 473.25f, 483.35f, 493.25f, 505.35f, 522.25f, 532.35f }).ToArray();
                int next = 0;
                var lowerFloor = new bool[5]; var upperFloor = new bool[5];
                var entered = new bool[4]; var exited = new bool[4];
                var lowerRanges = new[] { new Vector2(46,50), new Vector2(140,148), new Vector2(276,280), new Vector2(317,322), new Vector2(417,422) };
                var upperRanges = new[] { new Vector2(48.5f,52.5f), new Vector2(142.5f,146.5f), new Vector2(278.5f,283), new Vector2(319.5f,325), new Vector2(419.5f,425) };
                for (int i = 0; i < 22000 && !progress.Finished; i++)
                {
                    bool jump = next < launches.Length && a.position.x >= launches[next] && a.grounded;
                    if (jump) next++;
                    Step(new InputFrame { move = 1, jump = jump, jumpHeld = true, up = true });
                    for (int branch = 0; branch < 5; branch++)
                    {
                        lowerFloor[branch] |= a.grounded && a.position.x > lowerRanges[branch].x && a.position.x < lowerRanges[branch].y && Mathf.Abs(a.position.y - AlmosTraversal.Floor) < .02f;
                        upperFloor[branch] |= a.grounded && a.position.x > upperRanges[branch].x && a.position.x < upperRanges[branch].y && Mathf.Abs(a.position.y - (AlmosTraversal.Floor + AlmosTraversal.GalleryHeight)) < .02f;
                    }
                    for (int building = 0; building < AlmosTraversal.Houses.Length; building++)
                    {
                        var bounds = AlmosTraversal.Houses[building];
                        entered[building] |= a.position.x >= bounds.xMin && a.position.x < bounds.xMax && AlmosTraversal.Inside(a.position);
                        exited[building] |= entered[building] && a.position.x > bounds.xMax;
                    }
                }
                Check(progress.Finished && progress.Falls == 0 && entered.All(b => b) && exited.All(b => b) && next == launches.Length,
                    "19ekranlık rota baştan sona tamamlanır: seçim=" + choice + " x=" + a.position.x + " y=" + a.position.y + " atlayış=" + next + "/" + launches.Length + " düşüş=" + progress.Falls);
                for (int branch = 0; branch < 5; branch++)
                    Check((choice & (1 << branch)) != 0 ? upperFloor[branch] : lowerFloor[branch], "Gerçek seçilen alt/üst yol izlendi: seçim=" + choice + " dal=" + branch);
                Debug.Log("ALMOS_ROUTE_PASS choice=" + choice + " x=" + a.position.x + " jumps=" + next + " falls=0");
            }
            Check(AlmosTraversal.Area(new Vector2(47, AlmosTraversal.Floor)).Contains("İÇ MEKÂN") && AlmosTraversal.Area(new Vector2(68, AlmosTraversal.Floor)).Contains("AÇIK ALAN"), "Açık/kapalı alan bilgisi eşiklerde değişir");

            foreach (var point in AlmosTraversal.RecoveryPoints) Check(AlmosTraversal.Safe(w.zone, point), "Dönüş noktası kalıcı ve gövdesi açık: " + point);
            Check(!AlmosTraversal.Safe(w.zone, new Vector2(13, AlmosTraversal.Floor)) && !AlmosTraversal.Safe(w.zone, new Vector2(23, AlmosTraversal.Floor)), "Boşluk ve katı yıkıntı güvenli dönüş sayılmaz");
            progress = new AlmosTraversalProgress();
            for (int index = 0; index < AlmosTraversal.RecoveryPoints.Length; index++)
            {
                var point = AlmosTraversal.RecoveryPoints[index]; Reset(point.x, point.y); Step(default);
                Check(progress.RecoveryIndex == index, "İlerideki güvenli nokta etkinleşir");
                Reset(13, AlmosTraversal.Floor - 2.6f, false); a.ledge = a.climbFrom = Vector2.one; a.rope = 3; a.Enter(ActionState.Fall);
                Step(default);
                Check(Vector2.Distance(a.position, point) < .001f && a.grounded && a.state == ActionState.Idle && a.ledge == Vector2.zero && a.rope == -1,
                    "Düşüş son güvenli noktaya döner ve eski tutunmayı temizler");
                Reset(4, AlmosTraversal.Floor); Step(default);
                Check(progress.RecoveryIndex == index, "Geri yürümek etkin güvenli noktayı geriletmez");
            }
            Reset(5, AlmosTraversal.Floor); int ammo = a.ammo;
            Step(new InputFrame { spirit = true, shoot = true, light = true, heavy = true, interact = true });
            Check(!a.Attacking && a.ammo == ammo && !w.transitionRequested, "Parkur girdisi eski savaş/kayıt/bölüm eylemlerini tetiklemez");
            Step(new InputFrame { jump = true, jumpHeld = true });
            for (int i = 0; i < 20; i++) Step(new InputFrame { jumpHeld = true });
            float beforeY = a.velocity.y;
            Step(new InputFrame { jump = true, jumpHeld = true });
            Check(a.velocity.y < beforeY && a.airFlip <= 0, "Denemede havadaki ikinci zıplama kapalıdır; normal Karamani kiti değişmez");
            Reset(AlmosTraversal.Length - 4, AlmosTraversal.Floor); root.TickCamera(0, true);
            float finalCameraX = w.zone.cameraMaxX - GameView.OrthographicSize * GameView.Aspect;
            Check(Mathf.Abs(root.gameCamera.transform.position.x - finalCameraX) < .001f && Mathf.Abs(w.zone.length / (2 * GameView.OrthographicSize * GameView.Aspect) - 19) < .0001f,
                "Parkur on dokuz kamera genişliğindedir; son kamera dünya sınırına hizalanır");
            var vista = root.stage.root.GetComponentsInChildren<SpriteRenderer>().Single(s => s.name == "Distant painted vista");
            for (int screen = 0; screen <= 19; screen++)
            {
                Reset(screen * 28.8f, AlmosTraversal.Floor); root.TickCamera(0, true); root.stage.Tick(0, w.clock, root.gameCamera.transform.position);
                float half = GameView.OrthographicSize * GameView.Aspect, x = root.gameCamera.transform.position.x;
                Check(vista.bounds.min.x <= x - half && vista.bounds.max.x >= x + half, "19ekran boyunca arka plan yatay kenarı açılmaz: " + screen);
            }
        }

        static void Check(bool condition, string message)
        { if (!condition) throw new InvalidOperationException("ALMOS_ENVIRONMENT_FAIL: " + message); }
    }
}
