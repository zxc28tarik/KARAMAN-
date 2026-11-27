using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KaramaniReborn
{
    public sealed class GameHUD
    {
        readonly GameRoot game;
        public readonly Canvas canvas;
        public readonly RectTransform root;
        readonly Font font;
        readonly Color gold = new Color(.76f, .65f, .43f), ivory = new Color(.93f, .89f, .81f), muted = new Color(.62f, .63f, .64f);
        readonly GameObject playUI, menuUI, pauseUI, deathUI, completeUI, mapUI, mapButton, linearMini;
        readonly GameObject almosJournal, almosRestart, almosRestartComplete;
        readonly Text almosJournalText;
        public bool AlmosChapterMode { get; private set; }
        public void ConfigureAlmosChapter(bool enabled)
        {
            AlmosChapterMode = enabled; almosRestart.SetActive(enabled); almosRestartComplete.SetActive(enabled); ShowAlmosJournal(false, "");
            foreach (var t in completeUI.GetComponentsInChildren<Text>(true))
            {
                if (t.name == "SINIRDAKİ SİS DAĞILDI") t.text = enabled ? "DÖNÜŞ YOLU TAMAMLANDI" : "SINIRDAKİ SİS DAĞILDI";
                if (t.name == "Yedi kapı aşıldı. Yolculuk tamamlandı.")
                { t.text = "Yedi kapı aşıldı. Yolculuk tamamlandı."; t.fontSize = 19; t.rectTransform.sizeDelta = new Vector2(730,40); }
            }
            if (enabled) controls.text = "A/D süzül · Boşluk sıçra · J saldırı · K savun · Shift kaçış · E etkileşim/kayıt · W tırman · Tab görev defteri · Esc menü";
        }
        public void ShowAlmosComplete(string summary)
        {
            foreach (var t in completeUI.GetComponentsInChildren<Text>(true))
                if (t.name == "Yedi kapı aşıldı. Yolculuk tamamlandı.") { t.text = summary; t.fontSize = 17; t.rectTransform.sizeDelta = new Vector2(730,70); }
            completeUI.SetActive(true);
        }
        public void ShowAlmosJournal(bool show, string text)
        { almosJournalText.text = text; almosJournal.SetActive(show); }
        // Oda haritası: küçük haritadaki ve duraklatmadaki harita ekranındaki oda dikdörtgenleri (haritanın oda sırasıyla)
        readonly List<Image> miniRooms = new(), mapRooms = new();
        readonly Transform miniRoomParent, mapRoomParent;
        readonly Image fade;
        int boundRoom = -1;
        public int MinimapRooms { get; private set; }
        public string MinimapCurrent { get; private set; } = "";
        public int MapRooms { get; private set; }
        public bool MapOpen => mapUI.activeSelf;
        public float FadeAlpha => fade.enabled ? fade.color.a : 0;
        // Küçük harita (sağ üst) ve harita ekranının oda alanı (kanvas birimi)
        static readonly Rect MiniArea = new Rect(1650, 38, 220, 104), MapArea = new Rect(380, 280, 1160, 560);
        readonly Image health, stamina, bossBar, miniHero, cooldownShade;
        readonly Text region, objective, notice, interaction, bossName, ammoCount, potionCount, chapter, selectedName;
        readonly Text qualityMenu, qualityPause;
        readonly GameObject equipmentSlots;
        readonly Image portraitImage;
        readonly Text actorName;
        readonly Sprite karamaniPortrait;
        Sprite almosPortrait;
        readonly Dictionary<Button, Text> buttonLabels = new();
        public bool TrialExitNavigation { get; private set; }
        public void SetTrialExitNavigation()
        {
            foreach (var entry in buttonLabels)
                if (entry.Key.name == "ANA MENÜ")
                {
                    entry.Value.text = "DENEMEYİ KAPAT";
                    entry.Key.onClick.RemoveAllListeners();
                    entry.Key.onClick.AddListener(() => { if (Application.isPlaying) Application.Quit(); });
                }
            TrialExitNavigation = true;
        }
        readonly Text controls;
        const string NormalControls = "A/D hareket  ·  Boşluk zıpla  ·  J / Sol tık saldırı  ·  F ağır  ·  K / Sağ tık blok  ·  Shift kaçış  ·  W tırman  ·  Esc menü  ·  F2 fotoğraf";
        public bool TraversalMode { get; private set; }
        public void SetTraversalMode(bool enabled)
        {
            TraversalMode = enabled; equipmentSlots.SetActive(!enabled);
            controls.text = enabled ? "A/D hareket · Boşluk tek sıçrama · W kenara çık · S kenarı bırak · Ctrl yavaş yürü · Esc duraklat" : NormalControls;
        }
        public void SetAlmosControls()
        {
            SetTraversalMode(true);
            controls.text = "A/D süzül · Boşluk sıçra · J saldırı · K savun · Shift kaçış · E etkileşim · S+E incele · W tırman · F3 çizimler · F4 pozlar";
        }
        public void RefreshQuality()
        {
            string caption = game.pixels.WorldSampling == 2 ? "GÖRÜNTÜ: DENGELİ" : "GÖRÜNTÜ: YÜKSEK";
            qualityMenu.text = qualityPause.text = caption;
        }
        readonly Text loadError;
        public string LoadErrorText => loadError.text;
        public void ShowLoadError(string message) => loadError.text = message;
        readonly List<Image> miniEnemies = new();
        readonly Transform miniParent;   // haritadaki düşman işaretleri her bölümde düşman sayısı kadar kurulur (Bind)
        public int EnemyMarkers => miniEnemies.Count;
        // Can çubuğunun rengi: kırmızı; zehirliyken yeşil (Zehirli Okçu'nun oku)
        static readonly Color HealthRed = new Color(.65f, .035f, .035f), HealthPoisoned = new Color(.22f, .55f, .12f);
        public Color HealthTint => health.color;
        // Test erişimi: can çubuğunun dolgusu ve ekrandaki hasar sayıları
        public float HealthFill => health.fillAmount;
        public int NumberCount => numbers.Count;
        readonly List<EnemyWidget> widgets = new();
        readonly GameObject bossGroup;
        sealed class EnemyWidget { public Actor actor; public RectTransform root; public Image health, intent; }
        // SotN tarzı hasar sayıları: darbede büyüyerek belirir, yükselir ve söner
        sealed class Number { public Text text; public Vector2 world; public float age; public Color color; }
        readonly List<Number> numbers = new();
        readonly Stack<Number> numberPool = new();
        readonly Transform numberRoot;
        readonly Transform enemyOverlay;
        readonly System.Random numberRandom = new(1566);
        float hpValue = 1, staminaValue = 1;

        public GameHUD(GameRoot owner)
        {
            game = owner;
            var go = new GameObject("Native painted HUD", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            go.layer = PixelPipeline.UILayer; go.transform.SetParent(game.transform, false); root = go.GetComponent<RectTransform>();
            root.sizeDelta = new Vector2(GameView.CanvasWidth, GameView.CanvasHeight);
            canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace; canvas.worldCamera = game.gameCamera; canvas.sortingOrder = 700;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Times New Roman" }, 28);
            if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var vignette = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++)
            { float d = new Vector2((x - 63.5f) / 80f, (y - 63.5f) / 88f).magnitude; vignette.SetPixel(x, y, new Color(0, .005f, .012f, Mathf.Pow(Mathf.Clamp01(d), 3) * .50f)); }
            vignette.Apply();
            var vs = Sprite.Create(vignette, new Rect(0, 0, 128, 128), new Vector2(.5f, .5f), 100);
            ImageAt(root, "Cinematic shade", 0, 0, GameView.CanvasWidth, GameView.CanvasHeight, Color.white, vs);
            playUI = Group(root, "Play HUD");
            var p = playUI.transform;
            var portraitFrame = ImageAt(p, "Portrait ornament", 45, 25, 82, 82, gold); CenterRect(portraitFrame.rectTransform); portraitFrame.transform.localRotation = Quaternion.Euler(0, 0, -45);
            var portraitInner = ImageAt(p, "Portrait inset", 50, 30, 72, 72, new Color(.023f, .025f, .026f)); CenterRect(portraitInner.rectTransform); portraitInner.transform.localRotation = Quaternion.Euler(0, 0, -45);
            // Portre: HD Karamani'nin bekleme karesinden baş (Tools/hd_sheet.py); yoksa eski boyalı baş
            var face = Resources.Load<Texture2D>("Characters/hd/hero-portrait");
            var portrait = face ? Sprite.Create(face, new Rect(0, 0, face.width, face.height), new Vector2(.5f, .5f), 100) : ArtLibrary.HeroParts()[0];
            karamaniPortrait = portrait;
            portraitImage = ImageAt(p, "Painted portrait", 43, 18, 86, 104, Color.white, portrait);
            portraitImage.preserveAspect = true;
            health = FramedBar(p, 148, 42, 360, 18, HealthRed);
            stamina = FramedBar(p, 148, 73, 293, 10, new Color(.20f, .50f, .43f));
            actorName = Label(p, "K A R A M A N İ", 151, 98, 330, 26, 16, ivory);
            for (int i = 0; i < 3; i++) { var d = ImageAt(p, "Resolve diamond", 151 + i * 28, 132, 10, 10, gold); d.transform.localRotation = Quaternion.Euler(0, 0, 45); }
            ImageAt(p, "Minimap background", 1640, 30, 240, 120, new Color(.006f, .008f, .013f, .78f));
            Outline(p, 1640, 30, 240, 120);
            // Doğrusal bölümün şematik yolu; odalı bölümde yerine gezilen odalar çizilir
            linearMini = Group(p, "Linear minimap");
            for (int i = 0; i < 3; i++) ImageAt(linearMini.transform, "Minimap rampart", 1660 + i * 69, 110, 62, 2, muted);
            for (int i = 0; i < 5; i++) ImageAt(linearMini.transform, "Minimap upper path", 1676 + i * 34, 79 - (i % 2) * 11, 21, 2, muted * .7f);
            miniRoomParent = Group(p, "Room minimap").transform;
            miniHero = ImageAt(p, "Player location", 1670, 99, 8, 8, new Color(1, .86f, .50f)); miniHero.transform.localRotation = Quaternion.Euler(0, 0, 45);
            miniParent = p;
            region = Label(p, "", 1230, 175, 635, 32, 24, ivory, TextAnchor.MiddleRight);
            objective = Label(p, "", 1270, 215, 595, 55, 17, gold, TextAnchor.UpperRight);

            // Keep top/bottom margins and menu centering when changing from 16:9 to 4:3.
            // Offsets belong to groups, never to individual painted sprites.
            p = LayoutGroup(playUI.transform, "Bottom HUD", GameView.BottomOffset);
            equipmentSlots = Group(p, "Equipment slots"); var slots = equipmentSlots.transform;
            Sprite[] gear = ArtLibrary.Gear();
            Sprite[] icons = { ArtLibrary.HeroParts()[14], gear[0], gear[3], gear[2] };
            string[] keys = { "J / F", "R", "Q", "H" };
            for (int i = 0; i < 4; i++)
            {
                float x = 43 + i * 106;
                ImageAt(slots, "Equipment slot", x, 902, 90, 90, new Color(.015f, .017f, .024f, .88f)); Outline(slots, x, 902, 90, 90);
                ImageAt(slots, "Equipment painting", x + 8, 909, 74, 75, Color.white, icons[i]).preserveAspect = true;
                Label(slots, keys[i], x, 1002, 90, 25, 19, ivory, TextAnchor.MiddleCenter);
            }
            cooldownShade = ImageAt(slots, "Spirit cooldown", 255, 902, 90, 90, new Color(0, 0, 0, .7f)); cooldownShade.type = Image.Type.Filled; cooldownShade.fillMethod = Image.FillMethod.Vertical;
            ammoCount = Label(slots, "", 207, 963, 26, 26, 17, ivory, TextAnchor.MiddleRight);
            potionCount = Label(slots, "", 419, 963, 26, 26, 17, ivory, TextAnchor.MiddleRight);
            interaction = Label(p, "", 620, 860, 680, 40, 19, ivory, TextAnchor.MiddleCenter);
            notice = Label(p, "", 490, 818, 940, 40, 21, gold, TextAnchor.MiddleCenter);
            chapter = Label(LayoutGroup(playUI.transform, "Chapter heading", GameView.MiddleOffset), "", 460, 245, 1000, 180, 34, ivory, TextAnchor.MiddleCenter);
            controls = Label(p, NormalControls, 480, 1043, 1230, 25, 17, muted, TextAnchor.MiddleCenter);
            numberRoot = Group(playUI.transform, "Damage numbers").transform;
            numberRoot.gameObject.AddComponent<Canvas>();   // kayan sayılar ana HUD geometrisini yeniden kurmasın
            // Oda geçişinde kararma (oyun arayüzünün üstünde, menülerin altında)
            fade = ImageAt(root, "Room fade", 0, 0, GameView.CanvasWidth, GameView.CanvasHeight, Color.black); fade.enabled = false;
            bossGroup = Group(p, "Boss encounter");
            bossName = Label(bossGroup.transform, "", 500, 961, 920, 34, 23, ivory, TextAnchor.MiddleCenter);
            bossBar = FramedBar(bossGroup.transform, 500, 1003, 920, 13, new Color(.62f, .03f, .02f));

            menuUI = Group(root, "Journey menu");
            ImageAt(menuUI.transform, "Menu atmosphere", 0, 0, GameView.CanvasWidth, GameView.CanvasHeight, new Color(.005f, .009f, .015f, .54f));
            var m = LayoutGroup(menuUI.transform, "Centered menu layout", GameView.MiddleOffset);
            Label(m, "1566  ·  SINIRDAKİ SİS", 121, 148, 625, 35, 20, gold);
            Label(m, "K A R A M A N İ", 116, 207, 1000, 90, 54, ivory);
            ImageAt(m, "Title rule", 120, 322, 595, 1, gold * .6f);
            Label(m, "Surdan harabelere uzanan bir yolculuk.", 121, 349, 650, 75, 22, ivory);
            ButtonAt(m, "YOLCULUĞA BAŞLA", 121, 470, 382, 58, game.PlaySelected);
            ButtonAt(m, "KALDIĞIN YERDEN", 121, 545, 382, 54, game.ContinueJourney);
            ButtonAt(m, "ÁLMOS · DÖNÜŞ YOLU", 540, 470, 330, 58, game.PlayAlmos);
            Label(m, "İlk bölüm · ayrı kayıt\nVarsa son Álmos kaydından devam eder.", 540, 545, 330, 70, 18, gold);
            ButtonAt(m, "TAM EKRAN / PENCERE", 121, 620, 382, 48, () => Screen.fullScreen = !Screen.fullScreen);
            ButtonAt(m, "ÇIKIŞ", 121, 685, 382, 48, () => Application.Quit());
            loadError = Label(m, "", 121, 806, 733, 45, 17, new Color(.96f, .57f, .42f));
            qualityMenu = ButtonAt(m, game.pixels.WorldSampling == 2 ? "GÖRÜNTÜ: DENGELİ" : "GÖRÜNTÜ: YÜKSEK", 121, 748, 382, 45, game.ToggleQuality);
            Label(m, "BİR BÖLGE SEÇ", 996, 398, 710, 28, 19, gold);
            // 9 kart (0-5 bölümler, 6-8 mağaranın üç bölgesi): 3 sütun x 3 satır, kartlar 202x124 (resim 192x68);
            // 996-1648 yatay, 427-831 dikey (1920x1080 düzeninin içinde)
            for (int i = 0; i < GameRoot.CardCount; i++)
            {
                int index = i; float x = 996 + i % 3 * 218, y = 427 + i / 3 * 140;
                ButtonAt(m, "", x, y, 202, 124, () => game.PreviewCard(index));
                ImageAt(m, "Region painting", x + 5, y + 5, 192, 68, Color.white, ArtLibrary.MenuPainting(ZoneDefinition.ArtIndexFor(Mathf.Min(i, GameRoot.CaveZone)))).preserveAspect = true;
                Label(m, GameRoot.CardTitle(i), x + 6, y + 82, 190, 36, 13, ivory, TextAnchor.MiddleCenter);
            }
            selectedName = Label(m, "", 996, 854, 641, 30, 18, gold, TextAnchor.MiddleCenter);
            Label(m, "J / Sol tık saldırı · F ağır darbe · K / Sağ tık blok\nBloğu tam zamanında aç: savuşturma, ardından saldırı: infaz\nBoşluk zıpla (havada tekrar) · Havada S + J dalış · W kenara tırman\nShift + yön kaçış, yalnız Shift geri adım · Q kurt · R tabanca · H iksir", 121, 864, 733, 112, 17, muted);

            pauseUI = CenterPanel("DURAKLATILDI", "Nefes al. Surlar bekler.", out var pauseParent);
            ButtonAt(pauseParent, "DEVAM ET", 724, 575, 472, 52, game.TogglePause);
            ButtonAt(pauseParent, "ANA MENÜ", 724, 650, 472, 52, game.ReturnToMenu);
            ButtonAt(pauseParent, "SES AÇ / KAPAT", 724, 725, 472, 47, () => AudioListener.volume = AudioListener.volume > 0 ? 0 : 1);
            mapButton = Group(pauseParent, "Map button");
            ButtonAt(mapButton.transform, "HARİTA", 724, 790, 472, 45, game.ToggleMap);
            almosRestart = Group(pauseParent, "Almos chapter restart");
            ButtonAt(almosRestart.transform, "BÖLÜMÜ BAŞTAN OYNA", 724, 790, 472, 45, () => game.ActiveAlmos?.Restart());
            almosRestart.SetActive(false);
            qualityPause = ButtonAt(pauseParent, game.pixels.WorldSampling == 2 ? "GÖRÜNTÜ: DENGELİ" : "GÖRÜNTÜ: YÜKSEK", 724, 851, 472, 45, game.ToggleQuality);
            // Harita ekranı (duraklatmadan açılır): gezilen bütün odalar, bulunulan oda parlak
            mapUI = Group(root, "Cave map");
            ImageAt(mapUI.transform, "Screen veil", 0, 0, GameView.CanvasWidth, GameView.CanvasHeight, new Color(0, .004f, .009f, .8f));
            var mp = LayoutGroup(mapUI.transform, "Centered map layout", GameView.MiddleOffset);
            ImageAt(mp, "Map panel", 330, 150, 1260, 790, new Color(.025f, .026f, .032f, .95f)); Outline(mp, 330, 150, 1260, 790);
            Label(mp, "HARİTA", 355, 172, 1210, 50, 30, ivory, TextAnchor.MiddleCenter);
            Label(mp, "Gezilen odalar · parlayan: bulunduğun oda", 355, 226, 1210, 30, 17, gold, TextAnchor.MiddleCenter);
            mapRoomParent = Group(mp, "Map rooms").transform;
            ButtonAt(mp, "GERİ", 724, 866, 472, 50, game.ToggleMap);
            mapUI.SetActive(false);
            deathUI = CenterPanel("KARAMANİ DÜŞTÜ", "Yol taşı seni hatırlar.", out var deathParent);
            ButtonAt(deathParent, "YOL TAŞINDA YENİDEN DOĞ", 690, 575, 540, 55, game.Respawn);
            ButtonAt(deathParent, "ANA MENÜ", 690, 650, 540, 52, game.ReturnToMenu);
            completeUI = CenterPanel("SINIRDAKİ SİS DAĞILDI", "Yedi kapı aşıldı. Yolculuk tamamlandı.", out var completeParent);
            ButtonAt(completeParent, "ANA MENÜ", 690, 575, 540, 55, game.ReturnToMenu);
            almosRestartComplete = Group(completeParent,"Almos complete restart");
            ButtonAt(almosRestartComplete.transform,"BÖLÜMÜ BAŞTAN OYNA",690,650,540,52,()=>game.ActiveAlmos?.Restart());
            almosRestartComplete.SetActive(false);
            almosJournal = Group(root, "Álmos görev defteri");
            ImageAt(almosJournal.transform,"Journal shade",0,0,GameView.CanvasWidth,GameView.CanvasHeight,new Color(.006f,.01f,.016f,.95f));
            var jp = LayoutGroup(almosJournal.transform,"Centered journal",GameView.MiddleOffset);
            Label(jp,"ÁLMOS · GÖREV DEFTERİ",300,190,1320,60,32,gold);
            almosJournalText = Label(jp,"",300,270,1320,610,20,ivory);
            Label(jp,"Tab / Esc · Defteri kapat",300,900,1320,40,21,gold);
            almosJournal.SetActive(false);
            enemyOverlay = Group(playUI.transform, "Enemy health overlays").transform;
            enemyOverlay.gameObject.AddComponent<Canvas>();   // hareket eden çubuklar kendi çizim grubunda
            SetPause(false); deathUI.SetActive(false); completeUI.SetActive(false); Follow(game.gameCamera);
        }

        public void Bind(GameWorld world)
        {
            ConfigureAlmosChapter(false);
            if (TrialExitNavigation)
            {
                foreach (var entry in buttonLabels)
                    if (entry.Key.name == "ANA MENÜ")
                    {
                        entry.Value.text = "ANA MENÜ"; entry.Key.onClick.RemoveAllListeners();
                        entry.Key.onClick.AddListener(game.ReturnToMenu);
                    }
                TrialExitNavigation = false;
            }
            if (world.player.IsAlmos && !almosPortrait)
            {
                var texture = Resources.Load<Texture2D>("Characters/hd/almos-portrait");
                if (texture) almosPortrait = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f), 100);
            }
            portraitImage.sprite = world.player.IsAlmos && almosPortrait ? almosPortrait : karamaniPortrait;
            actorName.text = world.player.IsAlmos ? "Á L M O S" : "K A R A M A N İ";
            foreach (var text in deathUI.GetComponentsInChildren<Text>(true))
                if (text.text == "KARAMANİ DÜŞTÜ" || text.text == "ÁLMOS DÜŞTÜ") text.text = world.player.IsAlmos ? "ÁLMOS DÜŞTÜ" : "KARAMANİ DÜŞTÜ";
            foreach (var widget in widgets) { if (Application.isPlaying) UnityEngine.Object.Destroy(widget.root.gameObject); else UnityEngine.Object.DestroyImmediate(widget.root.gameObject); }
            widgets.Clear();
            foreach (var mark in miniEnemies) { if (Application.isPlaying) UnityEngine.Object.Destroy(mark.gameObject); else UnityEngine.Object.DestroyImmediate(mark.gameObject); }
            miniEnemies.Clear();
            foreach (var actor in world.enemies) AddEnemy(actor);
            boundRoom = world.roomVersion;
            // Oda haritası: her oda için bir dikdörtgen (gezilmemiş olanlar gizli)
            foreach (var m in miniRooms) DestroyObject(m.gameObject);
            foreach (var m in mapRooms) DestroyObject(m.gameObject);
            miniRooms.Clear(); mapRooms.Clear();
            if (world.zone.rooms != null)
                foreach (var r in world.zone.rooms.rooms)
                { miniRooms.Add(ImageAt(miniRoomParent, "Room " + r.id, 0, 0, 1, 1, muted)); mapRooms.Add(ImageAt(mapRoomParent, "Room " + r.id, 0, 0, 1, 1, muted)); }
            linearMini.SetActive(world.zone.rooms == null); mapButton.SetActive(world.zone.rooms != null);
            foreach (var n in numbers) { n.text.gameObject.SetActive(false); numberPool.Push(n); }
            numbers.Clear(); world.damageEvents.Clear();
            hpValue = 1; staminaValue = 1; region.text = world.zone.title; objective.text = world.zone.objective; ObjectiveOverride = null;
            SetTraversalMode(false);
            var regions = world.zone.rooms?.regions;
            selectedName.text = "SEÇİLİ · " + (world.room != null && world.zone.index == GameRoot.CaveZone && regions != null &&
                world.room.region >= 0 && world.room.region < regions.Length ? regions[world.room.region].name : world.zone.title);
            deathUI.SetActive(false); completeUI.SetActive(false);
        }

        static void DestroyObject(GameObject go) { if (Application.isPlaying) UnityEngine.Object.Destroy(go); else UnityEngine.Object.DestroyImmediate(go); }

        // Oda veya düşman listesi değişti: oyuncu can çubuğu ve hasar sayıları olduğu gibi kalır.
        void RebindEnemies(GameWorld world)
        {
            foreach (var widget in widgets) DestroyObject(widget.root.gameObject);
            foreach (var mark in miniEnemies) DestroyObject(mark.gameObject);
            widgets.Clear(); miniEnemies.Clear();
            foreach (var actor in world.enemies) AddEnemy(actor);
            boundRoom = world.roomVersion;
        }

        bool EnemyBindingsChanged(GameWorld world)
        {
            if (widgets.Count > world.enemies.Count) return true;
            // Aynı karede düşman çekilip yenisi doğarsa sayı aynı kalabilir veya artabilir.
            // Eski liste sırasındaki aktörleri de karşılaştır; yalnız sona eklenenler yeniden kurulmaz.
            for (int i = 0; i < widgets.Count; i++)
                if (!ReferenceEquals(widgets[i].actor, world.enemies[i])) return true;
            return false;
        }

        // Gezilen odaları alana haritanın ölçeğiyle yerleştirir; bulunulan oda altın renginde. Dönen: çizilen oda sayısı
        int PlaceRooms(GameWorld w, List<Image> marks, Rect area, out Vector2 origin, out float scale)
        {
            var map = w.zone.rooms; var ext = map.Extent; int shown = 0;
            scale = Mathf.Min(area.width / ext.width, area.height / ext.height);
            origin = new Vector2(area.x + (area.width - ext.width * scale) * .5f, area.y + (area.height - ext.height * scale) * .5f);
            for (int i = 0; i < marks.Count && i < map.rooms.Length; i++)
            {
                var r = map.rooms[i]; var m = marks[i]; bool seen = w.progress.visited.Contains(r.id);
                m.enabled = seen; if (!seen) continue;
                shown++;
                m.rectTransform.anchoredPosition = new Vector2(origin.x + (r.bounds.xMin - ext.xMin) * scale + 1, -(origin.y + (ext.yMax - r.bounds.yMax) * scale + 1));
                m.rectTransform.sizeDelta = new Vector2(Mathf.Max(2, r.bounds.width * scale - 2), Mathf.Max(2, r.bounds.height * scale - 2));
                m.color = r == w.room ? gold : new Color(.36f, .40f, .46f, .9f);
            }
            return shown;
        }

        // Bir düşmanın harita işareti ve başının üstündeki can / niyet çubuğu
        void AddEnemy(Actor actor)
        {
            miniEnemies.Add(ImageAt(miniParent, "Enemy location", 1700, 104, 4, 4, new Color(.75f, .18f, .13f)));
            var go = Group(enemyOverlay, "Enemy health"); var rt = (RectTransform)go.transform;
            var hp = FramedBar(rt, 0, 0, 98, 5, new Color(.61f, .06f, .03f));
            var intent = ImageAt(rt, "Attack telegraph", 0, 9, 98, 2, gold);
            intent.type = Image.Type.Filled; intent.fillMethod = Image.FillMethod.Horizontal;
            widgets.Add(new EnemyWidget { actor = actor, root = rt, health = hp, intent = intent });
        }

        // Ayrı geliştirme denemelerinde açıklama göstermek için; normal bağlamada boşalır.
        public string ObjectiveOverride { get; set; }

        public void Tick(float dt)
        {
            var w = game.world; var player = w.player;
            if (w.roomVersion != boundRoom || EnemyBindingsChanged(w)) RebindEnemies(w);
            // Mevcut düşmanlar aynıysa yalnız sonradan doğanların işaretleri/çubukları eklenir.
            for (int i = miniEnemies.Count; i < w.enemies.Count; i++) AddEnemy(w.enemies[i]);
            playUI.SetActive(!game.menu && !game.photoMode);
            hpValue = Mathf.MoveTowards(hpValue, player.health / player.maxHealth, dt * 1.8f); staminaValue = Mathf.MoveTowards(staminaValue, player.stamina / 100, dt * 2.8f);
            health.fillAmount = hpValue; health.color = player.poisonTicks > 0 && !player.Dead ? HealthPoisoned : HealthRed; stamina.fillAmount = staminaValue; cooldownShade.fillAmount = Mathf.Clamp01(player.skillCooldown / 8);
            ammoCount.text = player.ammo.ToString(); potionCount.text = player.potions.ToString();
            notice.text = w.notificationTime > 0 ? w.notification : ""; interaction.text = w.InteractionHint;
            objective.text = ObjectiveOverride ?? (w.room != null ? w.Sealed ? "◇ Geçitler mühürlü. Bekçiyi yen." : "◇ Mağarada ilerle." : w.cleared ? "◇ İç kapı açık. Yoluna devam et." : w.WaveZone ? "◇ Dalgaları püskürt." : "◇ İç kapıya ulaş. Nöbeti kır.");
            chapter.text = game.chapterTime > 0 ? "<size=18>" + w.zone.subtitle.ToUpperInvariant() + "</size>\n\n" + w.zone.title : "";
            chapter.color = new Color(ivory.r, ivory.g, ivory.b, Mathf.Clamp01(Mathf.Min(game.chapterTime, 3.2f - game.chapterTime) * 1.5f));
            if (w.room != null)
            {
                // Odalı bölüm: gezilen odalar, bulunulan oda parlak; oyuncu odasındaki yerinde. Düşman işaretleri yok
                MinimapRooms = PlaceRooms(w, miniRooms, MiniArea, out var origin, out float scale); MinimapCurrent = w.room.id;
                var ext = w.zone.rooms.Extent;
                SetRectPosition(miniHero.rectTransform, origin.x + (player.position.x - ext.xMin) * scale, origin.y + (ext.yMax - player.position.y - 1) * scale);
                foreach (var mark in miniEnemies) mark.enabled = false;
                if (mapUI.activeSelf) MapRooms = PlaceRooms(w, mapRooms, MapArea, out _, out _);
            }
            else
            {
                MinimapRooms = 0; MinimapCurrent = "";
                SetRectPosition(miniHero.rectTransform, 1660 + Mathf.Clamp01(player.position.x / w.zone.length) * 200, 98);
                for (int i = 0; i < miniEnemies.Count; i++)
                { var a = w.enemies[i]; miniEnemies[i].enabled = !a.Dead && !a.perched; SetRectPosition(miniEnemies[i].rectTransform, 1660 + Mathf.Clamp01(a.position.x / w.zone.length) * 200, 107); }
            }
            float dark = w.FadeAlpha; fade.enabled = dark > 0 && !game.menu; fade.color = new Color(0, 0, 0, dark);
            foreach (var widget in widgets)
            {
                var a = widget.actor; Vector3 point = game.gameCamera.WorldToViewportPoint(a.position + Vector2.up * (2.62f * a.size));
                widget.root.gameObject.SetActive(!a.Dead && !a.perched && point.x > -.05f && point.x < 1.05f && (a.health < a.maxHealth || a.Attacking || EnemyProfile.For(a.role).ranged));
                SetRectPosition(widget.root, point.x * GameView.CanvasWidth - 49, (1 - point.y) * GameView.CanvasHeight);
                widget.health.fillAmount = a.health / a.maxHealth; widget.intent.enabled = a.Attacking; widget.intent.fillAmount = a.Progress;
            }
            TickNumbers(w, dt);
            var boss = w.BarTarget;
            bossGroup.SetActive(boss != null);
            if (boss != null) { bossName.text = boss.boss && w.room == null ? w.zone.bossName : EnemyProfile.For(boss.role).title; bossBar.fillAmount = boss.health / boss.maxHealth; }
            deathUI.SetActive(player.Dead && player.stateTime > .8f && !game.menu);
        }

        void TickNumbers(GameWorld w, float dt)
        {
            foreach (var e in w.damageEvents)
            {
                var n = numberPool.Count > 0 ? numberPool.Pop() : new Number { text = Label(numberRoot, "", 0, 0, 180, 60, 30, ivory, TextAnchor.MiddleCenter) };
                if (n.text.rectTransform.pivot.x < .5f) CenterRect(n.text.rectTransform);
                n.text.gameObject.SetActive(true); n.text.text = e.amount.ToString(); n.text.fontSize = e.strong ? 42 : 31;
                n.color = e.poison ? new Color(.55f, .88f, .30f) : e.toPlayer ? new Color(.96f, .33f, .26f) : e.strong ? new Color(1f, .82f, .42f) : ivory;
                n.world = e.position + new Vector2((float)numberRandom.NextDouble() * .5f - .25f, 0); n.age = 0; numbers.Add(n);
            }
            w.damageEvents.Clear();
            const float life = .85f;
            for (int i = numbers.Count - 1; i >= 0; i--)
            {
                var n = numbers[i]; n.age += dt;
                if (n.age >= life) { n.text.gameObject.SetActive(false); numbers.RemoveAt(i); numberPool.Push(n); continue; }
                float t = n.age / life, rise = .65f * (1 - (1 - t) * (1 - t));
                Vector3 point = game.gameCamera.WorldToViewportPoint(n.world + Vector2.up * rise);
                SetRectPosition(n.text.rectTransform, point.x * GameView.CanvasWidth, (1 - point.y) * GameView.CanvasHeight);
                float pop = 1 + .55f * Mathf.Clamp01(1 - n.age * 9);
                n.text.rectTransform.localScale = new Vector3(pop, pop, 1);
                n.text.color = new Color(n.color.r, n.color.g, n.color.b, Mathf.Clamp01((1 - t) / .4f));
            }
        }

        public void Follow(Camera camera)
        { root.position = new Vector3(camera.transform.position.x, camera.transform.position.y, -2); float scale = camera.orthographicSize * 2 / GameView.CanvasHeight; root.localScale = new Vector3(scale, scale, scale); }
        public void SetMenu(bool enabled) { menuUI.SetActive(enabled); playUI.SetActive(!enabled); deathUI.SetActive(false); completeUI.SetActive(false); }
        public void SetPause(bool enabled) => pauseUI.SetActive(enabled);
        // Harita ekranı açıkken duraklatma paneli gizlenir; kapanınca (oyun hâlâ duraklatılmışsa) geri gelir
        public void SetMap(bool enabled)
        {
            mapUI.SetActive(enabled);
            if (enabled) { pauseUI.SetActive(false); MapRooms = PlaceRooms(game.world, mapRooms, MapArea, out _, out _); }
            else { pauseUI.SetActive(game.paused); MapRooms = 0; }
        }
        public void ShowComplete() => completeUI.SetActive(true);

        GameObject CenterPanel(string title, string subtitle, out Transform parent)
        {
            var go = Group(root, title);
            ImageAt(go.transform, "Screen veil", 0, 0, GameView.CanvasWidth, GameView.CanvasHeight, new Color(0, .004f, .009f, .73f));
            parent = LayoutGroup(go.transform, "Centered panel layout", GameView.MiddleOffset);
            ImageAt(parent, "Inset panel", 570, 330, 780, 518, new Color(.025f, .026f, .032f, .95f)); Outline(parent, 570, 330, 780, 518);
            Label(parent, title, 595, 395, 730, 58, 32, ivory, TextAnchor.MiddleCenter);
            Label(parent, subtitle, 595, 479, 730, 40, 19, gold, TextAnchor.MiddleCenter); return go;
        }

        static GameObject Group(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = PixelPipeline.UILayer }; go.transform.SetParent(parent, false); var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; return go;
        }
        static Transform LayoutGroup(Transform parent, string name, float offsetY)
        {
            var go = Group(parent, name);
            ((RectTransform)go.transform).anchoredPosition = new Vector2(0, -offsetY);
            return go.transform;
        }
        RectTransform RectAt(Transform parent, string name, float x, float y, float width, float height)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = PixelPipeline.UILayer }; go.transform.SetParent(parent, false); var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1); rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(width, height); return rt;
        }
        Image ImageAt(Transform p, string name, float x, float y, float width, float height, Color color, Sprite sprite = null)
        {
            var rt = RectAt(p, name, x, y, width, height); var im = rt.gameObject.AddComponent<Image>(); im.sprite = sprite ? sprite : ArtLibrary.White;
            if (sprite) CenterRect(rt);
            im.color = color; im.raycastTarget = false; return im;
        }
        Text Label(Transform p, string value, float x, float y, float width, float height, int size, Color color, TextAnchor alignment = TextAnchor.UpperLeft)
        {
            var rt = RectAt(p, value, x, y, width, height); var t = rt.gameObject.AddComponent<Text>(); t.font = font; t.text = value; t.fontSize = size; t.color = color;
            t.alignment = alignment; t.supportRichText = true; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; t.raycastTarget = false;
            var shadow = rt.gameObject.AddComponent<Shadow>(); shadow.effectColor = new Color(0, 0, 0, .9f); shadow.effectDistance = new Vector2(1, -2); return t;
        }
        Image FramedBar(Transform p, float x, float y, float width, float height, Color fill)
        {
            ImageAt(p, "Bar border", x - 1, y - 1, width + 2, height + 2, gold);
            ImageAt(p, "Bar inset", x, y, width, height, new Color(.025f, .022f, .023f));
            var bar = ImageAt(p, "Bar fill", x + 2, y + 2, width - 4, height - 4, fill); bar.type = Image.Type.Filled; bar.fillMethod = Image.FillMethod.Horizontal; return bar;
        }
        void Outline(Transform p, float x, float y, float width, float height)
        { ImageAt(p, "Top frame", x, y, width, 1, gold); ImageAt(p, "Bottom frame", x, y + height - 1, width, 1, gold); ImageAt(p, "Left frame", x, y, 1, height, gold); ImageAt(p, "Right frame", x + width - 1, y, 1, height, gold); }
        Text ButtonAt(Transform p, string title, float x, float y, float width, float height, Action clicked)
        {
            var image = ImageAt(p, title, x, y, width, height, new Color(.046f, .045f, .040f, .92f)); image.raycastTarget = true;
            Outline(p, x, y, width, height); var label = Label(p, title, x + 4, y + 4, width - 8, height - 8, 18, ivory, TextAnchor.MiddleCenter);
            var button = image.gameObject.AddComponent<Button>(); button.targetGraphic = image;
            buttonLabels[button] = label;
            var colors = button.colors; colors.highlightedColor = new Color(1.35f, 1.28f, 1.15f); colors.pressedColor = new Color(.76f, .68f, .50f); button.colors = colors;
            button.onClick.AddListener(() => clicked());
            return label;
        }
        static void SetRectPosition(RectTransform rt, float x, float y) => rt.anchoredPosition = new Vector2(x, -y);
        static void CenterRect(RectTransform rt)
        { rt.anchoredPosition += new Vector2(rt.sizeDelta.x * .5f, -rt.sizeDelta.y * .5f); rt.pivot = new Vector2(.5f, .5f); }
    }
}
