using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace KaramaniReborn.Editor
{
    // Neferin kendi HD sayfası başka rollere sızmaz; temas pozları gerçek saldırı zamanında seçilir.
    static class NeferHdTests
    {
        public static void Verify(GameRoot root)
        {
            root.LoadZone(0, true); var w = root.world;
            foreach (var a in w.enemies) { a.position.x = 58; a.view.Render(a, 0, 0); }
            var e = w.Spawn(6.4f, w.zone.floor, EnemyRole.Nefer); e.face = -1; e.intentTime = 99;
            var view = e.view;
            Assert(view.HasHd && view.HdActive && view.HdVariant == "hd/nefer", "Nefer did not load its own HD sheet");
            Assert(view.VisibleHeight / e.size > 2.25f && view.VisibleHeight / e.size < 2.8f, "Nefer HD idle height " + view.VisibleHeight);
            foreach (var role in new[] { EnemyRole.Halberdier, EnemyRole.Bicakci, EnemyRole.Arslan })
                Assert(w.Spawn(58, w.zone.floor, role).view.HdVariant != "hd/nefer", role + " borrowed Nefer art");

            w.StartAttack(e, "combo"); Pose(e, 0); int start = view.Frame;
            Pose(e, .34f); Assert(view.Frame < start + 2, "Nefer shows contact before first hit");
            Pose(e, .351f); Assert(view.Frame == start + 2 && view.Clip == "combo", "First contact pose at .35 seconds");
            Capture(root, e, "combo-hit-1");
            Pose(e, .79f); Assert(view.Frame == start + 4, "Second anticipation before .8 seconds");
            Pose(e, .801f); Assert(view.Frame == start + 5, "Second contact pose at .8 seconds");
            Capture(root, e, "combo-hit-2");
            Pose(e, .921f); Assert(view.Frame == start + 6, "Combo follow-through after second contact");

            w.StartAttack(e, "lunge"); Pose(e, 0); start = view.Frame;
            Pose(e, .299f); Assert(view.Frame == start, "Lunge thrust before windup ends");
            Pose(e, .301f); Assert(view.Frame == start + 1 && view.Clip == "lunge", "Lunge thrust after .3 seconds");
            Capture(root, e, "lunge-hit");
            Pose(e, .501f); Assert(view.Frame == start + 4, "Lunge recovery after active window");

            e.Enter(ActionState.Move); e.velocity = new Vector2(1.35f, 0); e.face = 1; e.grounded = true; view.ResetContacts();
            var seen = new HashSet<int>();
            int firstWalkFrame = -1;
            for (int i = 0; i < 120; i++)
            {
                e.position.x += 1.35f / 120; view.Render(e, 1f / 120, i / 120f);
                if (firstWalkFrame < 0) firstWalkFrame = view.Frame;
                if (seen.Add(view.Frame)) Capture(root, e, "walk-frame-" + (view.Frame - firstWalkFrame).ToString("00"));
                Assert(view.HdActive && view.Clip == "walk" && view.ScalePreserved, "Nefer walk changed sheet or scale");
            }
            Assert(seen.Count == 8, "Walk did not visit every drawn pose: " + seen.Count);
            e.face = -1; e.velocity = new Vector2(-1.35f, 0); e.position.x -= 1.35f / 120;
            view.Render(e, 1f / 120, 1); Capture(root, e, "walk-facing-left");
            Assert(view.HdActive && view.Clip == "walk" && view.ScalePreserved, "Nefer reversed walk lost HD identity");
            foreach (var state in new[] { ActionState.Idle, ActionState.Hurt, ActionState.Dead, ActionState.Jump, ActionState.Fall })
            {
                e.Enter(state, .75f); e.grounded = state is not (ActionState.Jump or ActionState.Fall);
                Pose(e, .5f); Assert(view.HdActive && view.ScalePreserved, "Nefer lost HD identity in " + state);
            }
            root.gameCamera.orthographicSize = GameView.OrthographicSize; root.photoMode = false;
            Debug.Log("KARAMANI_NEFER_HD_PASS · own role sheet, 34 whole frames, contact .35/.80, lunge .30, walk all 8 poses, no identity fallback");
        }

        static void Assert(bool ok, string message) => ArtValidation.Assert(ok, message);
        static void Pose(Actor a, float time) { a.stateTime = time; a.view.Render(a, .001f, time); }
        static void Capture(GameRoot root, Actor e, string name)
        {
            Directory.CreateDirectory("Review/characters/nefer-hd");
            root.world.player.Enter(ActionState.Idle); root.world.player.position = new Vector2(4.5f, root.world.zone.floor);
            root.world.player.view.Render(root.world.player, 0, 0);
            root.gameCamera.transform.position = new Vector3(5.5f, root.world.zone.floor + 1.7f, -10);
            root.gameCamera.orthographicSize = 3; root.photoMode = true;
            root.stage.Tick(0, 1, root.gameCamera.transform.position); root.hud.Tick(.1f); root.hud.Follow(root.gameCamera);
            ArtValidation.Capture(root.gameCamera, "Review/characters/nefer-hd/" + name + ".png", 960, 720);
        }
    }
}
