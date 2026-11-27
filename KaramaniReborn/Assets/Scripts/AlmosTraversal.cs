using System;
using System.Collections.Generic;
using UnityEngine;

namespace KaramaniReborn
{
    // On dokuz ekranlık çevre parkuru; görev sistemi veya Álmos karakter kiti değildir.
    public static class AlmosTraversal
    {
        public const int ScreenCount = 19;
        public const float Length = ScreenCount * (2 * GameView.OrthographicSize * GameView.Aspect), Floor = -2.25f;
        // HD çizim çarpışma gövdesinden uzundur; üst galerideki sıçramada da baş resmi tavana girmez.
        public const float RoofHeight = 9.2f, DoorHeight = 6.8f, GalleryHeight = 3.6f, UpperGalleryHeight = 4.2f;
        public static readonly Vector2[] Gaps = {
            new Vector2(12, 14.2f), new Vector2(50, 52.2f), new Vector2(74, 76.4f),
            new Vector2(108, 110.4f), new Vector2(148, 150.2f), new Vector2(190, 192.6f), new Vector2(213, 215.2f),
            new Vector2(251, 253.4f), new Vector2(280, 282.4f), new Vector2(302, 304.2f), new Vector2(322, 324.2f),
            new Vector2(361, 363.6f), new Vector2(385, 387.4f), new Vector2(422, 424.2f), new Vector2(459, 461.4f),
            new Vector2(484, 486.2f), new Vector2(506, 508.6f), new Vector2(533, 535.2f)
        };
        public static readonly Rect[] Houses = {
            new Rect(43, Floor, 22, RoofHeight), new Rect(137, Floor, 26, RoofHeight),
            new Rect(316, Floor, 32, RoofHeight), new Rect(414, Floor, 26, RoofHeight)
        };
        public static readonly Rect[] Ruins = {
            new Rect(22, Floor, 2, 1.1f), new Rect(37, Floor, 3, 2.8f),
            new Rect(96, Floor, 2, 1.1f), new Rect(113, Floor, 2, 1.6f), new Rect(120, Floor, 2, 1.1f),
            new Rect(131, Floor, 3, 2.8f), new Rect(176, Floor, 2, 1.1f), new Rect(204, Floor, 2, 1.1f),
            new Rect(240, Floor, 2, 1.1f), new Rect(267, Floor, 3, 2.8f), new Rect(292, Floor, 2, 1.1f),
            new Rect(308, Floor, 3, 2.8f), new Rect(352, Floor, 2, 1.6f), new Rect(373, Floor, 2, 1.1f),
            new Rect(408, Floor, 3, 2.8f), new Rect(450, Floor, 2, 1.1f), new Rect(474, Floor, 2, 1.6f),
            new Rect(494, Floor, 2, 1.1f), new Rect(523, Floor, 2, 1.1f)
        };
        public static readonly Vector2[] RecoveryPoints = {
            new Vector2(4, Floor), new Vector2(17, Floor), new Vector2(48.2f, Floor), new Vector2(68, Floor), new Vector2(82, Floor),
            new Vector2(90, Floor), new Vector2(117, Floor), new Vector2(128, Floor), new Vector2(144, Floor),
            new Vector2(167, Floor), new Vector2(182, Floor), new Vector2(199, Floor), new Vector2(221, Floor),
            new Vector2(236, Floor), new Vector2(246, Floor), new Vector2(258, Floor), new Vector2(264, Floor),
            new Vector2(278, Floor), new Vector2(296, Floor), new Vector2(306, Floor), new Vector2(321, Floor),
            new Vector2(350, Floor), new Vector2(369, Floor), new Vector2(380, Floor), new Vector2(397, Floor),
            new Vector2(405, Floor), new Vector2(420, Floor), new Vector2(445, Floor), new Vector2(455, Floor),
            new Vector2(468, Floor), new Vector2(480, Floor), new Vector2(491, Floor), new Vector2(500, Floor),
            new Vector2(516, Floor), new Vector2(530, Floor), new Vector2(542, Floor)
        };

