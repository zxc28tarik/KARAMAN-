using System;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.UI;

namespace KaramaniReborn
{
    // Yalnız açık denetim komutunda çalışır; normal açılışta eklenmez, kayıt yazmaz.
    public sealed class RuntimeAlmosVerification : MonoBehaviour
    {
        public GameRoot game;
        string output;
        int frame;
        AlmosTraversalProgress progress;
        AlmosArtGallery gallery;
        void Start()
        {
            var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args,"--karamani-output");
            output = i >= 0 && i + 1 < args.Length ? Path.GetFullPath(args[i+1]) : Path.GetFullPath("Review/characters/almos-hd/native");
            Directory.CreateDirectory(output);
        }
        static void Check(bool value, string why) { if (!value) throw new InvalidOperationException("Native Álmos: "+why); }
        void Update()
        {
            try
            {
                frame++;
                if (frame == 1)
                {
                    progress = AlmosEnvironmentTrial.Apply(game,true); gallery = new AlmosArtGallery(game);
                    Check(game.reviewMode && game.world.player.IsAlmos && game.world.player.view.HdVariant == "hd/almos","Kendi HD oyuncusu açılır");
                    for (int j=0;j<gallery.SourceCount;j++)
                    {
                        var source = gallery.SourceAt(j); using var sha = SHA256.Create();
                        string hash = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(Path.Combine(Application.streamingAssetsPath,"AlmosArt",source.file)))).Replace("-","").ToLowerInvariant();
                        Check(hash==source.sha256,"43kaynak Build içinde eksiksiz:"+source.id);
                        if (source.id=="b03" || source.id=="b04") Check(source.status.Contains("BOŞTA"),"Boşta kaynak atanmaz");
                    }
                }
                if (frame == 2)
                {
                    var a=game.world.player; float start=a.position.x;
                    for(int j=0;j<80;j++) progress.Step(game.world,1f/120,new InputFrame {move=1},true);
                    Check(a.position.x>start+2 && a.grounded && a.view.Clip=="hover" && a.view.HoverOffset>0 && a.view.Steps==0,"Gerçek Windows süzülmesi");
                    Capture("hover.png");
                }
                if (frame == 3)
                {
                    var a=game.world.player; var gap=AlmosTraversal.Gaps[0]; a.position=new Vector2(gap.x-.65f,game.world.zone.floor); a.velocity=new Vector2(4.25f,0); a.grounded=true; a.Enter(ActionState.Idle);
                    bool landed=false;
                    for(int j=0;j<170;j++)
                    { progress.Step(game.world,1f/120,new InputFrame {move=1,jump=j==0,jumpHeld=true},true); if(a.grounded && a.position.x>gap.y+.1f){landed=true;break;} }
                    Check(landed && progress.Falls==0,"Süzülme çukuru uçuşla atlatmaz, gerçek tek sıçrama çalışır");
                }
                if (frame == 4)
                {
                    var a=game.world.player; a.position=new Vector2(6,game.world.zone.floor);a.velocity=Vector2.zero;a.grounded=true;a.Enter(ActionState.Idle);a.visualSeconds=0;a.stamina=100;
                    var target=game.world.Spawn(6.75f,game.world.zone.floor,EnemyRole.Nefer);target.health=target.maxHealth=500;
                    for(int j=0;j<160;j++)game.world.Simulate(1f/120,new InputFrame {light=j==0||j==22||j==74},false);
                    Check(a.combo==3 && target.health<=460,"Windows üçlü darbe gerçekten temas eder");
                    target.view.Destroy();game.world.enemies.Clear();game.world.effects.Tick(5);game.hud.Bind(game.world);game.hud.SetAlmosControls();
                }
                if(frame==5){gallery.ShowSource(31);Capture("catalog.png");gallery.Close();}
                if(frame==6)
                {
                    gallery.ShowClip(Array.IndexOf(AlmosArtGallery.Clips,"light2"));game.world.player.view.PreviewProgress=.45f;game.world.player.view.Render(game.world.player,0,3);Capture("attack.png");gallery.Close();
                    gallery.Dispose();gallery=null;game.PreviewCard(0);
                    Check(!game.world.player.IsAlmos && game.world.player.view.HdVariant=="hd/hero" && !game.hud.TrialExitNavigation,"Normal Karamani ve menü korunur");
                    ReviewOutput.WriteText(Path.Combine(output,"verification.txt"),"PASS: Native Almos identity and hover\nPASS: actual single jump across gap\nPASS: actual three-hit melee contact\nPASS:43byte-identical source sheets in build\nPASS:03/04unassigned\nPASS: source and pose gallery rendering\nPASS: normal Karamani restored\n");
                    Debug.Log("KARAMANI_ALMOS_PLAYER_SUCCESS");enabled=false;Application.Quit(0);
                }
            }
            catch(Exception e){Debug.LogException(e);enabled=false;Application.Quit(1);}
        }
        void Capture(string name)
        {
            game.TickCamera(0,true);game.stage.Tick(0,game.world.clock,game.gameCamera.transform.position);game.hud.Tick(0);game.hud.Follow(game.gameCamera);
            var camera=game.gameCamera;var previous=camera.targetTexture;var rect=camera.rect;var margin=game.marginCamera.targetTexture;var active=RenderTexture.active;
            var target=new RenderTexture(GameView.RenderWidth,GameView.RenderHeight,24,RenderTextureFormat.ARGB32);target.Create();
            var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try
            {
                game.marginCamera.targetTexture=target;game.marginCamera.Render();camera.targetTexture=target;camera.rect=new Rect(0,0,1,1);
                Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();
                ReviewOutput.WriteBytes(Path.Combine(output,name),image.EncodeToPNG());
            }
            finally{camera.targetTexture=previous;camera.rect=rect;game.marginCamera.targetTexture=margin;RenderTexture.active=active;Destroy(image);Destroy(target);}
        }
    }
}
