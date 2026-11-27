using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KaramaniReborn.Editor
{
    public static class KorDemirHdTests
    {
        [MenuItem("Karamani/Animation/Verify Kor Demir HD")]
        public static void Run()
        {
            BuildTools.Configure();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Kor Demir verification").AddComponent<GameRoot>();
            root.Initialize(true); root.menu = false; root.hud.SetMenu(false);
            Verify(root);
        }
        static void Assert(bool ok, string message) => ArtValidation.Assert(ok, message);
        static void Pose(Actor a, float t) { a.stateTime = t; a.view.Render(a, .001f, t); }
        public static void Verify(GameRoot root)
        {
            root.LoadZone(1, true); var w = root.world;
            var a = w.Spawn(6.4f, w.zone.floor, EnemyRole.KorDemir);
            a.grounded = true; a.Enter(ActionState.Idle); Pose(a, 0);
            Assert(a.view.HasHd && a.view.HdActive && a.view.HdVariant == "hd/kordemir" && a.view.Clip == "idle", "Kor Demir must use his own idle atlas");
            foreach (var role in new[] { EnemyRole.Captain, EnemyRole.Arslan, EnemyRole.Kurtbas, EnemyRole.KaraMurad })
                Assert(w.Spawn(58, w.zone.floor, role).view.HdVariant != "hd/kordemir", "Kor Demir art leaked to " + role);
            var names = new[] { "axe", "hook", "grenade", "oil", "ignite" };
            var contacts = new[] { 4, 2, 2, 3, 4 };
            foreach (int phase in new[] { 1, 2 })
            {
                a.phase = phase; a.Enter(ActionState.Move); a.velocity = new Vector2(1.2f, 0); a.view.ResetContacts();
                var seen = new HashSet<int>();
                for (int i = 0; i < 180; i++)
                {
                    a.position.x += 1.2f / 120; a.view.Render(a, 1f / 120, i / 120f);
                    Assert(a.view.HdActive && a.view.Clip == "walk" && a.view.ScalePreserved, "Walking art mismatch");
                    seen.Add(a.view.Frame);
                }
                Assert(seen.Count == 8, "Missing walk poses");
                a.Enter(ActionState.Hurt, .5f); Pose(a, .2f);
                Assert(a.view.HdActive && a.view.Clip == "hurt", "Hurt art mismatch");
                for (int i = 0; i < names.Length; i++)
                {
                    string name = names[i];
                    Assert(w.StartAttack(a, name), "Attack not found: " + name);
                    Pose(a, 0); int first = a.view.Frame;
                    Pose(a, a.attack.windup - .001f); Assert(a.view.Frame < first + contacts[i], "Early contact: " + name);
                    Pose(a, a.attack.windup + .001f); Assert(a.view.Frame == first + contacts[i] && a.view.Clip == name && a.view.HdActive, "Contact mismatch: " + name);
                }
            }
            a.Enter(ActionState.Dead); Pose(a, .75f);
            Assert(a.view.HdActive && a.view.Clip == "dead", "Kor Demir death lost own art");
            Debug.Log("KARAMANI_KORDEMIR_HD_PASS · both phases, all walk poses, five attacks, identity isolation");
        }
    }
}
