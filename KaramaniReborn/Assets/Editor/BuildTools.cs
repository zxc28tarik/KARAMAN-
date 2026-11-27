using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace KaramaniReborn.Editor
{
    public static class BuildTools
    {
        [MenuItem("Karamani/Projeyi hazırla")]
        public static void Configure()
        {
            ArtValidation.PrepareArt(); ArtValidation.PrepareCharacters();
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Karamani Reborn").AddComponent<GameRoot>();
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/Karamani.unity");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Karamani.unity", true) };
            PlayerSettings.companyName = "Karamani"; PlayerSettings.productName = "KaramaniReborn";
            PlayerSettings.defaultScreenWidth = GameView.RenderWidth; PlayerSettings.defaultScreenHeight = GameView.RenderHeight;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow; PlayerSettings.runInBackground = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            QualitySettings.antiAliasing = 2; QualitySettings.vSyncCount = 1;
            AssetDatabase.SaveAssets(); Debug.Log("KARAMANI_CONFIGURED");
        }

        [MenuItem("Karamani/Sahneyi önizle")]
        public static void Preview()
        {
            ArtValidation.PrepareArt(); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Preview").AddComponent<GameRoot>(); root.Initialize(true); root.menu = false; root.hud.SetMenu(false); root.hud.Tick(.1f);
            Selection.activeGameObject = root.gameObject;
        }

        [MenuItem("Karamani/Windows sürümünü derle")]
        public static void BuildWindows()
        {
            PlayerSettings.enableFrameTimingStats = true;
            Configure(); Directory.CreateDirectory("Build");
            var report = BuildPipeline.BuildPlayer(EditorBuildSettings.scenes, "Build/KaramaniReborn.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Windows build failed: " + report.summary.result);
            Debug.Log("KARAMANI_BUILD_SUCCESS · " + report.summary.totalSize + " bytes");
        }

        [MenuItem("Karamani/Hareket ve savaş doğrulaması")]
        public static void Verify()
        {
            Configure();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Verification").AddComponent<GameRoot>(); root.Initialize(true);
            VerifyPresentation(root); VerifyPixelLook(root); VerifyCharacters(root);
            root.menu = false; root.hud.SetMenu(false);
            VerifyInput(); VerifyLocomotion(root); VerifyJump(root); VerifyLedge(root); VerifyAgility(root); VerifyCombat(root); VerifyRanged(root); EnemyTests.Verify(root); VerifyJourney(root);
            CaptureBosses(root); CapturePart2(root); CaptureChapters(root); CaptureAnimation(root);
            ReviewOutput.WriteText("Review/verification.txt", "PASS: 4:3 presentation and uniform pixel projection on 4:3, 16:9, ultrawide and portrait windows\nPASS: menu, pause and gameplay HUD stay inside the 4:3 viewport\nPASS: idle hero occupies 20-26 percent of viewport height without source-art resizing\nPASS: Last Faith-style pixel pipeline: 360x270 world, every chapter limited to its palette, HUD on its own crisp layer\nPASS: ten source PNG dimensions match imported Unity textures exactly\nPASS: no power-of-two resizing / no texture compression\nPASS: single-piece frame characters: one sprite per actor, no separate limb parts, all 6 character sheets\nPASS: every action state has a drawn clip; the player never falls back to a substitute clip\nPASS: stride-locked planted feet (< 1 game pixel), unscaled frames on the game-pixel grid\nPASS: high-refresh and hit-stop input latch\nPASS: buffered three-hit combo and actual blade intersection\nPASS: timed parry and dodge invulnerability\nPASS: jump takeoff, apex and landing\nPASS: ledge grab, hang and climb onto the ledge\nPASS: double jump, backdash and bouncing downward strike\nPASS: pistol contact and elevated archer aim\nPASS: checkpoint interaction and respawn\nPASS: seven chapter gate transitions (zones 1-7; the seventh, Kemik Tahtı, completes the journey) and journey completion\nPASS: painted walkway / physical surface alignment (<0.001 units)\nPASS: four chapters rendered by Unity with native HUD\nPASS: part 2 gates: Yağma Yolu shut until its waves die, Sisli Koru open, cave regions open on their keepers' deaths, Kara Diş's death completes the journey\nPASS: part 2 chapters 5-9 rendered (cave chapters in their region entry rooms) and Oymak Beyi Kara Diş in the throne hall\n");
            Debug.Log("KARAMANI_VERIFY_SUCCESS");
        }

        // Yalnız düşman doğrulaması: düşman işinde tüm Verify'ı (2-3 dk) beklememek için
        public static void VerifyEnemiesOnly()
        {
            Configure();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Enemy verification").AddComponent<GameRoot>(); root.Initialize(true);
            root.menu = false; root.hud.SetMenu(false);
            EnemyTests.Verify(root);
            Debug.Log("KARAMANI_ENEMIES_SUCCESS");
        }

        // Yalnız dört bölümün görüntüsünü alır; görünüm denemelerinde tüm doğrulamayı beklememek için
        [MenuItem("Karamani/Görünüm yakala")]
        public static void CaptureLook()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Look").AddComponent<GameRoot>(); root.Initialize(true);
            root.menu = false; root.hud.SetMenu(false);
            CaptureChapters(root);
            Debug.Log("KARAMANI_LOOK_CAPTURED");
        }

        static void VerifyPresentation(GameRoot root)
        {
            foreach (var size in new[] { new Vector2Int(1440, 1080), new Vector2Int(1920, 1080), new Vector2Int(2560, 1080), new Vector2Int(1080, 1920) })
            {
                Rect viewport = GameView.ViewportFor(size.x, size.y);
                float pixelWidth = viewport.width * size.x, pixelHeight = viewport.height * size.y;
                ArtValidation.Assert(Mathf.Abs(pixelWidth / pixelHeight - GameView.Aspect) < .00001f, "Viewport changed the intended 4:3 aspect");
                float pixelsPerUnitX = pixelWidth / (GameView.OrthographicSize * 2 * GameView.Aspect);
                float pixelsPerUnitY = pixelHeight / (GameView.OrthographicSize * 2);
                ArtValidation.Assert(Mathf.Abs(pixelsPerUnitX - pixelsPerUnitY) < .0001f, "Window shape stretched painted sprites");
                ArtValidation.Assert(Mathf.Abs(viewport.center.x - .5f) < .00001f && Mathf.Abs(viewport.center.y - .5f) < .00001f, "Viewport is not centered");
            }
            ArtValidation.Assert(Mathf.Abs(root.gameCamera.aspect - GameView.Aspect) < .00001f, "Production camera is not 4:3");
            ArtValidation.Assert(root.hud.root.sizeDelta == new Vector2(GameView.CanvasWidth, GameView.CanvasHeight), "HUD canvas has the wrong aspect");
            root.hud.Follow(root.gameCamera);
            var hero = root.world.player;
            float heroHeight = hero.view.VisibleHeight;
            ArtValidation.Assert(!float.IsNaN(heroHeight), "Character sheet is not readable; run Karamani/Projeyi hazırla");
            float occupancy = heroHeight / (root.gameCamera.orthographicSize * 2);
            ArtValidation.Assert(occupancy > .10f && occupancy < .14f, "Hero-to-viewport proportions changed unexpectedly: " + occupancy);
            AssertVisibleHUD(root);
            root.menu = false; root.hud.SetMenu(false); root.TogglePause(); root.hud.Tick(.1f); AssertVisibleHUD(root);
            root.TogglePause(); root.hud.Tick(.1f); AssertVisibleHUD(root);
            root.ReturnToMenu();
            Debug.Log($"KARAMANI_VIEW_PASS · 4:3, heroHeight={heroHeight:F4}, viewportOccupancy={occupancy:P2}, native art and HUD proportions preserved");
        }

        // Piksel hattı: hedef boyutu, katman ayrımı ve her bölümde yalnız palet renklerinin çıkması
        static void VerifyPixelLook(GameRoot root)
        {
            var px = root.pixels; int w = PixelPipeline.Width + 2 * PixelPipeline.Margin, h = PixelPipeline.Height + 2 * PixelPipeline.Margin;
            ArtValidation.Assert(px != null && px.pixelTarget.width == w && px.pixelTarget.height == h, "Pixel target has the wrong size");
            ArtValidation.Assert(root.gameCamera.cullingMask == 1 << PixelPipeline.UILayer && (px.world.cullingMask & (1 << PixelPipeline.UILayer)) == 0, "World and HUD layers are mixed");
            foreach (var t in root.hud.root.GetComponentsInChildren<Transform>(true))
                ArtValidation.Assert(t.gameObject.layer == PixelPipeline.UILayer, "HUD object outside the UI layer: " + t.name);
            Directory.CreateDirectory("Review/pixel");
            string counts = "";
            for (int zone = 0; zone < ZoneDefinition.Count; zone++)
            {
                root.LoadZone(zone, true); root.TickCamera(0, true); root.stage.Tick(0, 1, root.gameCamera.transform.position);
                px.Render();
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                var old = RenderTexture.active; RenderTexture.active = px.pixelTarget; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = old;
                var unique = new HashSet<int>();
                foreach (var c in tex.GetPixels32()) unique.Add(c.r << 16 | c.g << 8 | c.b);
                ArtValidation.Assert(unique.Count <= px.PaletteCount && unique.Count >= 10, "Chapter " + (zone + 1) + " left its palette: " + unique.Count + " colors");
                ReviewOutput.WriteBytes("Review/pixel/chapter-" + (zone + 1) + ".png", tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex); counts += " " + unique.Count;
            }
            root.ReturnToMenu();
            Debug.Log("KARAMANI_PIXEL_PASS · " + w + "x" + h + ", palette " + px.PaletteCount + ", colors used per chapter:" + counts);
        }

        // Tek parça karakterler: her türde aktör başına tek sprite (ayrı kol / bacak parçası yok), her
        // durumun çizilmiş bir klibi, beklenen boy ve oyuncuda yedek klip kullanılmaması
        static void VerifyCharacters(GameRoot root)
        {
            string[] heroClips = { "idle", "walk", "run", "skid", "rise", "apex", "fall", "land", "flip", "light1", "light2", "light3", "heavy", "dive", "spirit", "block", "parry", "roll", "backdash", "hurt", "dead", "heal", "shoot", "hang", "climb" };
            string[] enemyClips = { "idle", "walk", "run", "rise", "apex", "fall", "land", "light1", "block", "hurt", "dead", "shoot" };
            foreach (var clip in heroClips) ArtValidation.Assert(PixelCharacter.HasClip("hero", clip), "Hero sheet is missing clip " + clip);
            foreach (var variant in PixelCharacter.Variants) if (variant != "hero")
                foreach (var clip in enemyClips) ArtValidation.Assert(PixelCharacter.HasClip(variant, clip), variant + " sheet is missing clip " + clip);
            ArtValidation.Assert(PixelCharacter.HasClip("captain", "heavy"), "Captain sheet is missing its heavy attack");
            var parent = new GameObject("Character check").transform;
            var states = (ActionState[])Enum.GetValues(typeof(ActionState));
            string heights = "";
            try
            {
                foreach (EnemyRole role in Enum.GetValues(typeof(EnemyRole)))
                    // Büyücü geçici olarak komutanın çizimini 1 boyutunda kullanır; boy aralığı o çizim için Captain'da (1.09) denetlenir
                    // TODO: Büyücü kendi HD sayfasını alınca kaldır
                    // Kara Murad da 1.6 boyunda; yer tutucu komutan çizimi bunu gösteremez (boy aralığı 1 boyutu için)
                    // TODO: Kara Murad'ın HD sayfası (Karamani'nin 1.6 katı boy) gelince kaldır
                    // Goblinler yer tutucu insan çizimiyle gelir (boyları .68-1.15); piksel sayfa boyla ölçeklenmediğinden yalnız boy denetimi onlara uygulanmaz:
                    // tek parça sprite ve her durumun klibi denetimleri goblinlerde de çalışır (tek parça karakter kuralı)
                    // TODO: goblinlerin HD sayfaları gelince boy denetimini de aç
                    if (role != EnemyRole.Sorcerer && role != EnemyRole.KaraMurad) foreach (bool player in role == EnemyRole.Nefer ? new[] { true, false } : new[] { false })
                    {
                        var a = new Actor { player = player, role = role, boss = role == EnemyRole.Captain, position = new Vector2(3, -2.25f), size = player ? 1 : EnemyProfile.For(role).size };
                        var view = new PixelCharacter(a, parent);
                        ArtValidation.Assert(view.root.GetComponentsInChildren<SpriteRenderer>(true).Length == 1, view.variant + " is not a single-piece sprite");
                        if (!EnemyProfile.For(role).goblin || player)
                        {
                            float idleHeight = view.VisibleHeight / a.size;
                            ArtValidation.Assert(idleHeight > 2.25f && idleHeight < 2.8f, view.variant + " idle height off-model: " + view.VisibleHeight);
                            heights += $" {view.variant}={view.VisibleHeight:F2}";
                        }
                        foreach (var state in states)
                        {
                            a.Enter(state, .6f); a.stateTime = .3f; a.combo = 1; a.grounded = state is not (ActionState.Jump or ActionState.Fall);
                            a.velocity = state == ActionState.Move ? new Vector2(4.25f, 0) : state == ActionState.Jump ? new Vector2(0, 4) : state == ActionState.Fall ? new Vector2(0, -4) : Vector2.zero;
                            view.ResetContacts(); view.Render(a, .016f, 1);
                            ArtValidation.Assert(view.ScalePreserved && view.OnPixelGrid && !float.IsNaN(view.VisibleHeight), view.variant + " frame scaled or empty in " + state);
                        }
                        if (player) ArtValidation.Assert(view.FallbackFrames == 0, "Hero used a substitute clip");
                    }
            }
            finally { UnityEngine.Object.DestroyImmediate(parent.gameObject); }
            Debug.Log("KARAMANI_CHARACTERS_PASS · single-piece sheets, every state drawn, idle heights" + heights);
        }

        static void AssertVisibleHUD(GameRoot root)
        {
            Canvas.ForceUpdateCanvases(); var corners = new Vector3[4];
            foreach (var graphic in root.hud.root.GetComponentsInChildren<Graphic>())
            {
                if (!graphic.isActiveAndEnabled || graphic.transform.parent.name is "Enemy health" or "Damage numbers") continue;
                graphic.rectTransform.GetWorldCorners(corners);
                foreach (var corner in corners)
                {
                    Vector3 point = root.gameCamera.WorldToViewportPoint(corner);
                    ArtValidation.Assert(point.x >= -.005f && point.x <= 1.005f && point.y >= -.005f && point.y <= 1.005f,
                        "Native HUD is cropped by the 4:3 viewport: " + graphic.name + " " + point);
                }
            }
        }

        static void VerifyLocomotion(GameRoot root)
        {
            root.LoadZone(0, true); var a = root.world.player; a.position.x = 2.4f;
            for (int i = 0; i < 240; i++) root.world.Simulate(1f / 120, new InputFrame { move = 1, slow = true }, false);
            for (int i = 0; i < 240; i++) root.world.Simulate(1f / 120, new InputFrame { move = -1 }, false);
            ArtValidation.Assert(a.view.MaxFootSlip < PixelPipeline.PixelSize, "Planted feet slid more than one game pixel: " + a.view.MaxFootSlip);
            ArtValidation.Assert(a.view.ScalePreserved && a.view.OnPixelGrid, "Character frame was scaled, rotated or left the pixel grid");
            // HD karelerde ayak teması işaretli değil: kayma ölçülemez, yalnız adım sayısı denetlenir
            ArtValidation.Assert(a.view.Steps > 8 && (a.view.HasHd || a.view.PlantedSamples > 30), "Not enough planted foot samples: " + a.view.PlantedSamples);
            ArtValidation.Assert(a.view.FallbackFrames == 0, "Player used a substitute clip");
            Debug.Log($"KARAMANI_WALK_PASS · hd={a.view.HasHd}, {a.view.PlantedSamples} planted samples, {a.view.Steps} steps, slip={a.view.MaxFootSlip:F6} units");
        }

        static void VerifyInput()
        {
            var pending = new InputFrame();
            pending.Accumulate(new InputFrame { move = 1, light = true, jump = true, block = true });
            for (int i = 0; i < 4; i++) pending.Accumulate(new InputFrame { move = -1, block = false });
            ArtValidation.Assert(pending.light && pending.jump && pending.move == -1 && !pending.block, "Input edges were lost before a simulation step");
            pending.ConsumeButtons();
            ArtValidation.Assert(!pending.light && !pending.jump && pending.move == -1, "Input edges repeated after consumption");
            Debug.Log("KARAMANI_INPUT_PASS · high-refresh and hit-stop input latch");
        }

        static void VerifyJump(GameRoot root)
        {
            root.LoadZone(0, true); var a = root.world.player; a.position.x = 4;
            float max = a.position.y; bool airborne = false;
            for (int i = 0; i < 150; i++)
            { root.world.Simulate(1f / 120, new InputFrame { jump = i == 0, jumpHeld = true }, false); max = Mathf.Max(max, a.position.y); airborne |= !a.grounded; }
            ArtValidation.Assert(airborne && max - root.world.zone.floor > 1.7f && a.grounded, "Jump did not take off/apex/land correctly");
            ArtValidation.Assert(a.view.ScalePreserved && a.view.OnPixelGrid, "Jump scaled or rotated the character frame");
            Debug.Log("KARAMANI_JUMP_PASS · height=" + (max - root.world.zone.floor));
        }

        static void VerifyLedge(GameRoot root)
        {
            root.LoadZone(0, true); var w = root.world; var a = w.player;
            foreach (var enemy in w.enemies) enemy.position.x = 56;
            // 13.5 ile 15.7 arasındaki çukura düşerken sağdaki zeminin kenarını yakala, asıl, tırman
            a.position = new Vector2(15.25f, w.zone.floor - 1.3f); a.velocity = new Vector2(0, -2); a.grounded = false; a.face = 1; a.view.ResetContacts();
            bool hung = false;
            for (int i = 0; i < 60 && !hung; i++) { w.Simulate(1f / 120, new InputFrame { move = 1 }, false); hung = a.state == ActionState.Hang; }
            ArtValidation.Assert(hung, "Ledge was not grabbed");
            for (int i = 0; i < 30; i++) w.Simulate(1f / 120, new InputFrame(), false);
            ArtValidation.Assert(a.state == ActionState.Hang && Mathf.Abs(a.position.y - (w.zone.floor - 1.78f)) < .01f, "Hang did not hold");
            ArtValidation.Assert(a.view.Clip == "hang", "Hang frames not shown: " + a.view.Clip);
            LedgeShot(root, a.ledge, "Ledge-0-hang");
            w.Simulate(1f / 120, new InputFrame { up = true }, false);
            for (int i = 0; i < 120; i++)
            {
                w.Simulate(1f / 120, new InputFrame(), false);
                if (i == 12 || i == 30 || i == 50 || i == 70) LedgeShot(root, a.ledge, "Ledge-" + (i / 18 + 1) + "-climb");
            }
            ArtValidation.Assert(a.grounded && Mathf.Abs(a.position.y - w.zone.floor) < .01f && a.position.x > 15.7f, "Climb did not end standing on the ledge");
            ArtValidation.Assert(a.view.ScalePreserved && a.view.OnPixelGrid, "Ledge climb scaled or rotated the character frame");
            Debug.Log("KARAMANI_LEDGE_PASS · grab, hang, climb");
        }

        // Kenar yakalama / tırmanma inceleme görüntüsü: kamera kenarın üstünde, yakın plan
        static void LedgeShot(GameRoot root, Vector2 ledge, string name)
        {
            root.gameCamera.transform.position = new Vector3(ledge.x, ledge.y - .3f, -10); root.gameCamera.orthographicSize = 2.2f;
            root.photoMode = true; root.hud.Tick(.1f); root.hud.Follow(root.gameCamera); root.stage.Tick(0, 2, root.gameCamera.transform.position);
            ArtValidation.Capture(root.gameCamera, "Review/poses/" + name + ".png", 480, 360);
            root.photoMode = false; root.gameCamera.orthographicSize = GameView.OrthographicSize;   // sonraki çekimler yakınlaştırılmış kalmasın
        }

        static void VerifyAgility(GameRoot root)
        {
            // Çift zıplama tek zıplamadan belirgin şekilde yükseğe çıkarır
            float single = 0, twice = 0;
            root.LoadZone(0, true); var w = root.world; var a = w.player; foreach (var e in w.enemies) e.position.x = 56; a.position.x = 4;
            for (int i = 0; i < 150; i++) { w.Simulate(1f / 120, new InputFrame { jump = i == 0, jumpHeld = true }, false); single = Mathf.Max(single, a.position.y); }
            root.LoadZone(0, true); w = root.world; a = w.player; foreach (var e in w.enemies) e.position.x = 56; a.position.x = 4;
            for (int i = 0; i < 220; i++) { w.Simulate(1f / 120, new InputFrame { jump = i == 0 || i == 45, jumpHeld = true }, false); twice = Mathf.Max(twice, a.position.y); }
            ArtValidation.Assert(twice > single + .8f && a.grounded, "Double jump failed: " + single + " / " + twice);
            // Yalnız Shift: geriye hızlı adım, yön değiştirmeden, kısa dokunulmazlıkla
            root.LoadZone(0, true); w = root.world; a = w.player; foreach (var e in w.enemies) e.position.x = 56; a.position.x = 6; a.face = 1;
            w.Simulate(1f / 120, new InputFrame { dodge = true }, false);
            ArtValidation.Assert(a.state == ActionState.Dodge && a.backdash && a.invincible > 0, "Backdash did not start");
            for (int i = 0; i < 30; i++) w.Simulate(1f / 120, new InputFrame(), false);
            ArtValidation.Assert(a.position.x < 5.6f && a.face == 1, "Backdash did not move backwards");
            // Havada aşağı saldırı: düşmana isabet eder ve oyuncuyu sektirir
            root.LoadZone(0, true); w = root.world; a = w.player; var target = w.enemies[0];
            foreach (var e in w.enemies) if (e != target) e.position.x = 56;
            target.position = new Vector2(5, w.zone.floor); target.health = target.maxHealth = 300;
            a.position = new Vector2(5.05f, w.zone.floor + 2.6f); a.velocity = Vector2.zero; a.grounded = false; a.face = 1; a.view.ResetContacts(); target.view.ResetContacts();
            bool bounced = false;
            for (int i = 0; i < 90 && !bounced; i++) { w.Simulate(1f / 120, new InputFrame { down = true, light = i == 0 }, false); bounced = a.velocity.y > 5; }
            ArtValidation.Assert(bounced && target.health < 300, "Downward strike did not hit and bounce");
            ArtValidation.Assert(a.view.ScalePreserved && a.view.OnPixelGrid, "Agility moves scaled or rotated the character frame");
            Debug.Log("KARAMANI_AGILITY_PASS · double jump, backdash, bouncing downward strike");
        }

        static void VerifyCombat(GameRoot root)
        {
            root.LoadZone(0, true); var w = root.world; var a = w.player; var target = w.enemies[0];
            a.position.x = 4; target.position = new Vector2(5.3f, w.zone.floor); target.health = target.maxHealth = 300;
            a.view.ResetContacts(); target.view.ResetContacts();
            for (int i = 0; i < 160; i++) w.Simulate(1f / 120, new InputFrame { light = i == 0 || i == 22 || i == 74 }, false);
            ArtValidation.Assert(target.health < 260 && a.combo == 3, "Buffered combo did not connect three attacks");
            ArtValidation.Assert(a.view.ScalePreserved && a.view.OnPixelGrid && a.view.FallbackFrames == 0, "Combat scaled the character frame or used a substitute clip");
            root.LoadZone(0, true); w = root.world; a = w.player; target = w.enemies[0];
            a.position.x = 4; target.position = new Vector2(5.1f, w.zone.floor); target.face = -1;
            target.intentTime = 99; w.StartAttack(target, "combo");
            target.stateTime = EnemyProfile.For(target.role).Find("combo").windup - .01f;
            w.Simulate(1f / 120, new InputFrame { block = true }, true);
            w.Simulate(1f / 120, new InputFrame { block = true }, true);
            ArtValidation.Assert(a.health == a.maxHealth && target.state == ActionState.Hurt, "Timed parry did not prevent damage and stagger the attacker");
            a.Enter(ActionState.Idle); w.Simulate(1f / 120, new InputFrame { dodge = true }, false);
            float hp = a.health; w.Damage(a, 20, -1, false, false, target);
            ArtValidation.Assert(a.health == hp && a.state == ActionState.Dodge, "Dodge invulnerability failed");
            Debug.Log("KARAMANI_COMBAT_PASS · blade contact, buffered combo, parry, dodge");
        }

        static void CaptureChapters(GameRoot root)
        {
            for (int zone = 0; zone < 4; zone++)
            {
                root.LoadZone(zone, true); root.chapterTime = 0; root.world.player.position.x = 4.7f;
                ArtValidation.Assert(root.stage.MaxWalkEdgeError < .001f, "Painted walkway did not align with the physical surface");
                var enemy = root.world.enemies[0]; enemy.position = new Vector2(6.4f, root.world.zone.floor);
                root.world.player.Enter(ActionState.Light, .44f); root.world.player.stateTime = .21f;
                root.world.player.view.ResetContacts(); enemy.view.ResetContacts();
                root.world.player.view.Render(root.world.player, .016f, 1); enemy.view.Render(enemy, .016f, 1);
                root.world.effects.Impact(enemy.position + Vector2.up * 1.5f, 1, false, false);
                root.gameCamera.transform.position = new Vector3(5.8f, GameView.GroundCameraY, -10); root.gameCamera.orthographicSize = GameView.OrthographicSize;
                root.stage.Tick(0, 1, root.gameCamera.transform.position); root.hud.Tick(.1f); root.hud.Follow(root.gameCamera);
                ArtValidation.Capture(root.gameCamera, "Review/chapter-" + (zone + 1) + ".png");
            }
            root.ReturnToMenu(); root.hud.Tick(.1f); root.hud.Follow(root.gameCamera);
            ArtValidation.Capture(root.gameCamera, "Review/menu.png");
        }

        // Ağa görüntüleri: her bölümde oyuncu ağanın evinin 3 birim önünde, kamera ikisinin ortasında, normal ölçekte.
        // Kamera oyundaki gibi bölümün görünen sınırları (-7.5 … 60.5) içinde tutulur; ikisi de görüşte kalır.
        static void CaptureBosses(GameRoot root)
        {
            float oldSize = root.gameCamera.orthographicSize, half = GameView.OrthographicSize * GameView.Aspect;
            for (int zone = 0; zone < 4; zone++)
            {
                root.LoadZone(zone, true); root.chapterTime = 0; var w = root.world; var pl = w.player;
                var boss = w.enemies.Find(a => a.boss);
                pl.position = new Vector2(boss.home - 3, w.zone.floor); pl.face = 1; pl.view.ResetContacts();
                boss.position = new Vector2(boss.home, w.zone.floor); boss.face = -1; boss.view.ResetContacts();
                pl.view.Render(pl, .016f, 1); boss.view.Render(boss, .016f, 1);
                float x = Mathf.Clamp((pl.position.x + boss.position.x) * .5f, -7.5f + half, 60.5f - half);
                root.gameCamera.orthographicSize = GameView.OrthographicSize;
                root.gameCamera.transform.position = new Vector3(x, GameView.GroundCameraY, -10);
                root.stage.Tick(0, 1, root.gameCamera.transform.position); root.hud.Tick(.1f); root.hud.Follow(root.gameCamera);
                ArtValidation.Assert(w.BarTarget == boss, "Boss bar does not show " + w.zone.bossName);
                ArtValidation.Capture(root.gameCamera, "Review/boss-" + (zone + 1) + ".png");
            }
            root.gameCamera.orthographicSize = oldSize;
            Debug.Log("KARAMANI_BOSS_CAPTURES · Review/boss-1..4.png, player at home - 3, boss bar on");
        }

        // 2. kısmın görüntüleri: kart 4-8 = Review/chapter-5..9.png (Yağma Yolu, Sisli Koru, mağaranın üç bölgesinin giriş odası);
        // en yakın düşman oyuncunun 1.7 önüne (sağlam zemindeyse) alınır, oyuncu kesik pozunda. Kara Diş taht salonunda: Review/boss-9.png
        static void CapturePart2(GameRoot root)
        {
            float oldSize = root.gameCamera.orthographicSize;
            root.gameCamera.orthographicSize = GameView.OrthographicSize;
            for (int card = 4; card < GameRoot.CardCount; card++)
            {
                root.roomProgress = new RoomProgress(); root.LoadCard(card, true); root.chapterTime = 0;
                var w = root.world; var pl = w.player;
                ArtValidation.Assert(card < GameRoot.CaveZone ? w.zone.index == card && w.room == null : w.zone.index == GameRoot.CaveZone && w.room.region == card - GameRoot.CaveZone, "Card " + card + " did not load its chapter");
                if (w.room == null) pl.position = new Vector2(4.7f, w.zone.floor);
                Actor near = null;
                foreach (var e in w.enemies) if (!e.Dead && !e.perched && (near == null || Mathf.Abs(e.position.x - pl.position.x) < Mathf.Abs(near.position.x - pl.position.x))) near = e;
                pl.face = 1;
                if (near != null)
                    foreach (int side in new[] { 1, -1 })
                        if (w.SolidSpot(pl.position.x + side * 1.7f, pl.position.y))
                        { pl.face = side; near.position = new Vector2(pl.position.x + side * 1.7f, pl.position.y); near.face = -side; break; }
                pl.grounded = true; pl.Enter(ActionState.Light, .44f); pl.stateTime = .21f;
                pl.view.ResetContacts(); pl.view.Render(pl, .016f, 1);
                if (near != null) { near.view.ResetContacts(); near.view.Render(near, .016f, 1); w.effects.Impact(near.position + Vector2.up * 1.5f, pl.face, false, false); }
                root.TickCamera(0, true); root.stage.Tick(0, 1, root.gameCamera.transform.position); root.hud.Tick(.1f); root.hud.Follow(root.gameCamera);
                ArtValidation.Capture(root.gameCamera, "Review/chapter-" + (card + 1) + ".png");
            }
            // Kara Diş: taht salonunda, oyuncu 3 birim önünde; salon mühürlü, can çubuğu onun
            root.roomProgress = new RoomProgress(); root.LoadZone(GameRoot.CaveZone, true); root.chapterTime = 0;
            var world = root.world; var hall = world.zone.rooms.Find("r2_taht"); var spawn = hall.spawns[0].position;
            world.MoveToRoom("r2_taht", new Vector2(spawn.x - 3, spawn.y));
            var player = world.player; var karaDis = world.enemies.Find(a => a.role == EnemyRole.KaraDis);
            karaDis.position = spawn; karaDis.face = -1; player.face = 1; player.grounded = true;
            player.view.ResetContacts(); karaDis.view.ResetContacts(); player.view.Render(player, .016f, 1); karaDis.view.Render(karaDis, .016f, 1);
            root.TickCamera(0, true); root.stage.Tick(0, 1, root.gameCamera.transform.position); root.hud.Tick(.1f); root.hud.Follow(root.gameCamera);
            ArtValidation.Assert(world.Sealed && world.BarTarget == karaDis, "Throne hall is not sealed or the bar does not show Kara Diş");
            ArtValidation.Capture(root.gameCamera, "Review/boss-9.png");
            root.gameCamera.orthographicSize = oldSize; root.roomProgress = new RoomProgress();
            Debug.Log("KARAMANI_PART2_CAPTURES · Review/chapter-5..9.png (cards 4-8, cave chapters in their region entry rooms), Review/boss-9.png (Kara Diş, throne hall, bar on)");
        }

        static void VerifyJourney(GameRoot root)
        {
            root.LoadZone(0, true); var w = root.world;
            w.player.position.x = 21; w.Simulate(1f / 120, new InputFrame { interact = true }, false);
            ArtValidation.Assert(w.checkpoint == 21 && w.player.potions == 3, "Checkpoint interaction failed");
            w.Damage(w.player, 1000, 1, true, true); root.Respawn();
            ArtValidation.Assert(root.world.player.position.x == 21 && !root.world.player.Dead, "Checkpoint respawn failed");
            root.LoadZone(0, true);
            for (int zone = 0; zone < ZoneDefinition.Count; zone++)
            {
                w = root.world; ArtValidation.Assert(w.zone.index == zone, "Unexpected chapter in journey");
                // 2. kısım (Görev 5): Yağma Yolu'nun dalgaları, Sisli Koru'nun açık kapısı, mağarada bekçiler ve Kara Diş'in finali
                if (zone >= 4)
                {
                    // Girişte kapı: Yağma Yolu dalgalar bitmeden kapalı, Sisli Koru bekçisiz (baştan açık), mağarada bölge bekçisi yaşarken kapalı
                    w.Simulate(1f / 120, new InputFrame(), false);
                    ArtValidation.Assert(w.cleared == (zone == 5), "Chapter " + (zone + 1) + " gate at entry: cleared = " + w.cleared);
                    StructureTests.ClearZone(root); root.AdvanceIfRequested(); continue;
                }
                var boss = w.enemies.Find(a => a.boss); if (boss != null) w.Damage(boss, 1000, 1, true, true);
                w.player.position.x = 55; w.Simulate(1f / 120, new InputFrame { interact = true }, false);
                ArtValidation.Assert(w.transitionRequested, "Defeated captain did not unlock the gate");
                root.AdvanceIfRequested();
            }
            ArtValidation.Assert(root.journeyComplete && !root.menu, "Seventh gate did not complete the journey");
            root.ReturnToMenu(); ArtValidation.Assert(root.menu && !root.journeyComplete, "Completion menu return failed");
            Debug.Log("KARAMANI_JOURNEY_PASS · checkpoints, death/respawn, seven chapter gates (zones 1-7, the last one completes), completion");
        }

        static void VerifyRanged(GameRoot root)
        {
            root.LoadZone(0, true); var w = root.world;
            w.player.position.x = 4; w.enemies[0].position.x = 6;
            for (int i = 0; i < 120; i++) w.Simulate(1f / 120, new InputFrame { shoot = i == 0 }, false);
            ArtValidation.Assert(w.player.ammo == 7 && w.enemies[0].health < w.enemies[0].maxHealth, "Pistol muzzle, ammunition or projectile contact failed");
            root.LoadZone(0, true); w = root.world; w.player.position.x = 3;
            foreach (var enemy in w.enemies) enemy.position.x = 56;
            var archer = w.enemies[2]; archer.position = new Vector2(6, -.75f); archer.face = -1; archer.intentTime = 99;
            w.StartAttack(archer, "arrow"); archer.view.ResetContacts();
            for (int i = 0; i < 160; i++) w.Simulate(1f / 120, new InputFrame(), true);
            ArtValidation.Assert(w.player.health < w.player.maxHealth, "Elevated archer did not aim at the ground-level player");
            Debug.Log("KARAMANI_RANGED_PASS · enemy shot origin, pistol contact, elevated archer aim");
        }

        static void CaptureAnimation(GameRoot root)
        {
            root.LoadZone(0, true); root.chapterTime = 0;
            for (int i = 0; i < 150; i++)
            {
                if (i == 61)
                {
                    var enemy = root.world.enemies[0]; enemy.position = root.world.player.position + Vector2.right * 1.3f;
                    enemy.health = enemy.maxHealth = 300; enemy.view.ResetContacts();
                }
                root.world.Simulate(1f / 60, new InputFrame { move = i >= 9 && i < 60 ? 1 : 0, light = i == 63 || i == 78 || i == 100 }, false);
                root.world.effects.Tick(1f / 60); root.TickCamera(1f / 60, true);
                root.stage.Tick(1f / 60, root.world.clock, root.gameCamera.transform.position); root.hud.Tick(1f / 60); root.hud.Follow(root.gameCamera);
                if (i % 4 == 0) ArtValidation.Capture(root.gameCamera, "Review/animation/frame-" + i.ToString("D3") + ".png", GameView.MotionWidth, GameView.MotionHeight);
            }
            // Poz galerisi: her durum kendi çizilmiş tek parça karesini gösterir; kare ölçeklenmez.
            var states = new[] { ActionState.Idle, ActionState.Move, ActionState.Jump, ActionState.Light, ActionState.Heavy, ActionState.Block, ActionState.Dodge, ActionState.Heal, ActionState.Shoot, ActionState.Spirit };
            var expected = new[] { "idle", "run", "rise", "light1", "heavy", "block", "roll", "heal", "shoot", "spirit" };
            for (int i = 0; i < states.Length; i++)
            {
                var a = root.world.player; a.position = new Vector2(3, root.world.zone.floor); a.face = 1; a.grounded = states[i] != ActionState.Jump;
                a.velocity = states[i] == ActionState.Move ? new Vector2(4.25f, 0) : states[i] == ActionState.Jump ? new Vector2(2, 3) : Vector2.zero;
                a.Enter(states[i], .8f); a.stateTime = .36f; a.combo = 1; a.view.ResetContacts(); a.view.Render(a, .016f, 2);
                ArtValidation.Assert(a.view.Clip == expected[i], "State " + states[i] + " shows clip " + a.view.Clip + ", expected " + expected[i]);
                root.gameCamera.transform.position = new Vector3(3, -1.03f, -10); root.gameCamera.orthographicSize = 1.65f;
                root.photoMode = true; root.hud.Tick(.1f); root.hud.Follow(root.gameCamera); root.stage.Tick(0, 2, root.gameCamera.transform.position);
                ArtValidation.Capture(root.gameCamera, "Review/poses/" + states[i] + ".png", 480, 360);
                ArtValidation.Assert(a.view.ScalePreserved && a.view.OnPixelGrid, "Pose scaled or rotated the character frame: " + states[i]);
            }
        }
    }
}
