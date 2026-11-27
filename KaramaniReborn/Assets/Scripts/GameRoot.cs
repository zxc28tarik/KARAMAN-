using System;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;

namespace KaramaniReborn
{
    public sealed class GameRoot : MonoBehaviour
    {
        public GameWorld world;
        public StageArt stage;
        public Camera gameCamera, marginCamera;
        public PixelPipeline pixels;
        public GameHUD hud;
        public bool menu = true, paused, photoMode, reviewMode, journeyComplete, mapView;
        public int selectedZone;
        // Bölüm kartları (menü): 0-5 bölümler, 6-8 mağaranın üç bölgesi (bölüm 7-9; bölge girişinden başlar)
        public const int CardCount = 9, CaveZone = 6;
        public int selectedCard;
        public float chapterTime;
        Transform worldRoot;
        GameAudio audioGame;
        float accumulator, visualClock, cameraVelocity;
        int cameraRoom = -1;
        // Odalı bölümlerin kalıcı ilerlemesi (ölen düşmanlar, düşen kayalar, gezilen odalar): ölüp yeniden doğunca korunur, kayda yazılır
        public RoomProgress roomProgress = new();
        // Yalnız testler: verilirse bölüm bu oda haritasıyla kurulur (null: bölümün kendi haritası)
        public RoomMap roomMapOverride;
        InputFrame pendingInput;
        bool initialized;
        SaveData save;
        string saveReadNotice;
        JourneySaveStore SaveStore => new JourneySaveStore(Application.persistentDataPath,
            zone => roomMapOverride ?? (zone == CaveZone ? RoomMapData.Cave() : null));
        // Kayıt. 2. sürüm odalı bölüm için ekler: yol taşının odası ve yüksekliği, ölen düşmanlar, düşen kayalar, gezilen odalar.
        // Eski (1. sürüm) kayıtta bu alanlar yoktur: oda boş kalır ve bölüm eskisi gibi x'ten yüklenir
        [Serializable] public sealed class SaveData
        {
            public int version = 2, zone; public float checkpoint = 1.7f;
            public string room = ""; public float checkpointY;
            // Yolculuk tamamlandı (eski kayıtta yok: false). Devam edince doğrudan tamamlanma ekranı açılır, final yeniden tetiklenmez
            public bool complete;
            public string[] killed = Array.Empty<string>(), fallen = Array.Empty<string>(), visited = Array.Empty<string>();
        }
        public SaveData CurrentSave => save;
        public AlmosChapter ActiveAlmos => GetComponent<AlmosChapter>() is AlmosChapter c && c.Active ? c : null;
        public void PlayAlmos() => AlmosChapter.Open(this);
        public void AttachGameplayAudio()
        {
            if (audioGame != null) world.sound = s => audioGame.Play(s);
        }