        public static void Configure(ZoneDefinition zone)
        {
            zone.length = Length; zone.floor = Floor; zone.cameraMinX = -7.5f; zone.cameraMaxX = Length + 3.5f;
            var surfaces = new List<Surface>(); var walls = new List<Rect>();
            float left = -8;
            foreach (var gap in Gaps) { surfaces.Add(new Surface(left, gap.x, Floor, 6)); left = gap.y; }
            surfaces.Add(new Surface(left, Length + 4, Floor, 6));
            foreach (var ruin in Ruins)
            {
                walls.Add(ruin); surfaces.Add(new Surface(ruin.xMin, ruin.xMax, ruin.yMax, ruin.height, true));
            }
            surfaces.AddRange(new[] {
                // Duvar kalıntısına bağlı galeri evin içinde ikinci bir ileri rota oluşturur.
                new Surface(40, 46, Floor + 2.8f, .35f, true, true),
                new Surface(48.5f, 52.5f, Floor + GalleryHeight, .35f, true, true),
                new Surface(54, 58, Floor + GalleryHeight, .35f, true, true),
                new Surface(59, 63, Floor + UpperGalleryHeight, .35f, true, true),
                new Surface(64, 66, Floor + GalleryHeight, .35f, true, true),
                // Atölyenin giriş istinat duvarı ve döşemesi ikinci ileri galeriye bağlanır.
                new Surface(134, 140, Floor + 2.8f, .35f, true, true),
                new Surface(142.5f, 146.5f, Floor + GalleryHeight, .35f, true, true),
                new Surface(147, 152, Floor + GalleryHeight, .35f, true, true),
                new Surface(153.5f, 157.5f, Floor + UpperGalleryHeight, .35f, true, true),
                new Surface(159, 164, Floor + GalleryHeight, .35f, true, true),
                // Açık taş geçidin istinat galerisi; alt yol kırık su ağzından ilerler.
                new Surface(270, 276, Floor + 2.8f, .35f, true, true),
                new Surface(278.5f, 283, Floor + GalleryHeight, .35f, true, true),
                new Surface(284.5f, 289, Floor + GalleryHeight, .35f, true, true),
                // Uzun deponun döşemesi: alt mahzen açıklığı üst yoldan da geçilebilir.
                new Surface(311, 317, Floor + 2.8f, .35f, true, true),
                new Surface(319.5f, 325, Floor + GalleryHeight, .35f, true, true),
                new Surface(326.5f, 330.5f, Floor + GalleryHeight, .35f, true, true),
                new Surface(332, 336, Floor + UpperGalleryHeight, .35f, true, true),
                new Surface(337.5f, 342.5f, Floor + GalleryHeight, .35f, true, true),
                new Surface(344, 349, Floor + GalleryHeight, .35f, true, true),
                // Geçit yapısı aynı malzemeyi daha kısa bir iç mekâna bağlar.
                new Surface(411, 417, Floor + 2.8f, .35f, true, true),
                new Surface(419.5f, 425, Floor + GalleryHeight, .35f, true, true),
                new Surface(426.5f, 430.5f, Floor + GalleryHeight, .35f, true, true),
                new Surface(432, 436, Floor + UpperGalleryHeight, .35f, true, true),
                new Surface(437.5f, 442, Floor + GalleryHeight, .35f, true, true)
            });
            foreach (var house in Houses)
            {
                walls.Add(new Rect(house.xMin, house.yMax, house.width, .55f));
                walls.Add(new Rect(house.xMin, Floor + DoorHeight, .65f, RoofHeight - DoorHeight));
                walls.Add(new Rect(house.xMax - .65f, Floor + DoorHeight, .65f, RoofHeight - DoorHeight));
                surfaces.Add(new Surface(house.xMin, house.xMax, house.yMax + .55f, .55f, true));
            }
            zone.surfaces = surfaces.ToArray(); zone.walls = walls.ToArray();
        }

        public static bool Inside(Vector2 point)
        {
            foreach (var house in Houses) if (point.x >= house.xMin && point.x < house.xMax && point.y < house.yMax) return true;
            return false;
        }
        public static string Area(Vector2 point) => Inside(point) ? (point.x < 100 ? "YANMIŞ EV · İÇ MEKÂN" : point.x < 200 ? "YIKIK ATÖLYE · İÇ MEKÂN" : point.x < 400 ? "TERK EDİLMİŞ DEPO · İÇ MEKÂN" : "GEÇİT YAPISI · İÇ MEKÂN")
            : point.x < 32 ? "KASABA GİRİŞİ · AÇIK ALAN" : point.x < 43 ? "YIKINTILI SOKAK · AÇIK ALAN"
            : point.x < 86.4f ? "AVLU · AÇIK ALAN" : point.x < 128 ? "YIKILMIŞ PAZAR · AÇIK ALAN"
            : point.x < 174 ? "ATÖLYE AVLUSU · AÇIK ALAN" : point.x < 230.4f ? "DIŞ SU YOLU · AÇIK ALAN"
            : point.x < 288 ? "TAŞ GEÇİT · AÇIK ALAN" : point.x < 350 ? "DEPO SOKAĞI · AÇIK ALAN"
            : point.x < 403 ? "YIKIK SU KEMERİ · AÇIK ALAN" : point.x < 461.4f ? "GEÇİT AVLUSU · AÇIK ALAN"
            : point.x < 518.4f ? "SURLARIN ETEĞİ · AÇIK ALAN" : "DOĞU ÇIKIŞI · AÇIK ALAN";

