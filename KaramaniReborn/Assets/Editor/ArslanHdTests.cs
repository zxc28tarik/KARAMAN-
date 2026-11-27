using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KaramaniReborn.Editor
{
    public static class ArslanHdTests
    {
        [MenuItem("Karamani/Animation/Verify Arslan HD")]
        public static void Run()
        {
            BuildTools.Configure();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Arslan verification").AddComponent<GameRoot>();
            root.Initialize(true); root.menu = false; root.hud.SetMenu(false);
            Verify(root);
        }
        static void Assert(bool ok, string message) => ArtValidation.Assert(ok, message);
        static void Pose(Actor a, float t) { a.stateTime = t; a.view.Render(a, .001f, t); }
        public static void Verify(GameRoot root)
        {
            root.LoadZone(0, true); var w = root.world;
            var a = w.Spawn(6.4f, w.zone.floor, EnemyRole.Arslan);
            a.grounded = true; a.phase = 1; a.Enter(ActionState.Idle); Pose(a, 0);
            Assert(a.view.HasHd && a.view.HdActive && a.view.HdVariant == "hd/arslan" && a.view.Clip == "idle", "Arslan must use his own idle atlas");
            foreach (var role in new[] { EnemyRole.Captain, EnemyRole.KorDemir, EnemyRole.KaraMurad })
                Assert(w.Spawn(58, w.zone.floor, role).view.HdVariant != "hd/arslan", "Arslan art leaked to " + role);
            foreach (int phase in new[] { 1, 2 })
            {
                a.phase = phase; a.Enter(ActionState.Move); a.velocity = new Vector2(1.4f, 0); a.view.ResetContacts();
                var seen = new HashSet<int>();
                for (int i = 0; i < 180; i++)
                {
                    a.position.x += 1.4f / 120; a.view.Render(a, 1f / 120, i / 120f);
                    Assert(a.view.HdActive && a.view.Clip == (phase == 1 ? "walk" : "walk_burn") && a.view.ScalePreserved, "Phase walking art mismatch");
                    seen.Add(a.view.Frame);
                }
                Assert(seen.Count == 8, "Missing walk poses in phase " + phase);
                a.Enter(ActionState.Hurt, .5f); Pose(a, .2f);
                Assert(a.view.HdActive && a.view.Clip == (phase == 1 ? "hurt" : "hurt_burn"), "Phase hurt art mismatch");
                foreach (string name in phase == 1 ? new[] { "thrust", "sweep", "plant" } : new[] { "thrust", "burnsweep", "plant", "ignite" })
                {
                    Assert(w.StartAttack(a, name), "Attack not found: " + name);
                    Pose(a, 0); int first = a.view.Frame;
                    int contact = name == "thrust" ? 2 : name == "plant" ? 1 : 3;
                    Pose(a, a.attack.windup - .001f); Assert(a.view.Frame < first + contact, "Early contact: " + name);
                    Pose(a, a.attack.windup + .001f); Assert(a.view.Frame == first + contact && a.view.Clip == name && a.view.HdActive, "Contact mismatch: " + name);
                }
            }
            a.Enter(ActionState.Dead); Pose(a, .75f);
            Assert(a.view.HdActive && a.view.Clip == "dead", "Arslan death lost own art");
            Debug.Log("KARAMANI_ARSLAN_HD_PASS · phase clips, all walk poses, attack timing, identity isolation");
        }
    }
}
