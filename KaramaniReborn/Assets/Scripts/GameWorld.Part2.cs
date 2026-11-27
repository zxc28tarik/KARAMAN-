using System.Collections.Generic;
using UnityEngine;

namespace KaramaniReborn
{
    // 2. kısmın bölüm yapısı (Docs/specs/2026-10-12-goblin-part2-design.md §8.1): Yağma Yolu'nun dalgaları, Sisli Koru'nun yem
    // Bıçakçıları ve mağaranın finali (Kara Diş ölünce yolculuk tamamlanır)
    public sealed partial class GameWorld
    {
        public const float WaveDelay = 1.2f;
        // Yem: öne geçip bekleme mesafesi (7-9 arası), yeniden koşma mesafesi, koşu hızı (oyuncudan hızlı), mağara ağzı
        public const float BaitLead = 8, BaitFlee = 4, BaitSpeed = 5.2f, BaitMouth = 54;
        // Kara Diş düştükten sonra yolculuğun tamamlanmasına kadar (ölümü görülsün)
        public const float FinaleDelay = 2;

        // ---------- Yağma Yolu: dalgalar ----------
        // Sonraki dalgalar: tür ve geldiği yan (-1 ekranın sol kenarı, +1 sağ kenarı). 1. dalga Layout(4)'tedir
        static readonly (EnemyRole role, int side)[][] LaterWaves =
        {
            new[] { (EnemyRole.Bicakci, -1), (EnemyRole.Comlekci, -1), (EnemyRole.Bicakci, 1), (EnemyRole.Kaba, 1) },
        };
        public bool WaveZone => zone.index == 4 && zone.rooms == null;
        // Şimdiki dalga (0: ilk dalga) ve onun düşmanları
        public int wave;
        public int WaveCount => LaterWaves.Length + 1;
        public readonly List<Actor> waveMembers = new();
        float waveTimer = -1;
        public bool WaveDead => waveMembers.Count > 0 && waveMembers.TrueForAll(a => a.Dead);
        // Son dalga da öldü: yolun sonundaki kapı açılır
        public bool WavesDone => wave >= LaterWaves.Length && WaveDead;

        void TickWaves(float dt)
        {
            if (wave >= LaterWaves.Length || !WaveDead) return;
            if (waveTimer < 0) { waveTimer = WaveDelay; return; }
            waveTimer -= dt;
            if (waveTimer > 0) return;
            waveTimer = -1; SpawnWave(LaterWaves[wave]); wave++;
            Notify(wave == LaterWaves.Length ? "SON DALGA · Goblinler iki yandan geliyor" : "YENİ DALGA · Goblinler iki yandan geliyor");
        }

        // Dalga ekranın iki kenarında, sağlam zeminde doğar (kamera oyuncuyu izler; bölümün görünen sınırları -7.5 … 60.5)
        void SpawnWave((EnemyRole role, int side)[] list)
        {
            float half = GameView.OrthographicSize * GameView.Aspect;
            float camera = Mathf.Clamp(player.position.x + player.face * 1.2f, -7.5f + half, 60.5f - half);
            waveMembers.Clear(); int left = 0, right = 0;
            foreach (var (role, side) in list)
            {
                float edge = side < 0 ? camera - half + 1.2f + 1.4f * left++ : camera + half - 1.2f - 1.4f * right++;
                var at = StandableNear(edge);
                var a = Spawn(at.x, at.y, role); a.face = player.position.x > at.x ? 1 : -1; a.intentTime = .6f;
                waveMembers.Add(a);
            }
        }

        // x'e en yakın sağlam (tek yönlü olmayan) zemin noktası; oyuncuya doğru aranır
        public Vector2 StandableNear(float x)
        {
            x = Mathf.Clamp(x, -6, zone.length + 2);
            float toward = player.position.x >= x ? 1 : -1;
            for (int i = 0; i <= 200; i++)
            {
                float probe = x + toward * i * .2f;
                foreach (var s in zone.surfaces) if (!s.oneWay && probe >= s.left + .4f && probe <= s.right - .4f) return new Vector2(probe, s.y);
            }
            return new Vector2(x, zone.floor);
        }

        // ---------- Sisli Koru: yem Bıçakçılar ----------
        // Bir kez vurur (ya da vurulur), sonra koşar. Kendi hareketini yürüttüyse true; sendeleme ve saldırı olağan akışta kalır
        bool TickBait(Actor a, float dt)
        {
            if (a.baitStage == 0)
            {
                if (a.attack != null) a.baitStruck = true;
                if (a.Locked || !(a.baitStruck || a.health < a.maxHealth)) return false;
                a.baitStage = 1;
            }
            if (a.Locked) return false;
            float ahead = a.position.x - player.position.x;
            if (a.baitStage == 1 && ahead >= BaitLead) a.baitStage = 2;
            else if (a.baitStage == 2 && ahead < BaitFlee) a.baitStage = 1;
            float vx = a.baitStage == 1 ? BaitSpeed : 0;
            // Silahı elinde: koşarken önüne, beklerken oyuncuya bakar (panik yok)
            a.face = a.baitStage == 1 ? 1 : player.position.x > a.position.x ? 1 : -1;
            a.state = vx != 0 ? ActionState.Move : ActionState.Idle;
            if (vx != 0 && a.grounded && !GroundAhead(a, .34f)) { a.velocity.y = 8.4f; a.grounded = false; a.view.ResetContacts(); }
            a.velocity.x = Mathf.MoveTowards(a.velocity.x, vx, dt * 24);
            KinematicMotor.Step(a, zone, dt);
            if (a.position.x >= BaitMouth) a.despawn = true;   // mağaraya girdi
            return true;
        }

        // ---------- Mağara: final ----------
        float finaleTimer = -1;

        void Finale(Actor target)
        {
            if (room == null || zone.rooms.finale == null || target.spawnId != zone.rooms.finale) return;
            finaleTimer = FinaleDelay;
            Notify(EnemyProfile.For(target.role).title + " yenildi. Çatlak Kaya düştü.");
        }

        void TickFinale(float dt)
        {
            if (finaleTimer < 0) return;
            finaleTimer -= dt;
            if (finaleTimer <= 0) { finaleTimer = -1; transitionRequested = true; }
        }
    }
}
