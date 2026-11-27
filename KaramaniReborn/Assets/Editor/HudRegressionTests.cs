using System;
using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace KaramaniReborn.Editor
{
    // Son Claude incelemesinde ertelenen düşman değişimi ve odak/panel hataları.
    static class HudRegressionTests
    {
        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("HUD regression verification").AddComponent<GameRoot>();
            root.Initialize(true);
            try { Verify(root); }
            finally { UnityEngine.Object.DestroyImmediate(root.gameObject); }
        }

        public static void Verify(GameRoot root)
        {
            var failures = new List<string>();
            var saved = root.CurrentSave;
            void Check(string name, Action test)
            {
                try { test(); Debug.Log("KARAMANI_UI_CASE_PASS " + name); }
                catch (Exception e) { failures.Add(name + ": " + e.Message); }
            }

            try
            {
                Check("same-count enemy replacement", () => ReplaceEnemies(root, 1));
                Check("despawn plus two spawns", () => ReplaceEnemies(root, 2));
                Check("normal play focus loss pauses and focus return stays paused", () => FocusPlaying(root));
                Check("completion focus loss preserves completion panel", () => FocusComplete(root));
                Check("death focus loss preserves death panel", () => FocusDead(root));
                Check("menu focus loss stays in menu", () => FocusMenu(root));
            }
            finally { root.LoadFromSave(saved); root.ReturnToMenu(); }

            ArtValidation.Assert(failures.Count == 0, "HUD regressions: " + string.Join(" | ", failures));
            Debug.Log("KARAMANI_UI_REGRESSION_PASS · enemy identity replacement, preserved player health/damage numbers, focus panel priority");
        }

        static Image EnemyBar(GameHUD hud, float health)
        {
            foreach (var image in hud.root.GetComponentsInChildren<Image>(true))
                if (image.name == "Bar fill" && image.transform.parent.name == "Enemy health" &&
                    Mathf.Abs(image.fillAmount - health) < .001f) return image;
            return null;
        }

        static void ReplaceEnemies(GameRoot root, int replacements)
        {
            root.LoadZone(0, true);
            var w = root.world; var hud = root.hud;
            w.player.health = w.player.maxHealth * .4f;
            hud.Tick(1);
            var retired = w.Spawn(6, w.zone.floor, EnemyRole.RuhKurdu);
            retired.health = retired.maxHealth * .75f;
            // Sonraki düşman da listede: yalnız son girdinin değil, kayan girdilerin de bağı yenilenmeli.
            var survivor = w.Spawn(8, w.zone.floor, EnemyRole.RuhKurdu);
            survivor.health = survivor.maxHealth * .6f;
            hud.Tick(0);
            ArtValidation.Assert(EnemyBar(hud, .75f) && EnemyBar(hud, .6f), "Setup: original enemy bars exist");
            int before = w.enemies.Count;
            retired.despawn = true;
            w.Simulate(1f / 120, new InputFrame(), false);
            ArtValidation.Assert(w.enemies.Count == before - 1, "Setup: retired enemy removed before HUD tick");
            for (int i = 0; i < replacements; i++)
            {
                var fresh = w.Spawn(10 + i, w.zone.floor, EnemyRole.RuhKurdu);
                fresh.health = fresh.maxHealth * (i == 0 ? .25f : .5f);
            }
            w.damageEvents.Add(new GameWorld.DamageEvent { position = w.player.position, amount = 7, toPlayer = true });
            hud.Tick(.01f);
            ArtValidation.Assert(hud.EnemyMarkers == w.enemies.Count, "All enemies have minimap markers");
            ArtValidation.Assert(EnemyBar(hud, .25f), "Replacement enemy has its own 25-percent health bar");
            ArtValidation.Assert(!EnemyBar(hud, .75f), "Retired enemy no longer owns a health widget");
            ArtValidation.Assert(EnemyBar(hud, .6f), "Shifted survivor retains its own health bar");
            if (replacements == 2) ArtValidation.Assert(EnemyBar(hud, .5f), "Second new enemy has its own health bar");
            ArtValidation.Assert(Mathf.Abs(hud.HealthFill - .4f) < .001f, "Enemy replacement does not reset player health display");
            ArtValidation.Assert(hud.NumberCount == 1 && w.damageEvents.Count == 0, "Pending damage becomes a visible number exactly once");
        }

        static bool Panel(GameRoot root, string name) => root.hud.root.Find(name).gameObject.activeInHierarchy;

        static void Focus(GameRoot root, bool focused)
        {
            // Gerçek Unity odağı callback'ini çağır; denetimin kalanı kayıt yazmayan reviewMode'da kalır.
            bool review = root.reviewMode;
            try { root.reviewMode = false; root.SendMessage("OnApplicationFocus", focused, SendMessageOptions.RequireReceiver); }
            finally { root.reviewMode = review; }
        }

        static void FocusPlaying(GameRoot root)
        {
            root.LoadZone(0, true); Focus(root, false);
            ArtValidation.Assert(root.paused && Panel(root, "DURAKLATILDI"), "Live gameplay pauses on focus loss");
            Focus(root, true);
            ArtValidation.Assert(root.paused && Panel(root, "DURAKLATILDI"), "Focus return does not silently resume gameplay");
        }

        static void FocusComplete(GameRoot root)
        {
            root.LoadFromSave(new GameRoot.SaveData { zone = 6, complete = true });
            ArtValidation.Assert(root.journeyComplete && Panel(root, "SINIRDAKİ SİS DAĞILDI"), "Setup: completed-save panel visible");
            Focus(root, false); Focus(root, true);
            ArtValidation.Assert(!root.paused && !Panel(root, "DURAKLATILDI") && Panel(root, "SINIRDAKİ SİS DAĞILDI"),
                "Focus loss must not put pause over completion or set an unresumable paused state");
        }

        static void FocusDead(GameRoot root)
        {
            root.LoadZone(0, true); root.world.Damage(root.world.player, 5000, 1, true, true);
            root.world.player.stateTime = 1; root.hud.Tick(0);
            ArtValidation.Assert(Panel(root, "KARAMANİ DÜŞTÜ"), "Setup: death panel visible");
            Focus(root, false);
            ArtValidation.Assert(!root.paused && !Panel(root, "DURAKLATILDI") && Panel(root, "KARAMANİ DÜŞTÜ"), "Focus loss preserves death panel");
        }

        static void FocusMenu(GameRoot root)
        {
            root.ReturnToMenu(); Focus(root, false);
            ArtValidation.Assert(root.menu && !root.paused && !Panel(root, "DURAKLATILDI"), "Menu focus loss does not pause");
        }
    }
}