        void Awake()
        {
            if (!Application.isPlaying) return;
            bool performance = Array.IndexOf(Environment.GetCommandLineArgs(), "--karamani-perf") >= 0;
            bool environmentTrial = Array.IndexOf(Environment.GetCommandLineArgs(), "--karamani-almos-art") >= 0;
            bool almosVerify = Array.IndexOf(Environment.GetCommandLineArgs(), "--karamani-almos-verify") >= 0;
            bool almosChapter = Array.IndexOf(Environment.GetCommandLineArgs(), "--karamani-almos-chapter") >= 0;
            bool chapterVerify = Array.IndexOf(Environment.GetCommandLineArgs(), "--karamani-almos-chapter-verify") >= 0;
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            Initialize(performance || environmentTrial || almosVerify || chapterVerify);
            if (chapterVerify) { gameObject.AddComponent<RuntimeAlmosChapterVerification>().game = this; return; }
            if (almosChapter) { PlayAlmos(); return; }
            if (almosVerify) { gameObject.AddComponent<RuntimeAlmosVerification>().game = this; return; }
            if (environmentTrial) { gameObject.AddComponent<AlmosEnvironmentTrial>().game = this; return; }
            if (performance) { var audit = gameObject.AddComponent<RuntimePerformance>(); audit.game = this; audit.initialLoadMs = (System.Diagnostics.Stopwatch.GetTimestamp() - began) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--karamani-verify") >= 0)
                gameObject.AddComponent<RuntimeVerification>().game = this;
        }

        public void Initialize(bool review)
        {
            if (initialized) return; initialized = true; reviewMode = review;
            ArtLibrary.Initialize();
            Application.targetFrameRate = 60; QualitySettings.vSyncCount = 1;
            var cameraObject = new GameObject("Main Camera", typeof(Camera)); cameraObject.tag = "MainCamera"; cameraObject.transform.SetParent(transform, false);
            gameCamera = cameraObject.GetComponent<Camera>(); gameCamera.orthographic = true; gameCamera.orthographicSize = GameView.OrthographicSize;
            gameCamera.backgroundColor = new Color(.007f, .011f, .018f); gameCamera.clearFlags = CameraClearFlags.SolidColor; gameCamera.nearClipPlane = .1f;
            gameCamera.transform.position = new Vector3(4, GameView.GroundCameraY, -10);
            pixels = PixelPipeline.Create(gameCamera, gameCamera.backgroundColor);
            if (!review) pixels.SetSampling(PlayerPrefs.GetInt("WorldSampling", PixelPipeline.Supersample) == 2 ? 2 : PixelPipeline.Supersample);
            // Clear the complete native window before the fitted gameplay camera draws.
            // Pillarbox/letterbox margins stay black after a resize or fullscreen switch.
            var clearObject = new GameObject("Aspect margin clear", typeof(Camera)); clearObject.transform.SetParent(transform, false);
            marginCamera = clearObject.GetComponent<Camera>(); marginCamera.depth = -10; marginCamera.cullingMask = 0;
            marginCamera.clearFlags = CameraClearFlags.SolidColor; marginCamera.backgroundColor = Color.black;
            GameView.Fit(gameCamera, review ? GameView.RenderWidth : Screen.width, review ? GameView.RenderHeight : Screen.height);
            if (!review) { cameraObject.AddComponent<AudioListener>(); audioGame = new GameAudio(transform); }
            var events = new GameObject("UI Event System", typeof(EventSystem), typeof(StandaloneInputModule)); events.transform.SetParent(transform, false);
            save = ReadSave(); selectedZone = Mathf.Clamp(save.zone, 0, ZoneDefinition.Count - 1);
            roomProgress = RoomProgress.From(save.killed, save.fallen, save.visited);
            if (!LoadZone(selectedZone, false)) { roomMapOverride = null; LoadZone(0, false); }
            hud = new GameHUD(this); hud.Bind(world); hud.SetMenu(true);
            if (saveReadNotice != null) hud.ShowLoadError(saveReadNotice);
            Debug.Log("KARAMANI_REBORN_READY · Single-piece pixel characters, world and native UI initialized");
        }

        // room: odalı bölümde yol taşının odası (checkpoint = x, checkpointY = y); null ise haritanın başlangıcı
        public bool LoadZone(int zone, bool playing, float checkpoint = 1.7f, string room = null, float checkpointY = 0)
        {
            RoomMap map;
            try
            {
                if (zone < 0 || zone >= ZoneDefinition.Count) throw new RoomMapLoadException("Bölüm", "geçersiz numara " + zone);
                map = roomMapOverride ?? (zone == CaveZone ? RoomMapData.Cave() : null);
                if (map != null)
                {
                    string target = room ?? map.start;
                    Vector2 point = room == null ? map.startAt : new Vector2(checkpoint, checkpointY);
                    if (!RoomMap.Standable(map.Find(target), point)) throw new RoomMapLoadException(target, "güvenli oda girişi bulunamadı.");
                }
            }
            catch (RoomMapLoadException e) { LoadFailed(e); return false; }
            if (worldRoot)
            {
                // Destroy oyuncuda kare sonunda işler; aynı karede yeni alan çizilince eski oyuncu görünmesin.
                worldRoot.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(worldRoot.gameObject); else DestroyImmediate(worldRoot.gameObject);
            }
            worldRoot = new GameObject("Chapter " + (zone + 1)).transform; worldRoot.SetParent(transform, false);
            world = new GameWorld(zone, worldRoot, checkpoint, map, roomProgress, room, checkpointY); stage = new StageArt(world.zone, worldRoot); pixels?.SetLook(world.zone.artIndex);
            selectedCard = zone == CaveZone && world.room != null ? CaveZone + world.room.region : zone;
            world.sound = s => audioGame?.Play(s); world.checkpointSaved = SaveCheckpoint; world.progressChanged = SaveCheckpoint;
            selectedZone = zone; menu = !playing; paused = false; mapView = false; photoMode = false; journeyComplete = false; accumulator = 0; cameraVelocity = 0; chapterTime = playing ? 3.2f : 0;
            pendingInput = default;
            // Kısım başlığı (2. kısım): bölüme oynarken girince gösterilir
            if (playing && !string.IsNullOrEmpty(world.zone.banner)) world.Notify(world.zone.banner);
            if (world.room != null) TickCamera(0, true);
            else gameCamera.transform.position = new Vector3(Mathf.Clamp(checkpoint + 2, 4, 49), GameView.GroundCameraY, -10);
            stage.Tick(0, 1, gameCamera.transform.position);
            if (hud != null) { hud.Bind(world); hud.SetMenu(!playing); hud.SetPause(false); hud.SetMap(false); }
            hud?.ShowLoadError("");
            return true;
        }

        void LoadFailed(RoomMapLoadException error)
        {
            Debug.LogWarning("Alan yüklenemedi: " + error.Message);
            if (hud != null) { ReturnToMenu(); hud.ShowLoadError("ALAN AÇILAMADI · Başka bir bölge seçebilirsin."); }
        }

        public void PreviewZone(int zone) => LoadZone(zone, false);
        public void PreviewCard(int card) => LoadCard(card, false);
        // Kart: 0-5 bölümün başı; 6-8 mağaranın (bölüm 6) o bölgesinin giriş odası ve noktası
        public bool LoadCard(int card, bool playing)
        {
            try
            {
                if (card < 0 || card >= CardCount) throw new RoomMapLoadException("Kart", "geçersiz numara " + card);
                if (card < CaveZone) return LoadZone(card, playing);
                var map = roomMapOverride ?? RoomMapData.Cave(); int index = card - CaveZone;
                if (index >= map.regions.Length) throw new RoomMapLoadException("regions", "kartın bölge girişi yok: " + index);
                var g = map.regions[index];
                return LoadZone(CaveZone, playing, g.at.x, g.entry, g.at.y);
            }
            catch (RoomMapLoadException e) { LoadFailed(e); return false; }
        }
        // Kartın başlığı: bölümün adı ya da mağara bölgesinin adı
        public static string CardTitle(int card)
        {
            try { return card < CaveZone ? ZoneDefinition.Create(card).title : RoomMapData.Cave().regions[card - CaveZone].name; }
            catch (RoomMapLoadException) { return "MAĞARA · AÇILAMIYOR"; }
        }
        // Yeni yolculuk: oda ilerlemesi sıfırdan, seçili karttan
        public void PlaySelected()
        {
            var previous = roomProgress; roomProgress = new RoomProgress();
            if (LoadCard(selectedCard, true)) SaveCheckpoint(); else roomProgress = previous;
        }
        public void ContinueJourney()
        {
            LoadFromSave(save);
            if (!string.IsNullOrEmpty(saveReadNotice)) world.Notify(saveReadNotice);
        }
        // Kayıttan devam: odalı kayıtta yol taşının odasına, eski (odasız) kayıtta eskisi gibi bölümün x'ine
        public void LoadFromSave(SaveData data)
        {
            try { data = JourneySaveStore.ForWorld(data, roomMapOverride ?? (data.zone == CaveZone ? RoomMapData.Cave() : null)); }
            catch (RoomMapLoadException e) { LoadFailed(e); return; }
            var previous = roomProgress; roomProgress = RoomProgress.From(data.killed, data.fallen, data.visited);
            int zone = Mathf.Clamp(data.zone, 0, ZoneDefinition.Count - 1);
            bool loaded = string.IsNullOrEmpty(data.room) ? LoadZone(zone, true, Mathf.Clamp(data.checkpoint, 1.7f, 39)) :
                LoadZone(zone, true, data.checkpoint, data.room, data.checkpointY);
            if (!loaded) { roomProgress = previous; return; }
            save = data;
            // Tamamlanmış yolculuk: dünya donuk kalır, tamamlanma ekranı açılır (finalin 2 sn'lik sayacı yeniden işlemez)
            if (data.complete) { journeyComplete = true; hud.ShowComplete(); }
        }
        // Ölünce: son dinlenilen yol taşı (odalı bölümde onun odası); öldürülenler ölü, düşen kayalar düşmüş kalır
        public void Respawn() { if (ActiveAlmos != null) { ActiveAlmos.Respawn(); return; } LoadZone(world.zone.index, true, world.checkpoint, world.checkpointRoom, world.checkpointY); }
        public void ReturnToMenu() { if (ActiveAlmos != null) { ActiveAlmos.ExitToMenu(); return; } menu = true; paused = false; mapView = false; journeyComplete = false; pendingInput = default; hud.SetMenu(true); hud.SetPause(false); hud.SetMap(false); }
        public void TogglePause() { if (menu || world.player.Dead || journeyComplete) return; paused = !paused; mapView = false; pendingInput = default; hud.SetPause(paused); hud.SetMap(false); }
        // Duraklatma menüsündeki harita ekranı (yalnız odalı bölümde): gezilen odalar
        public void ToggleMap() { if (!paused || world.room == null) return; mapView = !mapView; hud.SetMap(mapView); }
        public void ToggleQuality()
        {
            pixels.SetSampling(pixels.WorldSampling == 2 ? PixelPipeline.Supersample : 2);
            if (!reviewMode) { PlayerPrefs.SetInt("WorldSampling", pixels.WorldSampling); PlayerPrefs.Save(); }
            hud.RefreshQuality();
        }

        void Update()
        {
            if (reviewMode || !initialized) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .08f); visualClock += dt;
            if (Input.GetKeyDown(KeyCode.Escape)) { if (menu) { } else TogglePause(); }
            if (Input.GetKeyDown(KeyCode.F2) && !menu) photoMode = !photoMode;
            if (!menu && !paused && !journeyComplete)
            {
                // Retain button edges across render-only frames and hit-stop. At refresh
                // rates above 120 Hz, a render frame may have no simulation step at all.
                // Savuşturmadan sonra kısa ağır çekim
                pendingInput.Accumulate(InputFrame.Read()); accumulator += dt * (world.effects.slowMotion > 0 ? .3f : 1f);
                if (world.effects.hitStop <= 0)
                {
                    int steps = 0;
                    while (accumulator >= 1f / 120 && steps++ < 12)
                    {
                        world.Simulate(1f / 120, pendingInput); accumulator -= 1f / 120;
                        pendingInput.ConsumeButtons();
                    }
                }
                else accumulator = 0;
                chapterTime = Mathf.Max(0, chapterTime - dt);
                AdvanceIfRequested();
            }
            else if (menu)
            { world.player.view.Render(world.player, dt, visualClock); foreach (var enemy in world.enemies) enemy.view.Render(enemy, dt, visualClock); }
            ShakeStruck();
            world.effects.Tick(dt);
            TickCamera(dt);
            stage.Tick(dt, visualClock, gameCamera.transform.position);
            hud.Tick(dt); hud.Follow(gameCamera);
        }

