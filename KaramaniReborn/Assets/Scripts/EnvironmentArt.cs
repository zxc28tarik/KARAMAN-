using System;
using System.Collections.Generic;
using UnityEngine;

namespace KaramaniReborn
{
    // Uzak resim ve fiziksel zemine hizalanan modüller. Eski bölgeler null ayarla aynı yolu kullanır.
    public sealed class EnvironmentArt
    {
        public readonly string backgroundPath, groundPath;
        public readonly float moduleWidth, backgroundParallax;
        public readonly bool customPlatforms;
        static readonly Dictionary<string, Sprite> grounds = new();

        public EnvironmentArt(string backgroundPath, string groundPath, float moduleWidth = 18, float backgroundParallax = .04f, bool customPlatforms = false)
        {
            if (string.IsNullOrEmpty(backgroundPath) || string.IsNullOrEmpty(groundPath)) throw new ArgumentException("Çevre resim yolları gerekli");
            if (moduleWidth <= PixelPipeline.PixelSize || backgroundParallax < 0 || backgroundParallax > 1) throw new ArgumentOutOfRangeException(nameof(moduleWidth));
            this.backgroundPath = backgroundPath; this.groundPath = groundPath;
            this.moduleWidth = moduleWidth; this.backgroundParallax = backgroundParallax;
            this.customPlatforms = customPlatforms;
        }

        public Sprite Ground()
        {
            if (grounds.TryGetValue(groundPath, out var cached)) return cached;
            var texture = Resources.Load<Texture2D>(groundPath);
            if (!texture) throw new InvalidOperationException("Çevre zemini eksik: " + groundPath);
            // Yalnız sprite dikdörtgeni: özgün PNG/pikseller yeniden yazılmaz veya örneklenmez.
            var pixels = texture.GetPixels32();
            int left = texture.width, bottom = texture.height, right = -1, top = -1;
            for (int y = 0; y < texture.height; y++)
                for (int x = 0; x < texture.width; x++)
                    if (pixels[y * texture.width + x].a > 8)
                    { left = Math.Min(left, x); right = Math.Max(right, x); bottom = Math.Min(bottom, y); top = Math.Max(top, y); }
            if (right < left) throw new InvalidOperationException("Çevre zemini tamamen saydam: " + groundPath);
            var sprite = Sprite.Create(texture, Rect.MinMaxRect(left, bottom, right + 1, top + 1), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
            sprite.name = groundPath; grounds.Add(groundPath, sprite); return sprite;
        }
    }
}
