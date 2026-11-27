using System;
using UnityEngine;

namespace KaramaniReborn
{
    // --karamani-almos-art: kayıt yazmayan19ekran çevre ve Álmos çizim denemesi.
    public sealed class AlmosEnvironmentTrial : MonoBehaviour
    {
        public const string BackgroundPath = "Environment/Almos01/background-v1", GroundPath = "Environment/Almos01/ground-v1";
        public GameRoot game;
        float accumulator, clock;
        InputFrame pending;
        AlmosTraversalProgress progress;
        AlmosArtGallery gallery;

        public static AlmosTraversalProgress Apply(GameRoot game, bool almosCharacter = false)
        {
            if (!game.reviewMode) throw new InvalidOperationException("Çevre denemesi yalnız kayıt yazmayan kipte açılır");
            game.PreviewZone(2);
            foreach (var enemy in game.world.enemies) enemy.view.Destroy();
            game.world.enemies.Clear(); game.world.sound = null; game.world.checkpointSaved = null;
            if (almosCharacter)
            {
                var actor = game.world.player; actor.view.Destroy(); actor.heroIdentity = HeroIdentity.Almos;
                new PixelCharacter(actor, game.world.actorsRoot);
            }
            var zone = game.world.zone;
            zone.title = "ÁLMOS · DÖNÜŞ YOLU"; zone.subtitle = "19 ekran · kasabadan doğu çıkışına"; zone.bossName = "";
            zone.objective = almosCharacter ? "Álmos · süzülme, hareket ve çizim denemesi" : "Karamani yalnız ölçek ve hareket vekilidir.";
            zone.perches = Array.Empty<Vector2>();
            AlmosTraversal.Configure(zone);
            var parent = game.stage.root.parent;
            var old = game.stage.root.gameObject; old.SetActive(false);
            if (Application.isPlaying) Destroy(old); else DestroyImmediate(old);
            game.stage = new StageArt(zone, parent, new EnvironmentArt(BackgroundPath, GroundPath, customPlatforms: true));
            AlmosTraversal.Draw(zone, game.stage.root);
            game.menu = game.paused = game.journeyComplete = game.mapView = false;
            game.hud.Bind(game.world); game.hud.SetMenu(false); game.hud.SetPause(false); game.hud.SetMap(false);
            game.hud.SetTraversalMode(true);
            if (almosCharacter) game.hud.SetAlmosControls();
            var progress = new AlmosTraversalProgress(); UpdateHUD(game, progress);
            // Denemeden normal kayıtlı kampanyaya geçilmez; menü düğmesi açıkça çıkışı anlatır.
            game.hud.SetTrialExitNavigation();
            game.world.player.position = new Vector2(6, zone.floor); game.world.player.velocity = Vector2.zero;
            game.world.player.Enter(ActionState.Idle); game.world.player.view.ResetContacts();
            AlmosPresentation.Clearance(game.world.player, zone);
            game.world.player.view.Render(game.world.player, 0, 0);
            game.TickCamera(0, true); game.stage.Tick(0, 0, game.gameCamera.transform.position);
            game.hud.Tick(0); game.hud.Follow(game.gameCamera);
            return progress;
        }

        public static void UpdateHUD(GameRoot game, AlmosTraversalProgress progress)
        {
            game.hud.ObjectiveOverride = progress.Finished ? game.world.player.IsAlmos ? "PARKUR TAMAMLANDI · Álmos çizim denemesi" : "PARKUR TAMAMLANDI · Karamani hareket vekilidir."
                : AlmosTraversal.Area(game.world.player.position) + " · Güvenli nokta " + (progress.RecoveryIndex + 1) + "/" + AlmosTraversal.RecoveryPoints.Length;
        }

        void Start() { progress = Apply(game, true); gallery = new AlmosArtGallery(game); }
        void OnDestroy() { gallery?.Dispose(); }

        void Update()
        {
            if (!game || game.world == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .08f); clock += dt;
            bool wasGallery = gallery != null && gallery.Active;
            gallery?.HandleInput();
            if (Input.GetKeyDown(KeyCode.Escape) && !wasGallery) game.TogglePause();
            if (gallery != null && gallery.Active)
            { accumulator = 0; pending = default; gallery.Tick(dt, clock); game.hud.Tick(0); return; }
            if (!game.paused)
            {
                pending.Accumulate(InputFrame.Read()); accumulator += dt;
                int steps = 0;
                while (accumulator >= 1f / 120 && steps++ < 12)
                {
                    progress.Step(game.world, 1f / 120, pending, true); pending.ConsumeButtons(); accumulator -= 1f / 120;
                    // Deneme sınırları: kampanya geçişi/ölüm ekranı/kayıt yok.
                    game.world.transitionRequested = false;
                }
                game.world.effects.Tick(dt); game.TickCamera(dt);
            }
            else { accumulator = 0; pending = default; }
            game.stage.Tick(game.paused ? 0 : dt, clock, game.gameCamera.transform.position);
            // PixelPipeline.OnWillRenderObject normal kamera çiziminden önce çağrılır;
            // burada ayrıca Render çağırmak aynı kareyi iki kez çizdirirdi.
            UpdateHUD(game, progress); game.hud.Tick(dt); game.hud.Follow(game.gameCamera);
        }
    }
}
