using System;
using System.Collections.Generic;
using UnityEngine;

namespace KaramaniReborn
{
    public sealed partial class RoomMap
    {
        public const float PlayerHeight = 1.75f, SafeMargin = .3f;
        // Geçit varışından farklı olarak kayıt noktası başı tavandan dışarı taşıyamaz (T-019 kuralı).
        public static bool CheckpointSafe(Room room, Vector2 at, ICollection<string> fallen = null) => room != null &&
            at.y + PlayerHeight <= room.bounds.yMax - WallInset + .001f && BodyClear(room, at) &&
            TrySafeGround(room, at, fallen, true, out _, KinematicMotor.BodyHalf);
        static bool Finite(Vector2 p) => !(float.IsNaN(p.x) || float.IsInfinity(p.x) || float.IsNaN(p.y) || float.IsInfinity(p.y));

        // Ayak değil, tüm gövde sığmalı. Üst geçitte başın açık aralıktan geçmesine izin verilir.
        public static bool BodyClear(Room r, Vector2 at)
        {
            if (r == null || !Finite(at)) return false;
            float half = KinematicMotor.BodyHalf; var b = r.bounds;
            if (at.x - half < b.xMin + WallInset - .001f || at.x + half > b.xMax - WallInset + .001f || at.y < b.yMin - .001f || at.y >= b.yMax) return false;
            if (at.y + PlayerHeight > b.yMax - WallInset)
            {
                bool opening = false;
                foreach (var e in r.exits) opening |= e.side == ExitSide.U && at.x - half >= e.from && at.x + half <= e.to;
                if (!opening) return false;
            }
            var body = Rect.MinMaxRect(at.x - half, at.y + .01f, at.x + half, at.y + PlayerHeight);
            foreach (var wall in r.walls) if (wall.Overlaps(body)) return false;
            return true;
        }

        public static bool TrySafeGround(Room r, Vector2 at, ICollection<string> fallen, bool exact, out Vector2 ground, float margin = SafeMargin)
        {
            ground = default; if (r == null || !Finite(at)) return false;
            float best = float.NegativeInfinity;
            void Test(float left, float right, float y)
            {
                var point = new Vector2(at.x, y);
                if (at.x < left + margin - .001f || at.x > right - margin + .001f || y > at.y + .05f || exact && Mathf.Abs(y - at.y) > .02f || !BodyClear(r, point)) return;
                best = Mathf.Max(best, y);
            }
            for (int i = 0; i < r.surfaces.Length; i++)
            {
                var s = r.surfaces[i];
                if (!s.crumble && !(fallen?.Contains(r.SurfaceKey(i)) ?? false)) Test(s.left, s.right, s.y);
            }
            foreach (var wall in r.walls) Test(wall.xMin, wall.xMax, wall.yMax);
            if (float.IsNegativeInfinity(best)) return false;
            ground = new Vector2(at.x, best); return true;
        }

        // Giriş bir uçurumun üstündeyse aynı odanın en yakın kalıcı zemini kurtarma noktasıdır.
        public static bool FindSafeGround(Room r, Vector2 at, ICollection<string> fallen, out Vector2 ground)
        {
            if (TrySafeGround(r, at, fallen, false, out ground)) return true;
            Vector2 best = default; float score = float.PositiveInfinity;
            foreach (var s in Ledges(r, true))
            {
                float lo = Mathf.Max(s.left + SafeMargin, r.bounds.xMin + WallInset + KinematicMotor.BodyHalf);
                float hi = Mathf.Min(s.right - SafeMargin, r.bounds.xMax - WallInset - KinematicMotor.BodyHalf);
                if (lo > hi) continue;
                var candidate = new Vector2(Mathf.Clamp(at.x, lo, hi), s.y);
                if (!TrySafeGround(r, candidate, fallen, true, out var safe)) continue;
                float distance = (safe - at).sqrMagnitude;
                if (distance < score) { score = distance; best = safe; }
            }
            ground = best; return !float.IsPositiveInfinity(score);
        }

        // Aynı taban yüzeyinin iki yanını iç duvar üzerinden birbirine bağlı sayma.
        static List<Surface> NavigationLedges(Room r, bool withoutCrumbles)
        {
            var result = new List<Surface>();
            foreach (var s in Ledges(r, withoutCrumbles))
            {
                var pieces = new List<Surface> { s };
                foreach (var wall in r.walls)
                {
                    if (wall.yMax <= s.y + .01f || wall.yMin >= s.y + PlayerHeight) continue;
                    var next = new List<Surface>();
                    foreach (var piece in pieces)
                    {
                        if (piece.right <= wall.xMin || piece.left >= wall.xMax) { next.Add(piece); continue; }
                        var left = piece; left.right = Mathf.Min(piece.right, wall.xMin - KinematicMotor.BodyHalf);
                        var right = piece; right.left = Mathf.Max(piece.left, wall.xMax + KinematicMotor.BodyHalf);
                        if (left.right > left.left) next.Add(left);
                        if (right.right > right.left) next.Add(right);
                    }
                    pieces = next;
                }
                result.AddRange(pieces);
            }
            return result;
        }

        static bool ClearLine(Room r, Vector2 from, Vector2 to)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / .1f));
            for (int i = 0; i <= steps; i++) if (!BodyClear(r, Vector2.Lerp(from, to, (float)i / steps))) return false;
            return true;
        }

        // İç engeller varsa salt parabol erimi yetmez: aynı motorla farklı kalkış/iniş noktalarını sına.
        public static bool CanJump(Room r, Surface a, Surface b)
        {
            if (!CanJump(a, b)) return false;
            if (r.walls.Length == 0) return true;
            var geometry = new ZoneDefinition { rooms = new RoomMap(), surfaces = Ledges(r, false).ToArray(), walls = r.walls };
            float Point(Surface s, float x) => Mathf.Clamp(x, s.left + Mathf.Min(.1f, (s.right - s.left) * .25f), s.right - Mathf.Min(.1f, (s.right - s.left) * .25f));
            foreach (float target in new[] { Point(b, a.left), (b.left + b.right) * .5f, Point(b, a.right) })
                foreach (float start in new[] { Point(a, target), (a.left + a.right) * .5f })
                {
                    if (!BodyClear(r, new Vector2(start, a.y))) continue;
                    var actor = new Actor { position = new Vector2(start, a.y), velocity = new Vector2(0, JumpSpeed), grounded = false };
                    bool twice = b.doubleJump && (b.y - a.y > MaxStep || Mathf.Max(b.left - a.right, a.left - b.right) > SingleReach(b.y - a.y));
                    for (int i = 0; i < 300; i++)
                    {
                        if (twice && actor.velocity.y <= 0) { actor.velocity.y = AirJumpSpeed; twice = false; }
                        actor.velocity.x = Mathf.Clamp((target - actor.position.x) * 120, -RunSpeed * ReachMargin, RunSpeed * ReachMargin);
                        KinematicMotor.Step(actor, geometry, 1f / 120);
                        if (!BodyClear(r, actor.position)) break;
                        if (actor.grounded)
                        {
                            if (Mathf.Abs(actor.position.y - b.y) < .05f && actor.position.x >= b.left && actor.position.x <= b.right) return true;
                            break;
                        }
                        if (!r.bounds.Contains(actor.position)) break;
                    }
                }
            return false;
        }
    }
}