        public void AdvanceIfRequested()
        {
            if (!world.transitionRequested || journeyComplete) return;
            if (world.zone.index < ZoneDefinition.Count - 1) { if (LoadZone(world.zone.index + 1, true)) SaveCheckpoint(); }
            else { journeyComplete = true; hud.ShowComplete(); SaveCheckpoint(); }
        }

        public void TickCamera(float dt, bool immediate = false)
        {
            if (world.room != null) { TickRoomCamera(dt, immediate); return; }
            // Bölümün görünen sınırları: zeminin iki ucu (-7,5 … 60,5): görüş genişliği değişse de kenarların dışı gösterilmez
            float half = GameView.OrthographicSize * GameView.Aspect;
            float target = Mathf.Clamp(world.player.position.x + world.player.face * 1.2f, world.zone.cameraMinX + half, world.zone.cameraMaxX - half);
            Vector3 p = gameCamera.transform.position;
            p.x = immediate ? target : Mathf.SmoothDamp(p.x, target, ref cameraVelocity, .22f, 35, dt);
            float targetY = GameView.GroundCameraY + Mathf.Clamp((world.player.position.y - world.zone.floor - .4f) * .28f, 0, .75f);
            p.y = immediate ? targetY : Mathf.Lerp(p.y, targetY, 1 - Mathf.Exp(-dt * 4));
            // Sarsıntı darbe yönünde vurur, dik yönde hafif titrer; ağır vuruşta kamera kısa süre yaklaşır
            float shake = photoMode ? 0 : world.effects.cameraShake;
            Vector2 kick = world.effects.shakeDirection, side = new Vector2(-kick.y, kick.x);
            Vector2 offset = kick * Mathf.Sin(visualClock * 58) * shake + side * Mathf.Cos(visualClock * 91) * shake * .35f;
            p.x += offset.x; p.y += offset.y;
            gameCamera.transform.position = p;
            gameCamera.orthographicSize = GameView.OrthographicSize * (1 - (photoMode ? 0 : world.effects.zoomPunch));
            if (!reviewMode) GameView.Fit(gameCamera, Screen.width, Screen.height);
        }

