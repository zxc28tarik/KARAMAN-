using UnityEngine;

namespace KaramaniReborn
{
    // Bütün karakterin görsel süzülmesi; motor ayağı zeminde ve yerçekimi aktiftir.
    public static class AlmosPresentation
    {
        public static void Gesture(Actor a, string clip, float seconds)
        { a.visualClip = clip; a.visualSeconds = a.visualDuration = seconds; }

        public static InputFrame Filter(Actor a, InputFrame input)
        {
            if (!a.IsAlmos) return input;
            // Çizim entegrasyonu tanımlanmamış büyü, kılıç, kurt veya iksir eklemez.
            input.heavy = input.shoot = input.spirit = input.heal = false;
            if (input.interact && a.grounded && !a.Locked)
                Gesture(a, input.down ? "inspect" : "interact", .9f);
            if (Mathf.Abs(input.move) > .01f || input.light || input.dodge || input.jump || a.Locked)
                a.visualSeconds = 0;
            input.interact = false;
            if (a.visualSeconds > 0 && a.visualClip is "inspect" or "interact") { input.move = 0; input.block = false; }
            // Álmos görseli tek sıçramayla denenir; Karamani taklası uygulanmaz.
            if (!a.grounded && a.coyote <= 0) input.jump = false;
            return input;
        }

        public static void Clearance(Actor a, ZoneDefinition zone)
        {
            if (!a.IsAlmos) return;
            float limit = .2f;
            foreach (var s in zone.surfaces)
                if (a.position.x > s.left - .3f && a.position.x < s.right + .3f && s.y - a.position.y > 2)
                    limit = Mathf.Min(limit, s.y - (s.wood ? .85f : s.thickness) - a.position.y - 2.58f - .09f);
            foreach (var wall in zone.walls)
                if (a.position.x > wall.xMin - .3f && a.position.x < wall.xMax + .3f && wall.yMin - a.position.y > 2)
                    limit = Mathf.Min(limit, wall.yMin - a.position.y - 2.58f - .09f);
            a.hoverLimit = Mathf.Max(0, limit);
        }
    }
}
