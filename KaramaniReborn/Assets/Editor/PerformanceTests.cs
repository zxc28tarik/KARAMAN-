using System;
using UnityEngine;

namespace KaramaniReborn.Editor
{
    static class PerformanceTests
    {
        // Yeni Karamani atlasının Unity içe aktarımından dört renk örneği ve önceki Windows koşusunun dört arka planı.
        static readonly string[] Golden = {
            "grade-0:9CEF1820FA57E4AC22CB14AF00EDA5CE3AF9F736E520363273A5A74161F56E63",
            "background-0:6E596930AE4F2C26631210189FF052AD2680E9975A717D473747917F55646087",
            "grade-1:C08FA0279FC6E137BF4243A764E5EB05DCB5EA19CCEAB77282660F182BCCF135",
            "background-1:0CF01F72D0D99745D48E9EA41CE9314B638C218778F8537B04A5B87049E0BE57",
            "grade-2:68EDF2BFA356111C3E60B34BA27A6705DEE396CD9AE5D6EA0E017A2B40591DD9",
            "background-2:36F3DD00391CFCA4AD2F7CA38AA5D7C55E3C3D6C42BC45837F7A27845510D2A9",
            "grade-3:6AB800BFF4411818A989724BC7448D74DD0094964B6D5F27D50CC198CA60261B",
            "background-3:1534543105A916B10EAEC319B1CEC54E16D98CE0A2D758E37289A4F4E02FF01C"
        };
        public static void Verify(GameRoot root)
        {
            var fingerprints = RuntimePerformance.Fingerprints();
            EnemyTests.Assert(string.Join("\n", fingerprints) == string.Join("\n", Golden), "Parallel grading and background filter preserve baseline pixel bytes");
            int sampling = root.pixels.WorldSampling; var world = root.world; float health = world.player.health;
            var pixel = root.pixels.pixelTarget; float aspect = root.gameCamera.aspect;
            try
            {
                root.pixels.SetSampling(4); root.hud.RefreshQuality();
                for (int i = 0; i < 3; i++)
                {
                    root.ToggleQuality();
                    EnemyTests.Assert(root.pixels.WorldSampling == 2 && root.pixels.worldTarget.width == (PixelPipeline.Width + 2 * PixelPipeline.Margin) * 2, "Balanced uses half-sized source render");
                    root.pixels.Render();
                    if (i == 0) ArtValidation.Capture(root.gameCamera, "Review/performance/quality-balanced.png");
                    root.ToggleQuality();
                    EnemyTests.Assert(root.pixels.WorldSampling == 4 && root.pixels.worldTarget.width == (PixelPipeline.Width + 2 * PixelPipeline.Margin) * 4, "High restores original render size");
                    root.pixels.Render();
                    if (i == 0) ArtValidation.Capture(root.gameCamera, "Review/performance/quality-high.png");
                    EnemyTests.Assert(root.pixels.pixelTarget == pixel && root.world == world && world.player.health == health && root.gameCamera.aspect == aspect && world.player.view.ScalePreserved, "Quality switch preserves720x540 output,4:3 framing, gameplay and HD scale");
                }
                bool rejected = false; try { root.pixels.SetSampling(3); } catch (ArgumentOutOfRangeException) { rejected = true; }
                EnemyTests.Assert(rejected && root.pixels.WorldSampling == 4, "Unsupported sampling cannot mutate pipeline");
            }
            finally { root.pixels.SetSampling(sampling); root.hud.RefreshQuality(); }
            Debug.Log("KARAMANI_PERF_REGRESSION_PASS · 8 baseline pixel hashes; 3 real render-quality round trips; geometry/gameplay/HD preserved");
        }
    }
}