        // Odada kamera iki eksende de oyuncuyu izler ve odanın sınırları içinde kalır (1x1 oda tam bir ekran: kamera sabit).
        // Oda değişince bir kerede yerine geçer. Oyuncu ekranın alttan ~%25'inde (doğrusal bölümlerdeki gibi)
        void TickRoomCamera(float dt, bool immediate)
        {
            var b = world.room.bounds; float hw = GameView.OrthographicSize * GameView.Aspect, hh = GameView.OrthographicSize;
            bool snap = immediate || cameraRoom != world.roomVersion; cameraRoom = world.roomVersion;
            var pl = world.player; Vector3 p = gameCamera.transform.position;
            float tx = InRoom(pl.position.x + pl.face * 1.2f, b.xMin, b.xMax, hw), ty = InRoom(pl.position.y + GameView.RoomCameraLift, b.yMin, b.yMax, hh);
            if (snap) cameraVelocity = 0;
            p.x = snap ? tx : Mathf.SmoothDamp(p.x, tx, ref cameraVelocity, .22f, 35, dt);
            p.y = snap ? ty : Mathf.Lerp(p.y, ty, 1 - Mathf.Exp(-dt * 6));
            float shake = photoMode ? 0 : world.effects.cameraShake;
            Vector2 kick = world.effects.shakeDirection, side = new Vector2(-kick.y, kick.x);
            Vector2 offset = kick * Mathf.Sin(visualClock * 58) * shake + side * Mathf.Cos(visualClock * 91) * shake * .35f;
            p.x = InRoom(p.x + offset.x, b.xMin, b.xMax, hw); p.y = InRoom(p.y + offset.y, b.yMin, b.yMax, hh);
            gameCamera.transform.position = p;
            gameCamera.orthographicSize = GameView.OrthographicSize * (1 - (photoMode ? 0 : world.effects.zoomPunch));
            if (!reviewMode) GameView.Fit(gameCamera, Screen.width, Screen.height);
        }
        static float InRoom(float v, float lo, float hi, float half) => hi - lo <= 2 * half + .0001f ? (lo + hi) * .5f : Mathf.Clamp(v, lo + half, hi - half);

