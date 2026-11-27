using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace KaramaniReborn.Editor
{
    // Görsel kimlik, gerçek saldırı sınırları ve tam kare kaynaklarının Unity seçicisine bağlanması.
    static class SpearmanHdTests
    {
        public static void Verify(GameRoot root)
        {
            root.LoadZone(0, true); var w = root.world;
            foreach (var a in w.enemies) { a.position.x = 58; a.view.Render(a, 0, 0); }
            var e = w.Spawn(6.4f, w.zone.floor, EnemyRole.Spearman); e.face = 1; e.intentTime = 99;
            var view = e.view;
            Assert(view.HasHd && view.HdActive && view.HdVariant == "hd/spearman", "Mızrakçı kendi HD sayfasını yüklemedi");
            Assert(view.VisibleHeight > 2.25f && view.VisibleHeight < 2.8f, "Mızrakçı bekleme boyu " + view.VisibleHeight);
            foreach (var role in new[] { EnemyRole.Nefer, EnemyRole.Halberdier, EnemyRole.GoblinKalkanli, EnemyRole.Arslan })
                Assert(w.Spawn(58, w.zone.floor, role).view.HdVariant != "hd/spearman", role + " mızrakçı çizimini aldı");
            e.Enter(ActionState.Idle); Pose(e, 0); Capture(root, e, "idle");

            w.StartAttack(e, "thrust"); Pose(e, 0); int start = view.Frame;
            Pose(e, .399f); Assert(view.Frame == start + 1, "Mızrak .40 saniyeden önce temas gösterdi");
            Pose(e, .401f); Assert(view.Clip == "thrust" && view.Frame == start + 2, "Mızrak .40 temas pozu");
            Capture(root, e, "thrust-hit");
            Assert(view.BladeTip.x > e.position.x + 2.3f && view.BladeTip.y > e.position.y + 1.2f, "Mızrak ucu tam uzanma çizimiyle eşleşmiyor");
            Pose(e, .551f); Assert(view.Frame == start + 3, "Mızrak takip pozu etkin pencereyi izlemiyor");
            Pose(e, .851f); Assert(view.Frame == start + 5, "Mızrak toparlanması temel duruşa dönmüyor");

            w.StartAttack(e, "bash"); Pose(e, 0); start = view.Frame;
            Pose(e, .249f); Assert(view.Frame == start + 1, "Kalkan .25 saniyeden önce temas gösterdi");
            Pose(e, .251f); Assert(view.Clip == "bash" && view.Frame == start + 2, "Kalkan .25 temas pozu");
            Capture(root, e, "bash-hit");
            Pose(e, .371f); Assert(view.Frame == start + 3, "Kalkan toparlanması .37 saniyede başlamıyor");
            Pose(e, .551f); Assert(view.Frame == start + 4, "Kalkan son toparlanma pozu");

            e.Enter(ActionState.Block, .2f); Pose(e, 0); start = view.Frame; Capture(root, e, "block-raised");
            Pose(e, .101f); Assert(view.Clip == "block" && view.Frame == start + 1, "Kalkan alçak savunma pozu seçilmedi");
            Capture(root, e, "block-braced");
            e.Enter(ActionState.Hurt, .9f); Pose(e, 0); start = view.Frame;
            Pose(e, .4f); Assert(view.HdActive && view.Frame == start + 1, "Hasar alma güçlü tepki pozu");
            Capture(root, e, "hurt");
            Pose(e, .8f); Assert(view.Frame == start + 2, "Hasar alma dengeye dönüş pozu");

            e.Enter(ActionState.Move); e.velocity = new Vector2(1.1f, 0); e.grounded = true; view.ResetContacts();
            var seen = new HashSet<int>(); int first = -1;
            for (int i = 0; i < 132; i++)
            {
                e.position.x += 1.1f / 120; view.Render(e, 1f / 120, i / 120f);
                if (first < 0) first = view.Frame;
                if (seen.Add(view.Frame)) Capture(root, e, "walk-frame-" + (view.Frame-first).ToString("00"));
                Assert(view.HdActive && view.Clip == "walk" && view.ScalePreserved, "Yürüme HD kimliğini/ölçeğini kaybetti");
            }
            Assert(seen.Count == 8, "Sekiz onaylı yürüme pozu seçilmedi: " + seen.Count);
            e.face = -1; e.velocity.x = -1.1f; e.position.x -= 1.1f/120;
            view.Render(e, 1f/120, 1.1f); Capture(root, e, "walk-facing-left");
            Assert(view.HdActive && view.ScalePreserved, "Ters yürüyüşte ölçek değişti");

            e.face = 1; e.Enter(ActionState.Dead); Pose(e, 0); start=view.Frame;
            Pose(e, .751f); Assert(view.Clip == "dead" && view.Frame == start + 4, "Ölüm .75 saniyede ceset pozuna ulaşmadı");
            Capture(root, e, "dead-final");
            Pose(e, 2f); Assert(view.Frame == start + 4 && view.HdActive, "Ceset son karede kalmadı");
            e.Enter(ActionState.Idle); Pose(e, 0); Capture(root, e, "game-scale", true);
            foreach (var state in new[] { ActionState.Jump, ActionState.Fall })
            {
                e.Enter(state, .75f); e.grounded=false; Pose(e,.5f);
                Assert(view.HdActive && view.ScalePreserved, "Mızrakçı havada kimliğini kaybetti: " + state);
            }
            root.LoadZone(1,true);
            var graded=root.world.Spawn(58,root.world.zone.floor,EnemyRole.Spearman);
            Assert(graded.view.HdActive && graded.view.HdVariant=="hd/spearman", "Bölge rengi kendi rol sayfasını kaybetti");
            root.gameCamera.orthographicSize=GameView.OrthographicSize; root.photoMode=false;
            Debug.Log("KARAMANI_SPEARMAN_HD_PASS · own role sheet, 33 entries, thrust .40/.55, bash .25/.37, 8 approved walk poses, block/hurt/dead, left facing, zone identity");
        }

        static void Assert(bool ok,string message)=>ArtValidation.Assert(ok,message);
        static void Pose(Actor a,float time) { a.stateTime=time; a.view.Render(a,.001f,time); }
        static void Capture(GameRoot root,Actor e,string name,bool gameScale=false)
        {
            Directory.CreateDirectory("Review/characters/spearman-hd");
            var p=root.world.player; p.Enter(ActionState.Idle); p.position=new Vector2(e.position.x-2.7f,root.world.zone.floor);
            p.view.Render(p,0,0);
            root.gameCamera.transform.position=new Vector3(e.position.x-.4f,root.world.zone.floor+(gameScale?4f:1.7f),-10);
            root.gameCamera.orthographicSize=gameScale?GameView.OrthographicSize:3;
            root.photoMode=true;root.stage.Tick(0,1,root.gameCamera.transform.position);root.hud.Tick(.1f);root.hud.Follow(root.gameCamera);
            ArtValidation.Capture(root.gameCamera,"Review/characters/spearman-hd/"+name+".png",gameScale?1440:960,gameScale?1080:720);
        }
    }
}
