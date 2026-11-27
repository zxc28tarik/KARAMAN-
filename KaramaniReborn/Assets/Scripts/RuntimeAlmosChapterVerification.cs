using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace KaramaniReborn
{
    // İki ayrı Windows sürecinde kapat/aç kaydını sınar. Yalnız açık denetim bayrağıyla başlar.
    public sealed class RuntimeAlmosChapterVerification : MonoBehaviour
    {
        public GameRoot game;
        string output, phase;
        int frame;
        AlmosChapter chapter;
        void Start()
        {
            var args=Environment.GetCommandLineArgs(); int n=Array.IndexOf(args,"--karamani-output");
            if(n<0 || n+1>=args.Length)throw new InvalidOperationException("İzole çıktı dizini zorunlu.");
            output=Path.GetFullPath(args[n+1]); Directory.CreateDirectory(output);
            n=Array.IndexOf(args,"--karamani-phase"); phase=n>=0 && n+1<args.Length?args[n+1]:"write";
        }
        static void Check(bool yes,string why){if(!yes)throw new InvalidOperationException("Native Álmos bölüm: "+why);}
        void At(float x,float y=AlmosTraversal.Floor)
        {
            var a=game.world.player;a.position=new Vector2(x,y);a.velocity=Vector2.zero;a.grounded=true;a.Enter(ActionState.Idle);
            a.visualSeconds=a.skid=a.jumpBuffer=0;a.view.ResetContacts();
        }
        void Update()
        {
            try
            {
                frame++;if(frame==1)
                {
                    chapter=AlmosChapter.Open(game,Path.Combine(output,"isolated-save"));chapter.enabled=false;
                    Check(game.world.player.IsAlmos && game.hud.AlmosChapterMode && !game.hud.TrialExitNavigation,"Kendi oyuncusu ve gerçek bölüm menüsü");
                    foreach(var size in new[]{new Vector2Int(1280,720),new Vector2Int(1024,768),new Vector2Int(720,1080)})
                    {
                        chapter.FitViewport(size.x,size.y);var r=game.gameCamera.rect;
                        Check(Mathf.Abs((r.width*size.x)/(r.height*size.y)-GameView.Aspect)<.001f,"Bölümde yeniden boyutlandırma4:3korur");
                    }
                    chapter.FitViewport(1440,1080);
                    if(phase=="write")
                    {
                        Check(chapter.Data.checkpoint==0,"Yazım koşusu yeni izole kayıtla başlar");
                        At(100.8f);chapter.Step(1f/120,new InputFrame{interact=true},false);
                        At(221);chapter.Step(1f/120,default,false);
                        At(246);chapter.Step(1f/120,new InputFrame{interact=true},false);
                        At(182.25f);game.world.player.face=1;
                        var target=game.world.enemies.First(e=>e.spawnId=="gate-1");float hp=target.health;
                        for(int i=0;i<1500 && !target.Dead;i++)
                        {
                            float dx=target.position.x-game.world.player.position.x;
                            chapter.Step(1f/120,new InputFrame{move=Mathf.Abs(dx)>.6f || dx*game.world.player.face<0?Mathf.Sign(dx):0,light=i%30==0 && Mathf.Abs(dx)<1.6f},false);
                        }
                        Check(target.health<hp && target.Dead,"Gerçek el darbesiyle yağmacı yenilir ve kaydolur");
                        Capture("combat.png");
                        At(331.2f);chapter.Step(1f/120,new InputFrame{interact=true},false);
                        Check(chapter.Data.checkpoint==2 && chapter.Data.investigation==1 && chapter.Data.keepsakes==1 && chapter.Data.killed.Contains("gate-1") && chapter.SaveNotice==null,"CP/görev/eşya/ölüm gerçek diske yazıldı");
                        Capture("checkpoint.png");
                    }
                    else
                    {
                        Check(chapter.Data.checkpoint==2 && chapter.Data.investigation==1 && chapter.Data.keepsakes==1 && chapter.Data.killed.Contains("gate-1"),"Yeni Windows süreci önceki kaydı okur");
                        Check(Mathf.Abs(game.world.player.position.x-331.2f)<.001f && !game.world.enemies.Any(e=>e.spawnId=="gate-1"),"Doğru CP ve ölü yağmacı");
                        game.world.player.health=0;game.world.player.Enter(ActionState.Dead);game.Respawn();
                        Check(game.world.player.IsAlmos && game.world.player.health==100 && Mathf.Abs(game.world.player.position.x-331.2f)<.001f,"Ölümden kendi CPsine döner");
                        chapter.ToggleJournal();Capture("journal.png");chapter.ToggleJournal();
                        At(516);chapter.Step(1f/120,default,false);
                        foreach(var enemy in game.world.enemies.Where(e=>e.spawnId.StartsWith("exit-",StringComparison.Ordinal)))game.world.Damage(enemy,1000,1,true,true,game.world.player);
                        At(544);chapter.Step(1f/120,new InputFrame{interact=true},false);
                        Check(chapter.Data.complete && game.journeyComplete && chapter.SaveNotice==null,"Araştırmalar ve son cep sonrası çıkış kaydolur");Capture("complete.png");
                        chapter.Continue();Check(chapter.Data.complete && game.journeyComplete,"Bitmiş kayıt sonucu korur");
                        chapter.ExitToMenu();Check(game.menu && !game.world.player.IsAlmos && !game.hud.AlmosChapterMode,"Normal Karamani menüsüne döner");
                    }
                }
                if(frame==2 && phase=="read")Capture("menu.png");
                if(frame==3)
                {
                    File.WriteAllText(Path.Combine(output,"verification-"+phase+".txt"),phase=="write"?
                        "PASS:Native chapter identity\nPASS:real melee raider kill\nPASS:CP2/investigation/keepsake/kill disk write\n":
                        "PASS:second process reloads CP2 and progress\nPASS:death respawns Almos at CP\nPASS:journal rendered\nPASS:completion persists\nPASS:normal Karamani menu restored\n");
                    Debug.Log("KARAMANI_ALMOS_CHAPTER_PLAYER_SUCCESS "+phase);Application.Quit(0);
                }
            }
            catch(Exception e){Debug.LogException(e);Application.Quit(1);enabled=false;}
        }
        void Capture(string name)
        {
            chapter.Refresh();game.TickCamera(0,true);game.stage.Tick(0,game.world.clock,game.gameCamera.transform.position);
            game.world.player.view.Render(game.world.player,0,game.world.clock);game.hud.Tick(.1f);game.hud.Follow(game.gameCamera);game.pixels.Render();
            var rt=new RenderTexture(1440,1080,24,RenderTextureFormat.ARGB32);var previous=game.gameCamera.targetTexture;var active=RenderTexture.active;
            game.gameCamera.targetTexture=rt;game.gameCamera.Render();RenderTexture.active=rt;var tex=new Texture2D(1440,1080,TextureFormat.RGB24,false);
            tex.ReadPixels(new Rect(0,0,1440,1080),0,0);tex.Apply();File.WriteAllBytes(Path.Combine(output,name),tex.EncodeToPNG());
            game.gameCamera.targetTexture=previous;RenderTexture.active=active;Destroy(tex);rt.Release();Destroy(rt);
        }
    }
}