        // Duraksama anında vurulan karakter yerinde titrer; duraksama bitince eski konumuna döner
        Actor jitterActor; Vector3 jitterBase;
        void ShakeStruck()
        {
            var struck = world.effects.lastStruck;
            if (world.effects.hitStop > 0 && struck?.view != null)
            {
                if (jitterActor != struck) { RestoreJitter(); jitterActor = struck; jitterBase = struck.view.root.position; }
                struck.view.root.position = jitterBase + new Vector3(Mathf.Sin(visualClock * 140) * .045f, 0, 0);
            }
            else RestoreJitter();
        }
        void RestoreJitter()
        {
            if (jitterActor?.view != null && jitterActor.view.root) jitterActor.view.root.position = jitterBase;
            jitterActor = null;
        }

        // Elle duraklatmayla aynı kurallar: bitiş/ölüm ekranını örtme; odağa dönünce kendiliğinden devam etme.
        void OnApplicationFocus(bool focused) { if (!focused && initialized && !paused && (!reviewMode || ActiveAlmos != null)) TogglePause(); }
        void SaveCheckpoint()
        {
            var rp = world.progress ?? roomProgress;
            save = new SaveData { zone = world.zone.index, checkpoint = world.checkpoint, room = world.checkpointRoom ?? "", checkpointY = world.checkpointY,
                killed = new System.Collections.Generic.List<string>(rp.killed).ToArray(), fallen = new System.Collections.Generic.List<string>(rp.fallen).ToArray(),
                visited = new System.Collections.Generic.List<string>(rp.visited).ToArray(), complete = journeyComplete };
            if (reviewMode) return;
            try { SaveStore.Write(save); }
            catch (Exception e)
            {
                Debug.LogWarning("Kayıt yazılamadı; önceki dosyalar korundu: " + e.Message);
                world.Notify(e is SaveVersionException ? "KAYIT UYUMSUZ · Daha yeni sürüme ait dosya korundu." :
                    "KAYIT YAZILAMADI · Önceki kaydın korundu.");
            }
        }
        SaveData ReadSave()
        {
            if (reviewMode) return new SaveData();
            try
            {
                var data = SaveStore.Read(out saveReadNotice);
                if (saveReadNotice != null) Debug.LogWarning(saveReadNotice);
                return data;
            }
            catch (Exception e)
            {
                saveReadNotice = e is RoomMapLoadException ? "MAĞARA AÇILAMADI · Kayıt dosyan korundu." :
                    e is SaveVersionException ? "KAYIT UYUMSUZ · Daha yeni sürüme ait dosya korundu." :
                    "KAYIT AÇILAMADI · Eski dosyalar korundu.";
                Debug.LogWarning("Kayıt okunamadı: " + e.Message);
            }
            return new SaveData();
        }
        // Kayıt metni: eksik alanlar (eski kayıt) boş kalır
        public static SaveData ParseSave(string json) => JourneySaveStore.Parse(json);
    }