        public static bool Safe(ZoneDefinition zone, Vector2 point)
        {
            bool support = false;
            foreach (var s in zone.surfaces)
                if (!s.oneWay && !s.crumble && point.x >= s.left + .6f && point.x <= s.right - .6f && Mathf.Abs(point.y - s.y) < .02f) support = true;
            var body = new Rect(point.x - KinematicMotor.BodyHalf, point.y + .01f, KinematicMotor.BodyHalf * 2, 1.74f);
            foreach (var wall in zone.walls) if (wall.Overlaps(body)) return false;
            return support;
        }

        public static void Draw(ZoneDefinition zone, Transform parent) => AlmosArchitecture.Draw(zone, parent);
    }

    // Denemenin yalnız bellekte tutulan ilerleyişi. Aynı Step yerel oynanışta ve motor testlerinde kullanılır.
    public sealed class AlmosTraversalProgress
    {
        public int RecoveryIndex { get; private set; }
        public int Falls { get; private set; }
        public bool Finished { get; private set; }
        public void Step(GameWorld world, float dt, InputFrame input, bool almosActions = false)
        {
            var a = world.player;
            var movement = new InputFrame { move = input.move, jump = input.jump && (a.grounded || a.coyote > 0 || a.state == ActionState.Hang), jumpHeld = input.jumpHeld, up = input.up, down = input.down, slow = input.slow };
            if (almosActions && a.IsAlmos)
            { movement.light = input.light; movement.block = input.block; movement.dodge = input.dodge; movement.interact = input.interact; }
            if (a.grounded)
                foreach (var wall in world.zone.walls)
                    if (a.position.x >= wall.xMin && a.position.x <= wall.xMax && Mathf.Abs(a.position.y - wall.yMax) < .02f)
                        movement.down = false; // Taş yıkıntı/çatıdan tek yönlü ahşap platform gibi aşağı geçilmez.
            world.Simulate(dt, movement, false); world.transitionRequested = false;
            a.position.x = Mathf.Clamp(a.position.x, -5, AlmosTraversal.Length);
            if (a.position.y < AlmosTraversal.Floor - 2.5f || a.Dead)
            {
                var point = AlmosTraversal.RecoveryPoints[RecoveryIndex];
                if (!AlmosTraversal.Safe(world.zone, point)) throw new InvalidOperationException("Álmos denemesinde güvenli dönüş noktası geçersiz");
                a.position = point; a.velocity = Vector2.zero; a.Enter(ActionState.Idle); a.grounded = true;
                a.health = Mathf.Max(1, a.health - 25); a.invincible = .8f;
                a.jumpBuffer = a.coyote = a.grabCooldown = a.dropTimer = a.skid = a.airFlip = a.pushTime = a.pushSpeed = 0;
                a.ledge = a.climbFrom = Vector2.zero; a.rope = -1; a.view.ResetContacts();
                a.view.Render(a, 0, world.clock);
                Falls++; world.Notify("DÜŞÜŞ · Son güvenli noktaya döndün.");
            }
            if (a.grounded && !a.Locked)
                for (int i = RecoveryIndex + 1; i < AlmosTraversal.RecoveryPoints.Length; i++)
                    if (Mathf.Abs(a.position.x - AlmosTraversal.RecoveryPoints[i].x) < .7f && Mathf.Abs(a.position.y - AlmosTraversal.Floor) < .02f)
                    { RecoveryIndex = i; world.Notify("GÜVENLİ NOKTA · Düşüşte buraya dönersin."); }
            if (a.grounded && a.position.x >= AlmosTraversal.Length - 2)
            { if (!Finished) world.Notify("PARKUR TAMAMLANDI · Bu alan bir çevre denemesidir."); Finished = true; }
        }
    }
}
