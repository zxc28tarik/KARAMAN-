using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KaramaniReborn.Editor
{
    public static class ArcherHdTests
    {
        [MenuItem("Karamani/Animation/Verify Archer HD")]
        public static void Run()
        {
            BuildTools.Configure();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Archer verification").AddComponent<GameRoot>();
            root.Initialize(true); root.menu = false; root.hud.SetMenu(false); Verify(root);
        }
        static void Assert(bool ok, string message) => ArtValidation.Assert(ok, message);
        static void Pose(Actor a, float t) { a.stateTime = t; a.view.Render(a, .001f, t); }
        public static void Verify(GameRoot root)
        {
            root.LoadZone(2, true); var w = root.world;
            var a = w.Spawn(6.4f, w.zone.floor, EnemyRole.Archer);
            a.grounded = true; a.Enter(ActionState.Idle); Pose(a, 0);
            Assert(a.view.HasHd && a.view.HdActive && a.view.HdVariant == "hd/archer" && a.view.Clip == "idle", "Archer own atlas missing");
            foreach (var role in new[] { EnemyRole.Musketeer, EnemyRole.ZehirliOkcu })
                Assert(w.Spawn(58, w.zone.floor, role).view.HdVariant != "hd/archer", "Human archer art leaked to " + role);
            a.Enter(ActionState.Move); a.grounded = true; a.velocity = new Vector2(1, 0); a.view.ResetContacts();
            var seen = new HashSet<int>();
            for (int i = 0; i < 240; i++)
            {
                a.position.x += 1f / 120; a.view.Render(a, 1f / 120, i / 120f);
                Assert(a.view.HdActive && a.view.Clip == "walk" && a.view.ScalePreserved, "Archer walk mismatch");
                seen.Add(a.view.Frame);
            }
            Assert(seen.Count == 8, "Missing walk frames");
            var attacks = new[] { "arrow", "volley", "dagger", "backstep" };
            var clips = new[] { "shoot", "volley", "dagger", "backstep" };
            int[] contacts = { 3, 3, 2, 1 };
            for (int i = 0; i < attacks.Length; i++)
            {
                Assert(w.StartAttack(a, attacks[i]), "Attack missing: " + attacks[i]);
                Pose(a, 0); int first = a.view.Frame;
                float t = i == 3 ? .08f : a.attack.windup;
                Pose(a, t - .001f); Assert(a.view.Frame < first + contacts[i], "Early contact: " + attacks[i]);
                Pose(a, t + .001f);
                Assert(a.view.HdActive && a.view.Clip == clips[i] && a.view.Frame == first + contacts[i], "Contact mismatch: " + attacks[i]);
            }
            a.Enter(ActionState.Hurt, .5f); Pose(a, .2f);
            Assert(a.view.HdActive && a.view.Clip == "hurt", "Hurt art missing");
            a.Enter(ActionState.Dead); Pose(a, .75f);
            Assert(a.view.HdActive && a.view.Clip == "dead", "Death art missing");
            Debug.Log("KARAMANI_ARCHER_HD_PASS · role isolation, eight walk poses, four attacks, death");
        }
    }
}
