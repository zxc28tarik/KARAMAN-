using System;
using System.IO;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KaramaniReborn.Editor
{
    public static class AlmosChapterTests
    {
        const string Output = "Review/almos-chapter/unity";
        public static void Run()
        {
            ArtValidation.PrepareArt(); ArtValidation.PrepareCharacters();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Almos chapter verification").AddComponent<GameRoot>(); root.Initialize(true);
            Verify(root); Debug.Log("KARAMANI_ALMOS_CHAPTER_SUCCESS");
        }
        static void Check(bool yes, string why) { if (!yes) throw new InvalidOperationException("Álmos bölüm: " + why); }
        static void At(AlmosChapter c, float x, float y = AlmosTraversal.Floor)
        {
            var a = c.game.world.player; a.position = new Vector2(x,y); a.velocity = Vector2.zero; a.grounded = true;
            a.Enter(ActionState.Idle); a.skid = a.jumpBuffer = a.coyote = a.visualSeconds = 0; a.view.ResetContacts();
        }
        public static void Verify(GameRoot root)
        {
            string temp = Path.Combine(Path.GetTempPath(),"karamani-almos-chapter-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp); Directory.CreateDirectory(Output);
            AlmosChapter c = null;
            try
            {
                c = AlmosChapter.Open(root,temp); c.enabled = false;
                Check(c.Active && root.world.player.IsAlmos && root.hud.AlmosChapterMode && !root.hud.TrialExitNavigation,"Gerçek bölüm kendi kimliği ve menüsüyle açılır");
                Check(root.world.enemies.Count == 14 && root.world.enemies.All(e=>e.position.x>144 && !e.boss),"İlk iki alan sessiz;14yağmacı, yedi cep, boss yok");
                foreach(float x in AlmosChapterLayout.Checkpoints)
                {
                    Check(AlmosTraversal.Safe(root.world.zone,new Vector2(x,AlmosTraversal.Floor)),"CP gerçek kalıcı zeminde:"+x);
                    Check(!c.ThreatNearby(x,9),"CP çevresi tehditten ayrı:"+x);
                }
                foreach(var spawn in AlmosChapterLayout.Enemies)
                {
                    Check(AlmosTraversal.Safe(root.world.zone,new Vector2(spawn.x,AlmosTraversal.Floor)),"Düşman güvenli doğar:"+spawn.id);
                    Check(AlmosChapterLayout.Investigations.All(x=>Mathf.Abs(x-spawn.x)>9),"Araştırma güvenli:"+spawn.id);
                }
                var w=root.world; var a=w.player;
                At(c,100.8f); a.health=30; c.Step(1f/120,new InputFrame{interact=true});
                Check(c.Data.checkpoint==1 && a.health==100 && File.Exists(c.Store.Path),"E dinlenmesi ve gerçek disk kaydı");
                At(c,AlmosTraversal.Length-2); c.Step(1f/120,default,false);
                Check(c.Data.investigation==3 && !c.Data.complete,"Tüm genişlik/yükseklik tetikleri sıralı; çıkış kendiliğinden bitmez");
                c.Step(1f/120,new InputFrame{interact=true},false);
                Check(!c.Data.complete && w.notification.Contains("yağmacılar"),"Son yağmacılar yaşarken çıkış kapalı");
                for(int i=0;i<3;i++)
                {
                    c.Load(new AlmosChapterData{checkpoint=i,investigation=Math.Max(0,i-1)});
                    At(c,AlmosChapterLayout.Checkpoints[i+1]); c.Step(1f/120,new InputFrame{interact=true},false);
                    Check(c.Data.checkpoint==i+1,"Üç CP ayrı ayrı etkinleşir:"+(i+1));
                    var snap=c.Store.Read(out _); c.Load(snap);
                    Check(root.world.player.IsAlmos && Mathf.Abs(root.world.player.position.x-AlmosChapterLayout.Checkpoints[i+1])<.001f,"Diskten CP yeniden kurulur");
                    root.world.player.health=0; root.world.player.Enter(ActionState.Dead); root.Respawn();
                    Check(root.world.player.health==100 && root.world.player.IsAlmos && c.Data.checkpoint==i+1,"Ölüm düğmesi Karamani'ye değil Álmos CPsine döner");
                }
                c.Load(new AlmosChapterData()); w=root.world; a=w.player;
                At(c,17); c.Step(1f/120,default,false); a.position.y=AlmosTraversal.Floor-2.7f; a.health=50; a.grounded=false;
                c.Step(1f/120,default,false);
                Check(a.health==25 && a.grounded && Mathf.Abs(a.position.x-17)<.01f && c.Falls==1,"Düşüş25can götürür ve yerel güvenli zemine döner");
                a.position.y=AlmosTraversal.Floor-2.7f; a.grounded=false; c.Step(1f/120,default,false);
                Check(a.Dead,"Düşüşle can tükenirse ölümsüz toparlanma olmaz"); root.Respawn();
                for(int i=0;i<4;i++) { var at=AlmosChapterLayout.Keepsakes[i]; At(c,at.x,at.y); c.Step(1f/120,new InputFrame{interact=true},false); }
                Check(c.Data.keepsakes==15 && c.JournalText().Contains("Hatıralar: 2/2"),"Dört yan eşya isteğe bağlı gerçek etkileşimle alınır");
                c.ToggleJournal(); var pos=root.world.player.position; c.Step(.1f,new InputFrame{move=1});
                Check(c.JournalOpen && root.world.player.position==pos,"Defterde oyun durur"); c.ToggleJournal();
                Capture(c,"journal",true); Capture(c,"checkpoint",false,331.2f);
                CombatAndBounds(c);
                DiskCases(c,temp);
                Traverse(c,false); Traverse(c,true);
                c.ExitToMenu(); Check(root.menu && !root.world.player.IsAlmos && !root.hud.AlmosChapterMode && root.reviewMode,"Normal Karamani menüsü ve kayıt kipi geri gelir");
                File.WriteAllText(Output+"/cases.txt","PASS:14raiders,7encounters,silent first144units\nPASS:3safeCPs,real E rest and isolated disk reload\nPASS:death uses Almos identity and CP\nPASS:25damage fall recovery and fatal fall\nPASS:3ordered mandatory investigations and4optional keepsakes\nPASS:journal pauses simulation\nPASS:actual light contact and raider AI\nPASS:encounter leashes and projectile safety\nPASS:corruption/backup/future-version protection\nPASS:19screen lower and upper routes with actual motor inputs\nPASS:complete/reload/restart/menu return\n");
            }
            finally { if(c!=null && c.Active)c.ExitToMenu(); if(Directory.Exists(temp))Directory.Delete(temp,true); }
        }
        static void CombatAndBounds(AlmosChapter c)
        {
            c.Load(new AlmosChapterData()); var w=c.game.world; var a=w.player; var e=w.enemies.First(x=>x.spawnId=="gate-1");
            At(c,e.position.x-.75f); a.face=1; e.intentTime=99; a.invincible=0;
            float hp=e.health;
            for(int i=0;i<180;i++)c.Step(1f/120,new InputFrame{light=i==0||i==22||i==74},false);
            Check(e.health<hp,"Gerçek Álmos darbe çizimi yağmacıya temas eder");
            // İlk cepte gerçek saldırgan AI, ölümsüz oyuncu ayarı olmadan hasar verebilir.
            c.Load(new AlmosChapterData()); w=c.game.world; a=w.player; At(c,182); a.invincible=0;
            for(int i=0;i<600 && !a.Dead;i++)c.Step(1f/120,default);
            Check(a.health<100,"Gerçek yağmacı AI oyuncuya saldırır"); Capture(c,"encounter",false,183);
            c.Load(new AlmosChapterData()); w=c.game.world; a=w.player;
            foreach(float x in AlmosChapterLayout.Checkpoints)
            {
                At(c,x); a.invincible=0; float start=a.health;
                foreach(var enemy in w.enemies) { w.StartAttack(enemy,EnemyProfile.For(enemy.role).attacks[0].name); }
                for(int i=0;i<240;i++)c.Step(1f/120,default);
                Check(a.health==start && w.enemies.All(z=>z.CanEngage(z.position.x)),"CPde AI ve önceden başlamış saldırı/mermi güvenliği:"+x);
            }
            At(c,295);a.invincible=3;
            var archer=w.enemies.First(x=>x.spawnId=="store-2");w.StartAttack(archer,"arrow");
            for(int i=0;i<100 && !w.projectiles.Any(p=>p.source==archer);i++)c.Step(1f/120,default);
            Check(w.projectiles.Any(p=>p.source==archer),"Sınır deneyi gerçekten atılmış ok üretir");
            At(c,331.2f);a.invincible=0;float safeHealth=a.health;c.Step(1f/120,default);
            Check(!w.projectiles.Any(p=>p.source==archer) && a.health==safeHealth,"Önceden atılmış gerçek ok güvenli CPye oyuncuyu izlemez");
            c.FitViewport(1280,720);var viewport=c.game.gameCamera.rect;
            Check(Mathf.Abs((viewport.width*1280)/(viewport.height*720)-GameView.Aspect)<.001f,"Bölüm penceresi4:3alanını korur");
            c.FitViewport(1440,1080);
            // Öldürülen yerleşim gerçek hasar/ölüm olayıyla kalıcı olur.
            e=w.enemies.First(); w.Damage(e,1000,1,true,true,a); c.Step(1f/120,default,false); c.Continue();
            Check(c.Data.killed.Contains(e.spawnId) && !c.game.world.enemies.Any(x=>x.spawnId==e.spawnId),"Yağmacı ölümü disk ve yeniden doğuşta korunur");
        }
        static void DiskCases(AlmosChapter c,string temp)
        {
            var store=new AlmosChapterSave(Path.Combine(temp,"disk-cases"));
            store.Write(new AlmosChapterData{checkpoint=1}); store.Write(new AlmosChapterData{checkpoint=2,investigation=1,keepsakes=4});
            File.WriteAllText(store.Path,"broken"); var data=store.Read(out var notice);
            Check(data.checkpoint==1 && notice.Contains("yedek"),"Bozuk ana sağlam yedekten okunur");
            string backup=File.ReadAllText(store.BackupPath); store.Write(data); Check(File.ReadAllText(store.BackupPath)==backup,"Bozuk ana sağlam yedeği ezmez");
            File.WriteAllText(store.Path,"{\"version\":9}"); bool rejected=false;
            try {store.Read(out _);}catch(SaveVersionException){rejected=true;} Check(rejected,"İleri sürüm okumada korunur");
            rejected=false;try{store.Write(data);}catch(SaveVersionException){rejected=true;}Check(rejected && File.ReadAllText(store.Path).Contains("9"),"İleri sürüm yazımda korunur");
            File.WriteAllText(store.Path,"broken");File.WriteAllText(store.BackupPath,"{\"version\":9}");
            rejected=false;try{store.Write(data);}catch(SaveVersionException){rejected=true;}Check(rejected,"İleri sürüm yedek de korunur");
            foreach(string bad in new[]{"{}","{\"version\":1}","[]","null"}) {rejected=false;try{AlmosChapterSave.Parse(bad);}catch(FormatException){rejected=true;}Check(rejected,"Eksik kayıt reddedilir:"+bad);}
        }
        static void Traverse(AlmosChapter c,bool upper)
        {
            // Ulaşım/görev rotası: savaş ayrı gerçek temas ve AI vakalarında sınandı.
            c.Load(new AlmosChapterData{killed=AlmosChapterLayout.Enemies.Select(x=>x.id).ToArray()});
            var a=c.game.world.player;
            var launches=(upper?new[]{11.35f,21.25f,36.2f,45.35f,51.85f,57.4f,73.35f}:new[]{11.35f,21.25f,36.2f,49.35f,73.35f})
                .Concat(new[]{95.25f,107.35f,112.25f,119.25f,130.2f})
                .Concat(upper?new[]{139.35f,145.85f,151.4f}:new[]{147.35f})
                .Concat(new[]{175.25f,189.35f,203.25f,212.35f,239.25f,250.35f,266.2f})
                .Concat(upper?new[]{275.35f,282.35f}:new[]{279.35f})
                .Concat(new[]{291.25f,301.35f,307.2f})
                .Concat(upper?new[]{316.35f,324.35f,329.9f,341.85f}:new[]{321.35f})
                .Concat(new[]{351.25f,360.35f,372.25f,384.35f,407.2f})
                .Concat(upper?new[]{416.35f,424.35f,429.9f}:new[]{421.35f})
                .Concat(new[]{449.25f,458.35f,473.25f,483.35f,493.25f,505.35f,522.25f,532.35f}).ToArray();
            int next=0,visited=0; var cp=new bool[4];
            int initialFalls=c.Falls;
            for(int i=0;i<23000 && a.position.x<544;i++)
            {
                bool jump=next<launches.Length && a.position.x>=launches[next] && a.grounded;if(jump)next++;
                bool interact=false;
                for(int j=1;j<4;j++) if(!cp[j] && Mathf.Abs(a.position.x-AlmosChapterLayout.Checkpoints[j])<.15f && a.grounded){cp[j]=true;interact=true;}
                c.Step(1f/120,new InputFrame{move=1,jump=jump,jumpHeld=true,up=true,interact=interact},false);
                if(c.Data.investigation>visited){visited=c.Data.investigation;Capture(c,"route-"+(upper?"upper":"lower")+"-I"+visited);}
            }
            Check(a.position.x>=544 && c.Data.investigation==3 && c.Falls==initialFalls && next==launches.Length,"19ekran motor rotası tamamlandı;upper="+upper+" x="+a.position.x+" jumps="+next+" falls="+c.Falls);
            // Üst rota CP2nin üstünden geçebilir; CP1 ve CP3 her rotanın ana yolunda kalır.
            Check(cp[1] && cp[3] && (upper||cp[2]),"Ana yol CPleri ulaşılabilir");
            c.Step(1f/120,new InputFrame{interact=true},false); Check(c.Data.complete && c.game.journeyComplete,"Gerçek E bölüm sonu");Capture(c,"complete");
            c.Continue(); Check(c.Data.complete && c.game.journeyComplete && c.game.world.player.IsAlmos,"Bitmiş kayıt yeniden final tetiklemeden sonuç gösterir");
            c.Restart();Check(!c.Data.complete && c.Data.investigation==0 && c.game.world.enemies.Count==14,"Açık yeniden başlat düğmesi kendi ilerlemesini sıfırlar");
            Debug.Log("ALMOS_CHAPTER_ROUTE_PASS upper="+upper+" jumps="+next+" falls=0");
        }
        static void Capture(AlmosChapter c,string name,bool journal=false,float x=float.NaN)
        {
            if(!float.IsNaN(x))At(c,x);
            c.Refresh(); var root=c.game; root.TickCamera(0,true); root.stage.Tick(0,root.world.clock,root.gameCamera.transform.position);
            root.world.player.view.Render(root.world.player,0,root.world.clock);
            if(journal)c.ToggleJournal();root.hud.Tick(.1f);root.hud.Follow(root.gameCamera);root.pixels.Render();ArtValidation.Capture(root.gameCamera,Output+"/"+name+".png");if(journal)c.ToggleJournal();
        }
    }
}
