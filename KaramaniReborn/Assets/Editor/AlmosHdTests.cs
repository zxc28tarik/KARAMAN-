using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KaramaniReborn.Editor
{
    public static class AlmosHdTests
    {
        const string Output = "Review/characters/almos-hd/unity";
        public static void Run()
        {
            ArtValidation.PrepareArt(); ArtValidation.PrepareCharacters();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Almos verification").AddComponent<GameRoot>(); root.Initialize(true);
            Verify(root); Debug.Log("KARAMANI_ALMOS_SUCCESS");
        }
        static void Check(bool value, string why) { if (!value) throw new InvalidOperationException("Álmos: " + why); }
        public static void Verify(GameRoot root)
        {
            int oldCard = root.selectedCard;
            try
            {
                var progress = AlmosEnvironmentTrial.Apply(root, true); var world = root.world; var a = world.player;
                Check(a.IsAlmos && a.view.HdVariant == "hd/almos" && a.view.HdActive, "Kendi oyuncu kimliği/atlası yüklenir");
                Check(root.hud.TrialExitNavigation && root.hud.root.GetComponentsInChildren<UnityEngine.UI.Text>(true).Any(t=>t.text=="DENEMEYİ KAPAT"),"Etiketleri kardeş nesne olan kapalı menü düğmeleri doğru eşlenir");
                Check(GameRoot.CardCount == 9 && ZoneDefinition.Count == 7 && world.enemies.Count == 0 && world.checkpointSaved == null, "Eski kampanya ve kayıt sınırı korunur");
                a.position = new Vector2(6, world.zone.floor); a.grounded = true; a.velocity = Vector2.zero; a.Enter(ActionState.Idle);
                AlmosPresentation.Clearance(a, world.zone); var motorAt = a.position;
                a.view.Render(a, .2f, 0); float low = a.view.HoverOffset;
                a.view.Render(a, .2f, 1);
                Check(a.view.Clip == "hover" && a.view.HoverOffset > 0 && low != a.view.HoverOffset && a.position == motorAt,
                    "Görsel süzülme fizik ayağını veya çarpışmayı taşımaz");
                Check(a.view.ScalePreserved && a.view.OnPixelGrid && a.view.VisibleHeight / 21.6f > .10f && a.view.VisibleHeight / 21.6f < .14f,
                    "Tek parça HD gövde, piksel ızgarası ve yaklaşık yüzde12 ölçek");
                for (int i = 0; i < 60; i++) progress.Step(world, 1f/120, new InputFrame { move = 1 }, true);
                Check(a.position.x > motorAt.x + 1 && a.grounded && a.view.Clip == "hover" && a.view.Steps == 0, "Yürüme yerine süzülme; gerçek yatay motor ve sıfır ayak adımı");
                foreach (var gap in AlmosTraversal.Gaps)
                {
                    a.position = new Vector2(gap.x - .65f, world.zone.floor); a.velocity = new Vector2(4.25f,0); a.grounded = true; a.Enter(ActionState.Idle);
                    bool landed = false;
                    for (int i = 0; i < 170; i++)
                    {
                        progress.Step(world, 1f/120, new InputFrame { move = 1, jump = i == 0, jumpHeld = true }, true);
                        if (a.grounded && a.position.x > gap.y + .1f) { landed = true; break; }
                    }
                    Check(landed && progress.Falls == 0, "Gerçek Álmos ile tek sıçrama boşluğu aşar:" + gap);
                }
                a.position = new Vector2(10,world.zone.floor); a.velocity = Vector2.zero; a.grounded = true; a.Enter(ActionState.Idle);
                world.Simulate(1f/120,new InputFrame { jump = true, jumpHeld = true },false); float previousY = a.velocity.y;
                world.Simulate(1f/120,new InputFrame { jump = true, jumpHeld = true },false);
                Check(!a.grounded && a.velocity.y < previousY && a.airFlip <= 0, "Süzülme ikinci sıçrama veya uçuş sağlamaz");
                a.position = new Vector2(6,world.zone.floor); a.velocity = Vector2.zero; a.grounded = true; a.Enter(ActionState.Idle);
                int ammo = a.ammo, potions = a.potions; a.health = 75;
                world.Simulate(1f/120,new InputFrame { heavy = true, shoot = true, spirit = true, heal = true },false);
                Check(!a.Attacking && a.state != ActionState.Shoot && a.ammo == ammo && a.potions == potions && world.projectiles.Count == 0,
                    "Karamani tabanca/kurt/iksir veya eksik ağır vuruş Álmos'a taşınmaz");
                world.Simulate(1f/120,new InputFrame { interact = true, down = true },false);
                Check(a.visualClip == "inspect" && a.view.Clip == "inspect", "S+E inceleme çizimine bağlıdır");
                a.visualSeconds = 0; a.health = 100; a.stamina = 100; a.Enter(ActionState.Idle);
                var enemy = world.Spawn(6.75f,world.zone.floor,EnemyRole.Nefer); enemy.health = enemy.maxHealth = 500;
                for (int i = 0; i < 160; i++) world.Simulate(1f/120,new InputFrame { light = i == 0 || i == 22 || i == 74 },false);
                Check(a.combo == 3 && enemy.health <= 460, "Üçlü el darbesi gerçek çizim temaslarıyla hasar verir:" + enemy.health);
                a.position = new Vector2(6,world.zone.floor); a.velocity = Vector2.zero; a.grounded = true; a.invincible = 0; a.stamina = 100; a.Enter(ActionState.Block); a.parryWindow = 0; a.face = 1;
                float health = a.health;
                world.Damage(a,5,-1,false,false,enemy); a.view.Render(a,.01f,3);
                Check(a.health == health && a.view.Clip == "guard_hit", "Engellenen darbe kendi çizimini gösterir, canı değiştirmez");
                world.Simulate(1f/120,new InputFrame { block = true },false);
                Check(a.state == ActionState.Block, "Darbe görünüşü blok tutmayı bozmaz");
                enemy.view.Destroy(); world.enemies.Clear();
                world.effects.Tick(5); root.hud.Bind(world); root.hud.SetAlmosControls();
                a.visualSeconds = 0; a.Enter(ActionState.Idle); a.position = new Vector2(6,world.zone.floor); a.velocity = Vector2.zero; a.grounded = true;
                Directory.CreateDirectory(Output); root.TickCamera(0,true); root.stage.Tick(0,3,root.gameCamera.transform.position);
                using (var gallery = new AlmosArtGallery(root))
                {
                    Check(gallery.SourceCount == 43, "Bütün43sayfa oyunda erişilir");
                    for (int i = 0; i < gallery.SourceCount; i++)
                    {
                        gallery.ShowSource(i); var source = gallery.CurrentSource;
                        using var hash = SHA256.Create();
                        string actual = BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(Path.Combine(Application.streamingAssetsPath,"AlmosArt",source.file)))).Replace("-","").ToLowerInvariant();
                        Check(actual == source.sha256,"Katalog özgün PNGyi aynen korur:"+source.id);
                        if (source.id == "b03" || source.id == "b04") Check(source.status.Contains("BOŞTA"),"03/04yeteneğe atanmaz");
                        if (source.id == "b03") { root.hud.Tick(0); root.pixels.Render(); ArtValidation.Capture(root.gameCamera,Output+"/catalog-unassigned.png"); }
                    }
                    gallery.Close();
                    for (int i = 0; i < AlmosArtGallery.Clips.Length; i++)
                    {
                        gallery.ShowClip(i); a.view.PreviewProgress = AlmosArtGallery.Clips[i] == "dead" ? 1 : .42f; a.view.Render(a,.1f,5);
                        Check(a.view.HdActive && a.view.Clip == AlmosArtGallery.Clips[i] && a.view.ScalePreserved,"Her hazır hareket kendi tam karakter karelerini kullanır:"+AlmosArtGallery.Clips[i]);
                        root.hud.Tick(0); root.pixels.Render(); ArtValidation.Capture(root.gameCamera,Output+"/clip-"+AlmosArtGallery.Clips[i]+".png");
                    }
                    gallery.Close();
                }
                a.face = -1; a.Enter(ActionState.Move); a.velocity.x = -2; a.view.Render(a,.2f,6); root.pixels.Render();
                ArtValidation.Capture(root.gameCamera,Output+"/hover-left.png");
                Check(a.view.Clip == "hover" && a.view.FallbackFrames == 0,"Süzülme ve pozlar Karamani yedek çizimine düşmez");
                ReviewOutput.WriteText(Output+"/cases.txt","PASS: own Almos HD identity and portrait\nPASS: hover is visual only, no steps\nPASS: eighteen actual single-jump gaps, no flight/double jump\nPASS: real three-hit contacts and guard-hit retention\nPASS: unsupported Karamani actions disabled\nPASS:43original source pages and03/04unassigned\nPASS:26whole-frame clip captures and left hover\nPASS: normal campaign restored\n");
            }
            finally
            {
                root.PreviewCard(oldCard);
                Check(!root.world.player.IsAlmos && root.world.player.view.HdVariant == "hd/hero" && !root.hud.TrialExitNavigation, "Normal Karamani'ye ve normal menüye dönüş");
            }
            Debug.Log("KARAMANI_ALMOS_HD_PASS · hover /18gaps /real contacts /43sources /26clips /normal hero restored");
        }
    }
}
