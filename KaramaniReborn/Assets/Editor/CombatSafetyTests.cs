using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KaramaniReborn.Editor
{
    // T-021: gerçek saldırı başlangıçları, hareket ve hasar üzerinden tarihsel hata adayları.
    static class CombatSafetyTests
    {
        const float Dt = 1f / 120;
        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Combat safety verification").AddComponent<GameRoot>(); root.Initialize(true);
            try { Verify(root); }
            finally { UnityEngine.Object.DestroyImmediate(root.gameObject); }
        }
        public static void Verify(GameRoot root)
        {
            var saved = root.CurrentSave; var map = root.roomMapOverride;
            var failures = new List<string>(); var lines = new List<string>();
            void Check(string name, Action test)
            {
                try { test(); lines.Add("PASS " + name); Debug.Log("KARAMANI_COMBAT_SAFETY_CASE_PASS " + name); }
                catch (Exception e) { failures.Add(name + ": " + e.Message); lines.Add("FAIL " + name + ": " + e); }
            }
            try
            {
                Check("courage reduces real melee recovery gap", () => Cadence(root));
                Check("Kaba regroups after Kircil falls without gaining courage", () => KabaRegroups(root));
                Check("full regroup remains after a long attack", () => DelayedRegroup(root, false));
                Check("full regroup remains after a long stagger", () => DelayedRegroup(root, true));
                Check("sleeping pack retains regroup until awake", () => SleepingRegroup(root));
                Check("Kara Dis consecutive hits expire between isolated blows", () => Streak(root));
                Check("charge target stops before interior wall and sealed gate", () => ChargeWall(root));
                Check("melee does not jump into an unbridgeable pit", () => Pit(root, 6, false));
                Check("melee still jumps a reachable short gap", () => Pit(root, .7f, true));
                Check("triangle cannot cross an interior wall", () => ArcWall(root));
                Check("pull whiff at another height cannot chain a combo", () => PullWhiff(root));
                Check("rest has no damage, new strike or projectile for 1.5 seconds", () => Rest(root));
                Check("attacker caps remain faction specific and exclude spirit wolves", () => Caps(root));
                Check("perched warning waits for an available goblin attack slot", () => PerchCap(root));
            }
            finally { root.roomMapOverride = map; root.LoadFromSave(saved); root.ReturnToMenu(); }
            string path = Path.Combine(Application.dataPath, "../Review/combat-safety/cases.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(path)); ReviewOutput.WriteText(path, string.Join("\n", lines));
            Assert(failures.Count == 0, string.Join(" | ", failures));
            Debug.Log("KARAMANI_COMBAT_SAFETY_PASS · " + lines.Count + " cases");
        }
        static void Assert(bool ok, string message) => ArtValidation.Assert(ok, "Combat safety: " + message);
        static void Step(GameWorld w, float seconds, Action before = null, Action after = null)
        { for (int i = 0; i < Mathf.RoundToInt(seconds / Dt); i++) { before?.Invoke(); w.Simulate(Dt, new InputFrame(), true); after?.Invoke(); } }
        static GameWorld Arena(GameRoot root, EnemyRole role, float gap, out Actor e)
        {
            root.roomMapOverride = null; root.LoadZone(5, true); var w = root.world;
            foreach (var old in w.enemies) { old.position.x = 95; old.bait = false; old.intentTime = 999; old.perched = false; }
            w.player.position = new Vector2(36, w.zone.floor); w.player.maxHealth = w.player.health = 9999; w.player.view.ResetContacts();
            e = w.Spawn(36 + gap, w.zone.floor, role); e.face = -1; e.intentTime = 999; e.view.ResetContacts(); return w;
        }
        static Actor Leader(GameWorld w, EnemyRole role = EnemyRole.Kaba)
        { var e = w.Spawn(43, w.zone.floor, role); e.intentTime = 999; return e; }
        static void Cadence(GameRoot root)
        {
            float Gap(bool bold)
            {
                var w = Arena(root, EnemyRole.GoblinKalkanli, 1.9f, out var e);
                if (bold) Leader(w);
                e.attackReady["bash"] = 999; e.intentTime = 0; w.StartAttack(e, "thrust");
                float ended = -1, restarted = -1;
                Step(w, 2, () => { w.player.invincible = 99; }, () =>
                {
                    if (ended < 0 && e.attack == null) ended = w.clock;
                    else if (ended >= 0 && restarted < 0 && e.attack?.name == "thrust") restarted = w.clock;
                });
                Assert(ended > 0 && restarted > ended, "thrust must finish and restart: " + ended + "/" + restarted);
                return restarted - ended;
            }
            float plain = Gap(false), bold = Gap(true);
            Debug.Log("KARAMANI_COMBAT_CADENCE plain=" + plain + " bold=" + bold);
            Assert(Mathf.Abs(plain - .7f) < .025f && Mathf.Abs(bold / plain - .75f) < .04f, "actual recovery gap .7 -> .525: " + plain + " -> " + bold);
        }
        static void KabaRegroups(GameRoot root)
        {
            var w = Arena(root, EnemyRole.Kaba, 3, out var e); var l = Leader(w, EnemyRole.Kircil);
            Assert(!w.Emboldened(e), "leaders must not gain ordinary pack courage");
            w.Damage(l, 9999, 0, true, true, w.player);
            Assert(e.regroup > 2, "living Kaba must react to fallen shaman: " + e.regroup);
            float start = e.position.x; Step(w, .55f);
            Assert(Mathf.Abs(e.position.x - start) < .03f, "Kaba pauses first");
            Step(w, 1.5f); Assert(e.position.x > start + 2, "Kaba tactically retreats");
        }
        static void DelayedRegroup(GameRoot root, bool hurt)
        {
            var w = Arena(root, EnemyRole.Pusucu, 3, out var e); var l = Leader(w);
            if (hurt) e.Enter(ActionState.Hurt, 3); else w.StartAttack(e, "daggers");
            w.Damage(l, 9999, 0, true, true, w.player);
            Step(w, hurt ? 2.9f : 1.5f);
            Assert(e.regroup > 2, "locked time must not consume regroup: " + e.regroup);
            // Mevcut vuruş biter; yeni zincir başlatmadan tam duraklama ve geri çekilme gelir.
            int guard = 0; while (e.Locked && guard++ < 200) Step(w, Dt);
            Assert(!e.Locked, "current move must finish");
            float start = e.position.x; bool attacked = false;
            Step(w, .5f, after: () => attacked |= e.attack != null);
            Assert(!attacked && Mathf.Abs(e.position.x - start) < .12f, "full pause after old lock");
            Step(w, 1.5f, after: () => attacked |= e.attack != null);
            Assert(!attacked && e.position.x > start + 1.7f, "full retreat after old lock");
        }
        static void SleepingRegroup(GameRoot root)
        {
            var w = Arena(root, EnemyRole.Bicakci, 14, out var e); var l = w.Spawn(51, w.zone.floor, EnemyRole.Kaba); l.intentTime = 999;
            w.Damage(l, 9999, 0, true, true, w.player); Step(w, 3);
            Assert(e.regroup > 2, "sleeping pack must retain reaction");
            w.player.position.x = e.position.x - 3; float start = e.position.x; Step(w, .55f);
            Assert(Mathf.Abs(e.position.x - start) < .03f, "waking goblin pauses");
        }
        static void Streak(GameRoot root)
        {
            var w = Arena(root, EnemyRole.KaraDis, 1.8f, out var e);
            void Hit() { e.invincible = 0; w.Damage(e, 1, 0, false, false, w.player); }
            Hit(); Step(w, .4f); Hit(); Assert(e.hitStreak == 2 && w.PickAttack(e)?.name == "spin", "two close hits must force spin");
            w = Arena(root, EnemyRole.KaraDis, 1.8f, out e); Hit(); Step(w, 2.5f); Hit();
            Assert(e.hitStreak == 1, "isolated blows are not consecutive: " + e.hitStreak);
        }
        static void ChargeWall(GameRoot root)
        {
            foreach (bool gate in new[] { false, true })
            {
                var w = Arena(root, EnemyRole.Catal, 7, out var e);
                w.player.position.x = 48;
                var wall = Rect.MinMaxRect(45, w.zone.floor, 45.3f, w.zone.floor + 4);
                // Aynı katı çarpışma şeridi: iç duvar veya kapalı geçit.
                w.zone.walls = new[] { wall };
                w.zone.rooms = RoomMap.Test();   // izole arenada odanın gerçek katı duvar motorunu aç
                if (gate) w.zone.walls = new[] { Rect.MinMaxRect(45, w.zone.floor - 1, 45.3f, w.zone.floor + 8) };
                w.StartAttack(e, "charge");
                Assert(e.chargeTo <= 45 - KinematicMotor.BodyHalf, "charge target must end before wall/gate: " + e.chargeTo);
                Assert(e.chargeTime < .3f, "duration uses reachable distance");
                Step(w, .95f, () => w.player.invincible = 99);
                Assert(e.position.x <= 45 - KinematicMotor.BodyHalf + .001f, "actual charge remains before obstacle");
            }
        }
        static void Pit(GameRoot root, float width, bool crosses)
        {
            var w = Arena(root, EnemyRole.Bicakci, 0, out var e);
            w.zone.surfaces = new[] { new Surface(30, 37, w.zone.floor), new Surface(37 + width, 60, w.zone.floor) };
            e.position.x = 36.72f; e.face = 1; w.player.position.x = 43; float low = e.position.y; bool jumped = false;
            Step(w, 3, after: () => { low = Mathf.Min(low, e.position.y); jumped |= !e.grounded; });
            Assert(!e.Dead && low >= w.zone.floor - .1f, "no suicidal jump (gap " + width + "), lowest=" + low);
            Assert(crosses ? jumped && e.position.x > 37 + width : !jumped && e.position.x <= 37, "jump choice matches real landing: " + width + "/" + jumped + "/" + e.position);
        }
        static void ArcWall(GameRoot root)
        {
            var w = Arena(root, EnemyRole.KaraDis, 4, out var e);
            w.zone.rooms = RoomMap.Test();
            var wall = Rect.MinMaxRect(37.8f, w.zone.floor, 38.2f, 15); w.zone.walls = new[] { wall };
            w.StartAttack(e, "triangle"); bool crossed = false;
            Step(w, 4, () => w.player.invincible = 99, () => crossed |= e.position.x < wall.xMax + KinematicMotor.BodyHalf - .01f);
            Assert(!crossed && !e.Dead && e.arcTime == 0, "scripted arc must stop before obstruction and settle safely: crossed=" + crossed + ", at=" + e.position + ", arc=" + e.arcTime);
        }
        static void PullWhiff(GameRoot root)
        {
            var w = Arena(root, EnemyRole.KaraDis, 4, out var e); w.StartAttack(e, "pull"); bool follow = false, failed = false;
            Step(w, 1.8f, () => { w.player.position.y = w.zone.floor + 3; w.player.velocity = Vector2.zero; }, () => { follow |= e.attack?.name is "combo" or "spin"; failed |= e.pullFailed; });
            Assert(!follow && failed, "height whiff must stay open without follow-up");
        }
        static void Rest(GameRoot root)
        {
            var w = Arena(root, EnemyRole.KaraDis, .8f, out var e); e.phase = 2; e.intentTime = 0;
            w.projectiles.Clear(); w.StartAttack(e, "rest"); var at = e.position; float hp = w.player.health; int damage = w.damageEvents.Count;
            Step(w, 1.45f, after: () =>
            {
                Assert(e.attack?.name == "rest" && e.strike == -1 && !e.attackConnected, "no new attack or strike while resting");
                Assert(w.player.health == hp && w.damageEvents.Count == damage && w.projectiles.Count == 0, "unprotected nearby player takes no damage or projectile");
                Assert((e.position - at).sqrMagnitude < .0001f, "rest stays still");
            });
            Step(w, .1f); Assert(e.attack?.name != "rest", "rest actually ends after 1.5 seconds");
        }
        static void Caps(GameRoot root)
        {
            var w = Arena(root, EnemyRole.Bicakci, 1, out var first); first.intentTime = 0;
            foreach (float gap in new[] { -1f, 1.1f }) { var g = w.Spawn(36 + gap, w.zone.floor, EnemyRole.Bicakci); g.intentTime = 0; }
            foreach (float gap in new[] { -1.2f, 1.4f, -1.4f, 1.6f }) { var h = w.Spawn(36 + gap, w.zone.floor, EnemyRole.Nefer); h.intentTime = 0; }
            var wolf = w.Spawn(37, w.zone.floor, EnemyRole.RuhKurdu); wolf.intentTime = 0;
            int gm = 0, hm = 0; bool wolfAttacked = false;
            Step(w, 4, () => w.player.invincible = 99, () =>
            {
                gm = Mathf.Max(gm, w.AttackersOf(true)); hm = Mathf.Max(hm, w.AttackersOf(false)); wolfAttacked |= wolf.attack != null;
                Assert(w.AttackersOf(true) <= 3 && w.AttackersOf(false) <= 2, "faction attacker cap");
            });
            Assert(gm == 3 && hm == 2 && wolfAttacked, "both caps reached with independent spirit wolf: " + gm + "/" + hm + "/" + wolfAttacked);
        }
        static void PerchCap(GameRoot root)
        {
            var w = Arena(root, EnemyRole.GoblinKalkanli, 1.9f, out var e); w.StartAttack(e, "thrust");
            for (int i = 0; i < 2; i++) { var g = w.Spawn(38, w.zone.floor, EnemyRole.GoblinKalkanli); g.intentTime = 999; w.StartAttack(g, "thrust"); }
            var ambush = w.Spawn(37, w.zone.floor + 3, EnemyRole.Pusucu); ambush.perched = true; ambush.intentTime = 0;
            Assert(w.AttackersOf(true) == 3, "setup has three current attackers");
            Step(w, .3f, () => w.player.invincible = 99, () => Assert(w.AttackersOf(true) <= 3 && ambush.attack == null, "warning cannot take a fourth attack slot"));
            bool began = false;
            Step(w, 1.3f, () => w.player.invincible = 99, () => { began |= ambush.attack?.name == "pounce"; Assert(w.AttackersOf(true) <= 3, "ambush keeps cap after slot opens"); });
            Assert(began, "ambush begins when a slot is released");
        }
    }
}
