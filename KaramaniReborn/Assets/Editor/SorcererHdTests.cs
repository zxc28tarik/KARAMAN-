using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KaramaniReborn.Editor
{
    public static class SorcererHdTests
    {
        [MenuItem("Karamani/Animation/Verify Sorcerer HD")]
        public static void Run()
        {
            BuildTools.Configure();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Sorcerer verification").AddComponent<GameRoot>();
            root.Initialize(true); root.menu = false; root.hud.SetMenu(false); Verify(root);
        }
        static void Assert(bool ok, string message) => ArtValidation.Assert(ok, message);
        static void Pose(Actor a, float t) { a.stateTime = t; a.view.Render(a, .001f, t); }
        public static void Verify(GameRoot root)
        {
            root.LoadZone(2, true); var w = root.world;
            var a = w.Spawn(6.4f, w.zone.floor, EnemyRole.Sorcerer);
            a.grounded = true; a.Enter(ActionState.Idle); Pose(a, 0);
            Assert(a.view.HasHd && a.view.HdActive && a.view.HdVariant == "hd/sorcerer" && a.view.Clip == "idle", "Sorcerer own atlas missing");
            foreach (var role in new[] { EnemyRole.Captain, EnemyRole.Arslan, EnemyRole.KorDemir, EnemyRole.Kurtbas, EnemyRole.KaraMurad })
                Assert(w.Spawn(58, w.zone.floor, role).view.HdVariant != "hd/sorcerer", "Sorcerer art leaked to " + role);
            var attacks = new[] { "staff", "slam", "flame", "orbs", "teleport" };
            int[] contacts = { 2, 2, 3, 3, 3 };
            foreach (int phase in new[] { 1, 2 })
            {
                a.phase = phase; a.Enter(ActionState.Move); a.grounded = true; a.velocity = new Vector2(1, 0); a.view.ResetContacts();
                var seen = new HashSet<int>();
                for (int i = 0; i < 240; i++)
                {
                    a.position.x += 1f / 120; a.view.Render(a, 1f / 120, i / 120f);
                    Assert(a.view.HdActive && a.view.Clip == "walk" && a.view.ScalePreserved, "Sorcerer walk mismatch");
                    seen.Add(a.view.Frame);
                }
                Assert(seen.Count == 8, "Missing walk frames");
                for (int i = 0; i < attacks.Length; i++)
                {
                    string name = attacks[i];
                    Assert(w.StartAttack(a, name), "Attack missing: " + name);
                    Pose(a, 0); int first = a.view.Frame;
                    Pose(a, a.attack.windup - .001f); Assert(a.view.Frame < first + contacts[i], "Early contact: " + name);
                    Pose(a, a.attack.windup + .001f);
                    Assert(a.view.HdActive && a.view.Clip == name && a.view.Frame == first + contacts[i], "Contact mismatch: " + name);
                    if (name == "staff")
                    {
                        Pose(a, a.attack.windup + a.attack.hitGap + .001f);
                        Assert(a.view.Frame == first + 3, "Second staff contact mismatch");
                    }
                }
                a.Enter(ActionState.Hurt, .5f); Pose(a, .2f);
                Assert(a.view.HdActive && a.view.Clip == "hurt", "Hurt art missing");
            }
            a.Enter(ActionState.Dead); Pose(a, .75f);
            Assert(a.view.HdActive && a.view.Clip == "dead", "Death art missing");
            Debug.Log("KARAMANI_SORCERER_HD_PASS · both phases, eight walk poses, five attacks, death, identity isolation");
        }
    }
}
