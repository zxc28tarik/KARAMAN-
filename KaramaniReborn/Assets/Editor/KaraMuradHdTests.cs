using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KaramaniReborn.Editor
{
    public static class KaraMuradHdTests
    {
        [MenuItem("Karamani/Animation/Verify Kara Murad HD")]
        public static void Run()
        {
            BuildTools.Configure();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Murad verification").AddComponent<GameRoot>();
            root.Initialize(true); root.menu = false; root.hud.SetMenu(false);
            Verify(root);
        }
        static void Assert(bool ok, string message) => ArtValidation.Assert(ok, message);
        static void Pose(Actor a, float t) { a.stateTime = t; a.view.Render(a, .001f, t); }
        static void Clip(Actor a, string name)
        {
            Assert(a.view.HasHd && a.view.HdActive && a.view.HdVariant == "hd/karamurad" && a.view.Clip == name, "Murad clip mismatch: " + name + " / " + a.view.Clip);
        }
        public static void Verify(GameRoot root)
        {
            root.LoadZone(3, true); var w = root.world;
            var a = w.Spawn(6.4f, w.zone.floor, EnemyRole.KaraMurad);
            a.grounded = true;
            foreach (int phase in new[] { 1, 2 })
            {
                a.phase = phase; string suffix = phase == 2 ? "_guard" : "";
                a.Enter(ActionState.Idle); Pose(a, 0); Clip(a, "idle" + suffix);
                a.Enter(ActionState.Move); a.velocity = new Vector2(phase == 1 ? 1.5f : 1.95f, 0); a.view.ResetContacts();
                var seen = new HashSet<int>();
                for (int i = 0; i < 240; i++)
                {
                    a.position.x += a.velocity.x / 120; a.view.Render(a, 1f / 120, i / 120f);
                    Clip(a, "walk" + suffix); seen.Add(a.view.Frame);
                }
                Assert(seen.Count == 8, "Murad walk frames missing");
                a.Enter(ActionState.Hurt, .5f); Pose(a, .2f); Clip(a, "hurt" + suffix);
                string combo = phase == 1 ? "combo" : "fists";
                Assert(w.StartAttack(a, combo), "Missing combo " + combo); Pose(a, 0); Clip(a, combo); int first = a.view.Frame;
                int[] expected = phase == 1 ? new[] { 1, 4, 5 } : new[] { 1, 3, 5 };
                for (int i = 0; i < 3; i++)
                {
                    Pose(a, a.attack.windup + a.attack.hitTimes[i] + .001f); Clip(a, combo);
                    Assert(a.view.Frame == first + expected[i], "Murad combo contact mismatch: " + combo + " / " + i);
                }
                string[] attacks = phase == 1 ? new[] { "charge", "grab", "quake" } : new[] { "charge2", "recharge", "grab2", "throwpala" };
                string[] clips = phase == 1 ? attacks : new[] { "charge_guard", "recharge_guard", "grab_guard", "throwpala" };
                for (int i = 0; i < attacks.Length; i++)
                {
                    Assert(w.StartAttack(a, attacks[i]), "Missing attack " + attacks[i]); Pose(a, a.attack.windup + .001f); Clip(a, clips[i]);
                }
            }
            a.Enter(ActionState.Dead); Pose(a, .75f); Clip(a, "dead_guard");
            foreach (var role in new[] { EnemyRole.Captain, EnemyRole.Arslan, EnemyRole.KorDemir, EnemyRole.Kurtbas })
                Assert(w.Spawn(58, w.zone.floor, role).view.HdVariant != "hd/karamurad", "Murad art leaked");
            Debug.Log("KARAMANI_KARAMURAD_HD_PASS · both phases, combo contacts, transition, death and identity isolation");
        }
    }
}
