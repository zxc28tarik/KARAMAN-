using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KaramaniReborn.Editor
{
    public static class KurtbasHdTests
    {
        [MenuItem("Karamani/Animation/Verify Kurtbas HD")]
        public static void Run()
        {
            BuildTools.Configure();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Kurtbas verification").AddComponent<GameRoot>();
            root.Initialize(true); root.menu = false; root.hud.SetMenu(false); Verify(root);
        }
        static void Assert(bool ok, string message) => ArtValidation.Assert(ok, message);
        static void Pose(Actor a, float t) { a.stateTime = t; a.view.Render(a, .001f, t); }
        public static void Verify(GameRoot root)
        {
            root.LoadZone(2, true); var w = root.world;
            var a = w.Spawn(6.4f, w.zone.floor, EnemyRole.Kurtbas);
            a.grounded = true; a.Enter(ActionState.Idle); Pose(a, 0);
            Assert(a.view.HasHd && a.view.HdActive && a.view.HdVariant == "hd/kurtbas" && a.view.Clip == "idle", "Kurtbas atlas missing");
            foreach (var role in new[] { EnemyRole.Captain, EnemyRole.Arslan, EnemyRole.KorDemir, EnemyRole.KaraMurad })
                Assert(w.Spawn(58, w.zone.floor, role).view.HdVariant != "hd/kurtbas", "Kurtbas art leaked");
            foreach (int phase in new[] { 1, 2 })
            {
                a.phase = phase;
                foreach (float speed in new[] { 2.6f, 3.6f })
                {
                    a.Enter(ActionState.Move); a.grounded = true; a.velocity = new Vector2(speed, 0); a.view.ResetContacts();
                    var seen = new HashSet<int>();
                    for (int i = 0; i < 180; i++)
                    {
                        a.position.x += speed / 120; a.view.Render(a, 1f / 120, i / 120f);
                        Assert(a.view.HdActive && a.view.Clip == (speed > 3 ? "run" : "walk") && a.view.ScalePreserved, "Locomotion mismatch");
                        seen.Add(a.view.Frame);
                    }
                    Assert(seen.Count == 8, "Missing locomotion poses");
                }
                Assert(w.StartAttack(a, "storm"), "Storm missing"); Pose(a, 0); int first = a.view.Frame;
                int[] frames = { 1, 2, 3, 5 };
                for (int i = 0; i < 4; i++)
                {
                    Pose(a, a.attack.windup + i * a.attack.hitGap + .001f);
                    Assert(a.view.HdActive && a.view.Clip == "storm" && a.view.Frame == first + frames[i], "Storm contact mismatch");
                }
                Assert(w.StartAttack(a, "leapover"), "Leapover missing"); Pose(a, .3f);
                Assert(a.view.HdActive && a.view.Clip == "leapover", "Leapover art missing");
                Assert(w.StartAttack(a, "leapslam"), "Leapslam missing"); Pose(a, 0);
                Assert(a.view.HdActive && a.view.Clip == "slam_ready", "Slam prep missing");
                a.attackConnected = true; a.strike = -1; a.grounded = false; Pose(a, .45f);
                Assert(a.view.Clip == "leapslam", "Slam flight missing"); int flying = a.view.Frame;
                a.grounded = true; a.strike = 0; Pose(a, 1.2f);
                Assert(a.view.HdActive && a.view.Frame == flying + 3, "Slam landing mismatch");
                Assert(w.StartAttack(a, "howl"), "Howl missing"); Pose(a, 1.001f);
                Assert(a.view.HdActive && a.view.Clip == "howl", "Howl art missing");
                a.Enter(ActionState.Hurt, .5f); Pose(a, .2f);
                Assert(a.view.HdActive && a.view.Clip == "hurt", "Hurt art missing");
            }
            a.Enter(ActionState.Dead); Pose(a, .75f);
            Assert(a.view.HdActive && a.view.Clip == "dead", "Death art missing");
            Debug.Log("KARAMANI_KURTBAS_HD_PASS · locomotion, four storm contacts, leap, slam, howl, death");
        }
    }
}
