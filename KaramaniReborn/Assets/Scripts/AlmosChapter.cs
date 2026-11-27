using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace KaramaniReborn
{
    // Aynı bölüm denetleyicisi yerel girdide, Unity testinde ve Windows denetiminde kullanılır.
    public sealed class AlmosChapter : MonoBehaviour
    {
        public GameRoot game;
        public bool Active { get; private set; }
        public bool JournalOpen { get; private set; }
        public AlmosChapterData Data { get; private set; }
        public int RecoveryIndex { get; private set; }
        public int Falls { get; private set; }
        public string SaveNotice { get; private set; }
        public AlmosChapterSave Store { get; private set; }
        bool previousReview;
        float accumulator, visualClock;
        InputFrame pending;
        readonly HashSet<string> killed = new(StringComparer.Ordinal);
        readonly List<(SpriteRenderer art, int kind, int index)> markers = new();
        public static AlmosChapter Open(GameRoot game, string saveDirectory = null)
        {
            var chapter = game.GetComponent<AlmosChapter>();
            if (!chapter) chapter = game.gameObject.AddComponent<AlmosChapter>();
            chapter.game = game;
            if (!chapter.Active) chapter.previousReview = game.reviewMode;
            chapter.Store = new AlmosChapterSave(saveDirectory ?? Application.persistentDataPath);
            chapter.Continue(); return chapter;
        }

        public void Continue()
        {
            try { Data = Store.Read(out var notice); SaveNotice = notice; }
            catch (Exception e) when (e is SaveVersionException || e is IOException || e is UnauthorizedAccessException)
            { Data = new AlmosChapterData(); SaveNotice = "ÁLMOS KAYDI KORUNDU · Bu dosyaya yazılamıyor: " + e.Message; }
            Load(Data);
            if (!string.IsNullOrEmpty(SaveNotice)) game.world.Notify(SaveNotice);
        }
        public void Restart()
        {
            // Yeni bölüm açık düğmeyle seçilir; mevcut sağlam kayıt atomik yedekte kalır.
            Load(new AlmosChapterData()); Persist();
        }
        public void Respawn() => Load(Data);

        public void Load(AlmosChapterData source)
        {
            Data = AlmosChapterSave.Validate(source); Active = true; JournalOpen = false;
            game.reviewMode = true; AlmosEnvironmentTrial.Apply(game, true);
            var world = game.world; var a = world.player;
            game.AttachGameplayAudio();
            world.chapter = this;
            world.zone.subtitle = "BÖLÜM I · DÖNÜŞ YOLU";
            world.zone.objective = AlmosChapterLayout.Goals[Data.investigation];
            killed.Clear(); foreach (string id in Data.killed) killed.Add(id);
            foreach (var spawn in AlmosChapterLayout.Enemies)
            {
                if (killed.Contains(spawn.id)) continue;
                var e = world.Spawn(spawn.x, world.zone.floor, spawn.role); e.spawnId = spawn.id;
                e.encounterMin = spawn.left; e.encounterMax = spawn.right;
            }
            a.position = new Vector2(AlmosChapterLayout.Checkpoints[Data.checkpoint], world.zone.floor);
            a.health = a.maxHealth; a.stamina = 100; a.invincible = 2;
            a.visualSeconds = 0; a.velocity = Vector2.zero; a.grounded = true; a.Enter(ActionState.Idle);
            world.checkpoint = a.position.x; RecoveryIndex = 0;
            for (int i = 0; i < AlmosTraversal.RecoveryPoints.Length; i++)
                if (AlmosTraversal.RecoveryPoints[i].x <= a.position.x) RecoveryIndex = i;
            accumulator = 0; pending = default; game.chapterTime = 0;
            game.hud.Bind(world); game.hud.SetMenu(false); game.hud.SetPause(false); game.hud.SetAlmosControls(); game.hud.ConfigureAlmosChapter(true);
            DrawMarkers(); game.TickCamera(0, true);
            Refresh(); game.stage.Tick(0, 0, game.gameCamera.transform.position); game.hud.Tick(0); game.hud.Follow(game.gameCamera);
            if (Data.complete) CompleteScreen();
            else world.Notify(Data.checkpoint == 0 && Data.investigation == 0 ? "Hastaya baktığım köyden dönüyorum. Kasaba neden bu kadar sessiz?" : "ÁLMOS · Son güvenli kayıttan devam ediyorsun.");
        }

        public void ExitToMenu()
        {
            CloseJournal(); Active = false; game.reviewMode = previousReview;
            game.hud.ConfigureAlmosChapter(false);
            game.LoadFromSave(game.CurrentSave); game.ReturnToMenu();
        }
        void Persist()
        {
            Data.killed = killed.OrderBy(x => x, StringComparer.Ordinal).ToArray();
            try { Store.Write(Data); SaveNotice = null; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is FormatException || e is SaveVersionException)
            { SaveNotice = "KAYIT YAZILAMADI · Önceki Álmos kaydı korundu."; Debug.LogWarning(SaveNotice + " " + e.Message); game.world.Notify(SaveNotice); }
        }
        public bool ThreatNearby(float x, float distance = 9)
        { return game.world.enemies.Any(e => !e.Dead && Mathf.Abs(e.position.x - x) < distance); }
        public bool FinalClear => !game.world.enemies.Any(e => !e.Dead && e.spawnId != null && e.spawnId.StartsWith("exit-", StringComparison.Ordinal));

        public void Step(float dt, InputFrame input, bool enemyAI = true)
        {
            if (!Active || Data.complete || JournalOpen || game.paused || game.menu) return;
            var world = game.world; var a = world.player;
            if (a.Dead) { world.Simulate(dt, default, enemyAI); return; }
            // Aynı taş üstünden S ile altına geçilmez; normal tahta aşağı geçişi korunur.
            if (a.grounded)
                foreach (var wall in world.zone.walls)
                    if (a.position.x >= wall.xMin && a.position.x <= wall.xMax && Mathf.Abs(a.position.y - wall.yMax) < .02f) input.down = false;
            world.Simulate(dt, input, enemyAI); world.transitionRequested = false;
            a.position.x = Mathf.Clamp(a.position.x, -5, AlmosTraversal.Length);
            bool changed = false;
            foreach (var e in world.enemies)
                if (e.Dead && e.spawnId != null && killed.Add(e.spawnId)) changed = true;
            if (!a.Dead && a.position.y < AlmosTraversal.Floor - 2.5f)
            {
                Falls++; a.health -= 25;
                if (a.health <= 0) { a.health = 0; a.Enter(ActionState.Dead); a.velocity = Vector2.zero; }
                else
                {
                    a.position = AlmosTraversal.RecoveryPoints[RecoveryIndex]; a.velocity = Vector2.zero; a.Enter(ActionState.Idle); a.grounded = true; a.invincible = 1.2f;
                    a.jumpBuffer = a.coyote = a.grabCooldown = a.dropTimer = a.skid = a.airFlip = a.pushTime = a.pushSpeed = 0;
                    a.ledge = a.climbFrom = Vector2.zero; a.rope = -1; a.visualSeconds = 0; a.view.ResetContacts();
                    world.Notify("DÜŞÜŞ · 25 can kaybettin. Son sağlam zemine döndün.");
                }
            }
            if (!a.Dead)
            {
                if (a.grounded && !a.Locked)
                    for (int i = RecoveryIndex + 1; i < AlmosTraversal.RecoveryPoints.Length; i++)
                        if (Mathf.Abs(a.position.x - AlmosTraversal.RecoveryPoints[i].x) < .7f && Mathf.Abs(a.position.y - world.zone.floor) < .02f) RecoveryIndex = i;
                while (Data.investigation < 3 && a.position.x >= AlmosChapterLayout.Investigations[Data.investigation])
                { world.Notify(AlmosChapterLayout.Observations[Data.investigation]); Data.investigation++; changed = true; }
                if (input.interact && a.grounded && !a.Locked) changed |= Interact();
            }
            if (changed) Persist(); Refresh();
        }

        bool Near(Vector2 at, float radius = 1.5f) => Vector2.Distance(game.world.player.position, at) < radius;
        bool Interact()
        {
            var world = game.world; var a = world.player;
            for (int i = 1; i < AlmosChapterLayout.Checkpoints.Length; i++)
                if (Near(new Vector2(AlmosChapterLayout.Checkpoints[i], world.zone.floor)))
                {
                    if (ThreatNearby(a.position.x)) { world.Notify("DİNLENEMEZSİN · Yakındaki tehdidi uzaklaştır."); return false; }
                    if (i < Data.checkpoint) { world.Notify("Daha ilerideki kayıt noktan korunuyor."); return false; }
                    Data.checkpoint = i; world.checkpoint = a.position.x = AlmosChapterLayout.Checkpoints[i];
                    a.health = a.maxHealth; a.stamina = 100; a.guard = a.maxGuard; a.poisonTicks = 0; a.invincible = 2;
                    world.effects.GlowBurst(a.position + Vector2.up, world.zone.accent); world.sound?.Invoke("shrine");
                    world.Notify("KAYIT NOKTASI · " + AlmosChapterLayout.CheckpointNames[i]); return true;
                }
            for (int i = 0; i < AlmosChapterLayout.Keepsakes.Length; i++)
                if (Near(AlmosChapterLayout.Keepsakes[i]) && (Data.keepsakes & (1 << i)) == 0)
                {
                    Data.keepsakes |= 1 << i; world.Notify(AlmosChapterLayout.KeepsakeNames[i] + " · Görev defterine eklendi.");
                    AlmosPresentation.Gesture(a, "inspect", .9f); return true;
                }
            if (a.position.x >= 543)
            {
                if (Data.investigation != 3) { world.Notify("ÇIKIŞ · " + AlmosChapterLayout.Goals[Data.investigation]); return false; }
                if (!FinalClear) { world.Notify("ÇIKIŞ · Son yağmacılar hâlâ yolu tutuyor."); return false; }
                Data.complete = true; CompleteScreen(); return true;
            }
            for (int i = 0; i < 3; i++)
                if (Mathf.Abs(a.position.x - AlmosChapterLayout.Investigations[i]) < 4 && Data.investigation > i)
                { world.Notify(AlmosChapterLayout.Observations[i]); return false; }
            return false;
        }
        public string Hint
        {
            get
            {
                if (!Active || game.world.player.Dead) return "";
                for (int i = 1; i < 4; i++) if (Near(new Vector2(AlmosChapterLayout.Checkpoints[i], AlmosTraversal.Floor))) return "E · Dinlen ve kaydet — " + AlmosChapterLayout.CheckpointNames[i];
                for (int i = 0; i < 4; i++) if ((Data.keepsakes & (1 << i)) == 0 && Near(AlmosChapterLayout.Keepsakes[i])) return "E · " + AlmosChapterLayout.KeepsakeNames[i];
                if (game.world.player.position.x >= 541.5f) return FinalClear ? "E · İzlerin peşinden git — bölümü tamamla" : "Doğu çıkışındaki yağmacıları etkisiz hâle getir";
                for (int i = 0; i < 3; i++) if (Mathf.Abs(game.world.player.position.x - AlmosChapterLayout.Investigations[i]) < 4) return "E · Araştırma ayrıntısını incele · Tab görev defteri";
                return "Tab · Görev defteri";
            }
        }
        public string JournalText()
        {
            string text = "<b>ANA HEDEF</b>\n" + (Data.complete ? "Dönüş Yolu tamamlandı. İzler doğuya gidiyor." : AlmosChapterLayout.Goals[Data.investigation]) + "\n\n";
            for (int i = 0; i < 3; i++) text += (Data.investigation > i ? "✓ " + AlmosChapterLayout.Observations[i] : "○ " + AlmosChapterLayout.Goals[i]) + "\n";
            text += "\n<b>YAN ARAŞTIRMALAR</b>\nHatıralar: " + (((Data.keepsakes & 1) != 0 ? 1 : 0) + ((Data.keepsakes & 2) != 0 ? 1 : 0)) + "/2 · Hekim notları: " + ((Data.keepsakes & 4) != 0 ? "bulundu" : "aranıyor") + " · Yol kaydı: " + ((Data.keepsakes & 8) != 0 ? "bulundu" : "aranıyor") + "\n";
            for (int i = 0; i < 4; i++) if ((Data.keepsakes & (1 << i)) != 0) text += "\n" + AlmosChapterLayout.KeepsakeNames[i] + ": " + AlmosChapterLayout.KeepsakeNotes[i];
            return text + "\n\nSon kayıt: " + AlmosChapterLayout.CheckpointNames[Data.checkpoint] + (SaveNotice == null ? "" : "\n" + SaveNotice);
        }
        public void ToggleJournal()
        {
            if (!Active || game.world.player.Dead || Data.complete || game.paused) return;
            JournalOpen = !JournalOpen; pending = default; accumulator = 0;
            game.hud.ShowAlmosJournal(JournalOpen, JournalText());
        }
        void CloseJournal() { JournalOpen = false; game.hud.ShowAlmosJournal(false, ""); }
        void CompleteScreen()
        {
            game.journeyComplete = true; game.paused = false;
            game.hud.ShowAlmosComplete("İzler doğu yoluna uzanıyor.\nYan kayıtlar: " + CountKeepsakes() + "/4 · Dönüş Yolu tamamlandı.");
        }
        int CountKeepsakes() { int count = 0; for (int i = 0; i < 4; i++) if ((Data.keepsakes & (1 << i)) != 0) count++; return count; }
        public void Refresh()
        {
            game.hud.ObjectiveOverride = AlmosChapterLayout.Area(game.world.player.position.x) + "\n" + AlmosChapterLayout.Goals[Data.investigation];
            foreach (var marker in markers)
                if (marker.art) marker.art.color = marker.kind == 0 ? (marker.index == Data.checkpoint ? new Color(.7f,.85f,.7f) : new Color(.65f,.68f,.75f))
                    : marker.kind == 1 ? (Data.investigation > marker.index ? new Color(.5f,.58f,.62f) : new Color(.9f,.8f,.55f)) : new Color(.85f,.72f,.45f);
            foreach (var marker in markers) if (marker.kind == 2 && marker.art) marker.art.gameObject.SetActive((Data.keepsakes & (1 << marker.index)) == 0);
        }
        void DrawMarkers()
        {
            markers.Clear(); var parent = new GameObject("Dönüş Yolu · görev ve dinlenme işaretleri").transform; parent.SetParent(game.stage.root, false);
            for (int i = 1; i < 4; i++) Draw(new Vector2(AlmosChapterLayout.Checkpoints[i], AlmosTraversal.Floor), 0, i, "YOL TAŞI", .65f, 1.25f);
            for (int i = 0; i < 3; i++) Draw(new Vector2(AlmosChapterLayout.Investigations[i], AlmosTraversal.Floor), 1, i, i == 0 ? "YAŞAM BELİRTİSİ" : i == 1 ? "YANGIN İZLERİ" : "DOĞUYA UZANAN İZLER", 1.25f, .35f);
            for (int i = 0; i < 4; i++) Draw(AlmosChapterLayout.Keepsakes[i], 2, i, "HATIRA / KAYIT", .4f, .3f);
            void Draw(Vector2 at, int kind, int index, string caption, float width, float height)
            {
                // Etkileşim merkezinde duran karakter yol taşını örtmesin.
                if (kind == 0) at.x -= .95f;
                var sprite = kind == 0 ? ArtLibrary.Props()[7] : kind == 2 ? ArtLibrary.Props()[0] : AlmosArchitecture.Load("limestone-ruin");
                var art = ArtLibrary.Draw(caption, sprite, parent, at + Vector2.up * (kind == 1 ? height * .5f : 0), 55);
                art.transform.localScale = new Vector3(width / art.sprite.bounds.size.x, height / art.sprite.bounds.size.y, 1); markers.Add((art,kind,index));
                var go = new GameObject(caption); go.transform.SetParent(art.transform,false); go.transform.position = at + Vector2.up * (kind == 0 ? 2.9f : height + .35f);
                // Yazı dünya ölçeğinde bağımsızdır; dekor dokusunun ölçeklemesini devralmaz.
                go.transform.SetParent(parent,true); var label = go.AddComponent<TextMesh>(); label.text = caption; label.characterSize = .075f; label.fontSize = 40;
                go.transform.localScale = Vector3.one;
                go.transform.SetParent(art.transform,true);
                label.anchor = TextAnchor.MiddleCenter; label.color = new Color(.75f,.74f,.66f); go.GetComponent<MeshRenderer>().sortingOrder = 56;
            }
        }
        void Update()
        {
            if (!Active) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .08f); visualClock += dt;
            if (Input.GetKeyDown(KeyCode.Tab)) ToggleJournal();
            if (Input.GetKeyDown(KeyCode.Escape)) { if (JournalOpen) CloseJournal(); else game.TogglePause(); }
            if (!game.menu && !game.paused && !Data.complete && !JournalOpen)
            {
                pending.Accumulate(InputFrame.Read()); accumulator += dt * (game.world.effects.slowMotion > 0 ? .3f : 1);
                if (game.world.effects.hitStop <= 0)
                { int steps = 0; while (accumulator >= 1f/120 && steps++ < 12) { Step(1f/120,pending); pending.ConsumeButtons(); accumulator -= 1f/120; } }
                else accumulator = 0;
                game.world.effects.Tick(dt); game.TickCamera(dt);
            }
            else { accumulator = 0; pending = default; }
            // Ayrı kayıt döngüsü normal GameRoot.Update'ını durdurur; pencere değişimini burada izleriz.
            FitViewport(Screen.width, Screen.height);
            game.stage.Tick(game.paused || JournalOpen ? 0 : dt, visualClock, game.gameCamera.transform.position);
            Refresh(); game.hud.Tick(dt); game.hud.Follow(game.gameCamera);
        }
        public void FitViewport(int width, int height) => GameView.Fit(game.gameCamera, width, height);
    }
}