    public sealed class GameAudio
    {
        readonly AudioSource source;
        readonly System.Collections.Generic.Dictionary<string, AudioClip> clips = new();
        public GameAudio(Transform parent)
        {
            var go = new GameObject("Sound"); go.transform.SetParent(parent, false); source = go.AddComponent<AudioSource>(); source.volume = .27f;
        }
        readonly System.Random pitchRandom = new(7);
        public void Play(string key)
        {
            if (!clips.TryGetValue(key, out var clip))
            {
                const int rate = 22050;
                var data = Synthesize(key, rate);
                clip = AudioClip.Create(key, data.Length, 1, rate, false); clip.SetData(data, 0); clips[key] = clip;
            }
            // Aynı ses art arda çalınınca tekdüze olmasın diye perde her seferinde biraz değişir
            bool varied = key is "hit" or "heavyhit" or "swing" or "heavy" or "block" or "step";
            source.pitch = varied ? .92f + (float)pitchRandom.NextDouble() * .16f : 1;
            source.PlayOneShot(clip, key is "hit" or "heavyhit" ? 1.25f : key is "swing" ? .8f : key is "step" ? .3f : key is "skid" ? .6f : 1);
        }

        // Kısa ses efektleri, dosya kullanmadan üretilir.
        static float[] Synthesize(string key, int rate)
        {
            var rng = new System.Random(key.GetHashCode());
            float duration = key switch { "rustle" => .5f, "shrine" => .9f, "spirit" => .6f, "heal" => .5f, "parry" => .7f, "shot" => .5f, "block" => .35f, "heavyhit" => .32f, "heavy" => .26f, "swing" => .2f, "hit" => .2f,
                "execute" => .7f, "skid" => .28f, "climb" => .3f, "land" => .2f, "grab" => .12f, "step" => .1f, _ => .16f };
            var data = new float[(int)(rate * duration)];
            float low = 0, low2 = 0, phase = 0, peak = .0001f;
            float[] partials = { 1740, 2610, 3720, 4980 };
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate, u = t / duration, noise = (float)rng.NextDouble() * 2 - 1, v;
                switch (key)
                {
                    case "swing":
                    case "heavy":
                    {
                        // Kılıç savurma: bant geçiren gürültü, açılıp kapanan zarf
                        float env = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI); env *= env;
                        float cutoff = Mathf.Lerp(.04f, key == "heavy" ? .22f : .38f, env);
                        low = Mathf.Lerp(low, noise, cutoff); low2 = Mathf.Lerp(low2, low, cutoff);
                        v = (low - low2) * env * 2.4f;
                        break;
                    }
                    case "hit":
                    case "heavyhit":
                    {
                        // Vuruş: düşen perdeli gövde darbesi ve kısa çatırtı
                        bool heavy = key == "heavyhit";
                        float f = Mathf.Lerp(heavy ? 120 : 160, 42, Mathf.Clamp01(t / .12f)); phase += f / rate;
                        float thump = Mathf.Sin(2 * Mathf.PI * phase) * Mathf.Exp(-t * (heavy ? 13 : 20));
                        low = Mathf.Lerp(low, noise, .55f);
                        v = thump * .95f + low * Mathf.Exp(-t * (heavy ? 32 : 45)) * .75f;
                        break;
                    }
                    case "block":
                    case "parry":
                    {
                        // Metal çınlaması: uyumsuz kısmi tonlar, savuşturmada daha parlak ve uzun
                        float ring = 0, shift = key == "parry" ? 1.12f : 1;
                        for (int k = 0; k < partials.Length; k++) ring += Mathf.Sin(2 * Mathf.PI * partials[k] * shift * t + k) * Mathf.Exp(-t * ((key == "parry" ? 5 : 8) + k * 4)) / (k + 1);
                        v = ring * .55f + noise * Mathf.Exp(-t * 60) * .6f;
                        break;
                    }
                    case "step":
                    case "land":
                    {
                        // Ayak sesi ve iniş: kısa, boğuk gövde darbesi
                        bool land = key == "land";
                        float f = Mathf.Lerp(land ? 95 : 85, 38, Mathf.Clamp01(t / .08f)); phase += f / rate;
                        low = Mathf.Lerp(low, noise, .3f);
                        v = Mathf.Sin(2 * Mathf.PI * phase) * Mathf.Exp(-t * (land ? 18 : 38)) + low * Mathf.Exp(-t * 60) * .5f;
                        break;
                    }
                    case "skid":
                    {
                        // Kayma: taşta sürtünen çakıl
                        float env = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI);
                        low = Mathf.Lerp(low, noise, .25f);
                        float grit = rng.NextDouble() > .88 ? noise : 0;
                        v = (low * .8f + grit * .6f) * env;
                        break;
                    }
                    case "grab":
                        low = Mathf.Lerp(low, noise, .5f);
                        v = low * Mathf.Exp(-t * 40);
                        break;
                    case "rustle":
                    {
                        // Hışırtı: yaprak ve kürk sürtünmesi, üç kısa kabarma ve kuru çıtırtılar; alçak, boğuk
                        float swell = 0;
                        for (int k = 0; k < 3; k++) swell = Mathf.Max(swell, Mathf.Exp(-Mathf.Pow((u - (.12f + k * .3f)) * 7, 2)));
                        low = Mathf.Lerp(low, noise, .18f);
                        float crackle = rng.NextDouble() > .985 ? noise : 0;
                        v = (low * 1.4f + crackle * .5f) * swell * .6f;
                        break;
                    }
                    case "shot":
                        low = Mathf.Lerp(low, noise, .35f); phase += 58f / rate;
                        v = low * Mathf.Exp(-t * 9) * .9f + Mathf.Sin(2 * Mathf.PI * phase) * Mathf.Exp(-t * 10) * .7f;
                        break;
                    case "execute":
                    {
                        // İnfaz: derin darbe ve uzun çınlama
                        float f = Mathf.Lerp(110, 32, Mathf.Clamp01(t / .25f)); phase += f / rate;
                        float ring = 0;
                        for (int k = 0; k < partials.Length; k++) ring += Mathf.Sin(2 * Mathf.PI * partials[k] * .5f * t + k) * Mathf.Exp(-t * (5 + k * 3)) / (k + 1);
                        low = Mathf.Lerp(low, noise, .4f);
                        v = Mathf.Sin(2 * Mathf.PI * phase) * Mathf.Exp(-t * 7) + ring * .35f + low * Mathf.Exp(-t * 25) * .6f;
                        break;
                    }
                    case "jump":
                    case "jump2":
                    case "dodge":
                    case "climb":
                        low = Mathf.Lerp(low, noise, key == "jump2" ? .16f : .08f);
                        v = low * Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI) * 1.6f;
                        break;
                    default:
                    {
                        // İyileşme, yol taşı, kurt: tınılı parıltı
                        float f = key == "spirit" ? 220 : key == "heal" ? 520 : 392;
                        v = (Mathf.Sin(2 * Mathf.PI * f * t) + .5f * Mathf.Sin(2 * Mathf.PI * f * 1.5f * t) + .3f * Mathf.Sin(2 * Mathf.PI * f * 2.01f * t)) * Mathf.Exp(-t * 3) * Mathf.Min(1, t * 30) * .35f
                            + noise * .04f * Mathf.Exp(-t * 4);
                        break;
                    }
                }
                // Sonda tık sesi olmasın diye kısa kapanış
                v *= Mathf.Clamp01((duration - t) * 40);
                data[i] = v; peak = Mathf.Max(peak, Mathf.Abs(v));
            }
            for (int i = 0; i < data.Length; i++) data[i] *= .9f / peak;
            return data;
        }
    }
}
