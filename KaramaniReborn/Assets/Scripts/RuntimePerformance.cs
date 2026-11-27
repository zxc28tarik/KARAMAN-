using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.Profiling;
using Unity.Profiling;
using Debug = UnityEngine.Debug;

namespace KaramaniReborn
{
    // Yalnız --karamani-perf: gerçek Windows/D3D çizimi, 2x120Hz adım/kare, kayıt I/O yok.
    public sealed class RuntimePerformance : MonoBehaviour
    {
        public GameRoot game;
        public double initialLoadMs;
        public static double GradeMs, BackgroundMs, MenuMs;
        const int Warmup = 90, Samples = 300;
        const float Dt = 1f / 60;
        string output; int scenario = -1, frame, loadStage, loadWait; bool finished, loading, visible;
        readonly int[] loadZones = { 1, 2, 3, 5, 6, 0, 1, 0, 6 };
        Actor boss; readonly FrameTiming[] timing = new FrameTiming[1];
        readonly List<Result> results = new(); readonly List<LoadResult> loads = new();
        readonly double[] frames = new double[Samples], simulation = new double[Samples], hud = new double[Samples], scenery = new double[Samples], alloc = new double[Samples], gpu = new double[Samples];
        int gpuSamples, startGc, startRenders; long startMemory; double lastSimulation, lastHud, lastScenery, lastAlloc;
        ProfilerRecorder allocatedRecorder; bool threadAllocationSupported;
        bool allocationObserved; byte[] allocationProbe;
        RenderTexture target; Texture2D fencePixel;
        readonly double[] render = new double[Samples]; double lastRender;
        readonly double[] canvas = new double[Samples], submit = new double[Samples], readback = new double[Samples];
        double lastCanvas, lastSubmit, lastReadback;
        static long Stamp() => Stopwatch.GetTimestamp();
        static double Ms(long start) => (Stamp() - start) * 1000.0 / Stopwatch.Frequency;
        [Serializable] public sealed class Stats { public double median, p95, max, mean; }
        [Serializable] public sealed class Result
        {
            public string name; public int width, height, enemies, samples, gpuSamples, gcCollections, renderCount;
            public bool allocationAvailable;
            public Stats frameMs, simulationMs, hudMs, sceneryMs, workAllocatedBytes, gpuMs, renderAndSyncMs, canvasMs, submitMs, readbackMs;
            public long memoryBytes, memoryDeltaBytes;
        }
        [Serializable] public sealed class LoadResult { public string name; public double ms, gradeMs, backgroundMs, menuMs; public long allocatedBytes; }
        [Serializable] sealed class Report
        {
            public string device, cpu, graphicsApi, unity, os, protocol, renderMode;
            public int systemMemoryMb, graphicsMemoryMb, warmup, samples, worldSampling;
            public double initialLoadMs, totalGradeMs, totalBackgroundMs, totalMenuMs; public Result[] results; public LoadResult[] loads;
            public string[] pixelFingerprints;
        }
        static Stats Summarize(double[] values, int count = Samples)
        {
            var copy = new double[count]; Array.Copy(values, copy, count); Array.Sort(copy);
            double sum = 0; foreach (var v in copy) sum += v;
            return new Stats { median = copy[count / 2], p95 = copy[Math.Min(count - 1, (int)Math.Ceiling(count * .95) - 1)], max = copy[count - 1], mean = sum / count };
        }
        void Start()
        {
            var args = Environment.GetCommandLineArgs(); int at = Array.IndexOf(args, "--karamani-output");
            output = at >= 0 && at + 1 < args.Length ? Path.GetFullPath(args[at + 1]) : Path.GetFullPath(Path.Combine(Application.dataPath, "../../Review/performance"));
            Directory.CreateDirectory(output); game.reviewMode = true; Application.runInBackground = true;
            visible = Array.IndexOf(args, "--karamani-visible-perf") >= 0;
            if (Array.IndexOf(args, "--karamani-balanced") >= 0) game.pixels.SetSampling(2);
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; AudioListener.volume = 0;
            long before = GC.GetAllocatedBytesForCurrentThread(); var probe = new byte[4096];
            threadAllocationSupported = GC.GetAllocatedBytesForCurrentThread() > before; GC.KeepAlive(probe);
            allocatedRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
            game.gameCamera.enabled = game.marginCamera.enabled = visible;
            fencePixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            Next();
        }
        void MeasureLoad(string name, Action action)
        {
            long bytes = GC.GetAllocatedBytesForCurrentThread(), time = Stamp(); double g = GradeMs, b = BackgroundMs, m = MenuMs; action();
            loads.Add(new LoadResult { name = name, ms = Ms(time), allocatedBytes = threadAllocationSupported ? GC.GetAllocatedBytesForCurrentThread() - bytes : -1, gradeMs = GradeMs - g, backgroundMs = BackgroundMs - b, menuMs = MenuMs - m });
        }
        void Next()
        {
            scenario++; frame = 0; gpuSamples = 0; boss = null;
            if (scenario >= 9) { loading = true; return; }
            int width = scenario == 8 ? 1920 : 1280, height = scenario == 8 ? 1080 : 720;
            Screen.SetResolution(width, height, FullScreenMode.Windowed); GameView.Fit(game.gameCamera, width, height);
            if (target) { game.gameCamera.targetTexture = game.marginCamera.targetTexture = null; target.Release(); Destroy(target); }
            if (!visible) { target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32); target.Create(); game.gameCamera.targetTexture = game.marginCamera.targetTexture = target; }
            MeasureLoad("scenario-" + scenario + "-zone", () => game.LoadZone(scenario == 6 ? 5 : scenario == 7 ? 6 : 0, true));
            var w = game.world; var pl = w.player;
            foreach (var e in w.enemies) e.view.Destroy(); w.enemies.Clear();
            pl.position = new Vector2(36, w.zone.floor); pl.maxHealth = pl.health = 99999; pl.view.ResetContacts();
            int count = scenario switch { 1 => 8, 2 => 16, 3 => 24, 4 => 32, 5 => 12, 6 => 16, _ => 0 };
            for (int i = 0; i < count; i++)
            {
                var role = scenario == 5 ? EnemyRole.ZehirliOkcu : scenario == 6 ? EnemyRole.Bicakci : i % 3 == 0 ? EnemyRole.Spearman : EnemyRole.Nefer;
                var e = w.Spawn(36 + (i % 2 == 0 ? 1 : -1) * (2 + i % 6 * .7f), w.zone.floor, role);
                e.health = e.maxHealth = 99999; e.intentTime = scenario == 6 ? 999 : 0;
            }
            if (scenario == 5)
            {
                boss = w.Spawn(40, w.zone.floor, EnemyRole.KaraDis, true); boss.health = boss.maxHealth = 99999; boss.phase = 2; boss.intentTime = 0;
            }
            if (scenario == 6)
            {
                w.zone.surfaces = new[] { new Surface(-8, 11.8f, w.zone.floor), new Surface(17.8f, 61, w.zone.floor) };
                pl.position.x = 20;
                foreach (var e in w.enemies) { e.position.x = 11.6f; e.face = 1; }
            }
            if (scenario == 7)
            {
                var room = w.zone.rooms.Find("r2_taht");
                MeasureLoad("room-enter-throne", () => w.MoveToRoom(room.id, new Vector2(room.bounds.xMin + 6, room.bounds.yMin)));
            }
            game.chapterTime = 0; game.TickCamera(0, true); game.hud.Tick(0);
            Debug.Log("KARAMANI_PERF_SCENARIO_START " + scenario);
        }
        void Update()
        {
            if (finished) return;
            try
            {
                if (loading)
                {
                    // Eski Unity nesneleri kare sonunda bırakılır; yükleme ölçümleri arasında üç gerçek çizim karesi.
                    if (loadWait-- > 0) { RenderFrame(); return; }
                    if (loadStage < loadZones.Length) { int z = loadZones[loadStage++]; MeasureLoad("zone-load-" + z, () => game.LoadZone(z, true)); loadWait = 3; return; }
                    int region = loadStage++ - loadZones.Length;
                    if (region < game.world.zone.rooms.regions.Length) { var r = game.world.zone.rooms.regions[region]; MeasureLoad("region-" + r.name, () => game.world.MoveToRoom(r.entry, r.at)); loadWait = 3; return; }
                    Finish(); return;
                }
                // Önceki kare süresi ve aynı kareye ait iş zamanları eşleştirilir; ilk90 kare ısınmadır.
                if (frame > Warmup && frame <= Warmup + Samples)
                {
                    int i = frame - Warmup - 1;
                    frames[i] = Time.unscaledDeltaTime * 1000; simulation[i] = lastSimulation; hud[i] = lastHud; scenery[i] = lastScenery; render[i] = lastRender; alloc[i] = threadAllocationSupported ? lastAlloc : allocatedRecorder.Valid && allocationObserved ? allocatedRecorder.LastValue : -1;
                    canvas[i] = lastCanvas; submit[i] = lastSubmit; readback[i] = lastReadback;
                    uint n = FrameTimingManager.GetLatestTimings(1, timing);
                    if (n > 0 && timing[0].gpuFrameTime > 0 && !double.IsNaN(timing[0].gpuFrameTime)) gpu[gpuSamples++] = timing[0].gpuFrameTime;
                }
                if (frame == Warmup) { startGc = GC.CollectionCount(0); startMemory = Profiler.GetTotalAllocatedMemoryLong(); startRenders = game.pixels.RenderCount; }
                if (frame == Warmup + Samples)
                {
                    string name = scenario switch { 0 => "quiet-720", 1 => "HD8", 2 => "HD16", 3 => "HD24", 4 => "HD32", 5 => "boss-projectiles-effects", 6 => "edge-AI16", 7 => "cave-throne", _ => "quiet-1080" };
                    results.Add(new Result { name = name, width = Screen.width, height = Screen.height, enemies = game.world.enemies.Count, samples = Samples, gpuSamples = gpuSamples,
                        renderCount = game.pixels.RenderCount - startRenders, allocationAvailable = threadAllocationSupported || allocatedRecorder.Valid && allocationObserved, renderAndSyncMs = Summarize(render),
                        canvasMs = Summarize(canvas), submitMs = Summarize(submit), readbackMs = Summarize(readback),
                        frameMs = Summarize(frames), simulationMs = Summarize(simulation), hudMs = Summarize(hud), sceneryMs = Summarize(scenery), workAllocatedBytes = Summarize(alloc), gpuMs = gpuSamples > 0 ? Summarize(gpu, gpuSamples) : null,
                        gcCollections = GC.CollectionCount(0) - startGc, memoryBytes = Profiler.GetTotalAllocatedMemoryLong(), memoryDeltaBytes = Profiler.GetTotalAllocatedMemoryLong() - startMemory });
                    if (results[^1].renderCount < Samples - 2) throw new InvalidOperationException("Benchmark did not render every measured frame: " + results[^1].renderCount);
                    Debug.Log("KARAMANI_PERF_SCENARIO_DONE " + name + " p95=" + results[^1].frameMs.p95); Next(); return;
                }
                var w = game.world; w.player.invincible = 99;
                if (scenario == 5 && frame % 60 == 0) { w.StartAttack(boss, "skyfire"); w.effects.Impact(w.player.position + Vector2.up, 1, false, true, w.zone.floor, 0); }
                long bytes = GC.GetAllocatedBytesForCurrentThread(), time = Stamp();
                w.Simulate(1f / 120, new InputFrame()); w.Simulate(1f / 120, new InputFrame()); lastSimulation = Ms(time);
                time = Stamp(); w.effects.Tick(Dt); game.TickCamera(Dt); game.stage.Tick(Dt, w.clock, game.gameCamera.transform.position); lastScenery = Ms(time);
                time = Stamp(); game.hud.Tick(Dt); game.hud.Follow(game.gameCamera); lastHud = Ms(time);
                lastAlloc = GC.GetAllocatedBytesForCurrentThread() - bytes;
                if (frame < 8) allocationProbe = new byte[8192];
                allocationObserved |= allocatedRecorder.Valid && allocatedRecorder.LastValue > 0;
                time = Stamp(); RenderFrame(); lastRender = Ms(time);
                FrameTimingManager.CaptureFrameTimings(); frame++;
            }
            catch (Exception e) { Debug.LogException(e); finished = true; Application.Quit(1); }
        }
        void Finish()
        {
            var report = new Report { device = SystemInfo.graphicsDeviceName, cpu = SystemInfo.processorType, graphicsApi = SystemInfo.graphicsDeviceType.ToString(), unity = Application.unityVersion, os = SystemInfo.operatingSystem,
                graphicsMemoryMb = SystemInfo.graphicsMemorySize, systemMemoryMb = SystemInfo.systemMemorySize, worldSampling = game.pixels.WorldSampling, initialLoadMs = initialLoadMs, totalGradeMs = GradeMs, totalBackgroundMs = BackgroundMs, totalMenuMs = MenuMs, warmup = Warmup, samples = Samples,
                renderMode = visible ? "visible-native-present" : "offscreen-completed-readback",
                protocol = (visible ? "Visible native automatic render/present, no readback fence; renderAndSync component not applicable. " : "Hidden native offscreen explicit camera render +1pixel synchronous readback; renderAndSync includes readback overhead, NOT pureGPU or normal FPS. ") + "Two120Hz steps per frame; no save I/O. At least298 real pipeline renders/300 samples required. GPU counter with zero samples unavailable. Allocation thread API must pass probe, else verified-positive whole-frame ProfilerRecorder; -1/false unavailable. Three render frames separate loads. Cold-load and pixel fingerprints outside steady measurement.", results = results.ToArray(), loads = loads.ToArray(), pixelFingerprints = Fingerprints() };
            ReviewOutput.WriteText(Path.Combine(output, "metrics.json"), JsonUtility.ToJson(report, true));
            Debug.Log("KARAMANI_PERFORMANCE_SUCCESS " + output); finished = true; Application.Quit(0);
        }
        public static string[] Fingerprints()
        {
            // İyileştirme öncesi/sonrası aynı gerçek atlas örneği ve dört arka planda bayt karşılaştırması.
            var source = Resources.Load<Texture2D>("Characters/hd/hero").GetPixels32();
            var sample = new Color32[262144]; for (int i = 0; i < sample.Length; i++) sample[i] = source[(int)((long)i * 97 % source.Length)];
            var hashes = new List<string>();
            string Hash(Color32[] colors)
            {
                var bytes = new byte[colors.Length * 4];
                for (int i = 0; i < colors.Length; i++) { bytes[i * 4] = colors[i].r; bytes[i * 4 + 1] = colors[i].g; bytes[i * 4 + 2] = colors[i].b; bytes[i * 4 + 3] = colors[i].a; }
                using var sha = System.Security.Cryptography.SHA256.Create(); return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
            }
            for (int z = 0; z < 4; z++)
            {
                hashes.Add("grade-" + z + ":" + Hash(PixelLook.For(z).GradeOnly(sample)));
                hashes.Add("background-" + z + ":" + Hash(ArtLibrary.PixelBackground(z, ArtLibrary.BackgroundHeight).texture.GetPixels32()));
            }
            return hashes.ToArray();
        }
        void RenderFrame()
        {
            if (visible) return;
            long stamp = Stamp(); Canvas.ForceUpdateCanvases(); lastCanvas = Ms(stamp);
            stamp = Stamp(); game.marginCamera.Render(); game.gameCamera.Render(); lastSubmit = Ms(stamp);
            var old = RenderTexture.active; RenderTexture.active = target;
            stamp = Stamp();
            fencePixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false); RenderTexture.active = old;
            lastReadback = Ms(stamp);
        }
        void OnDestroy() { allocatedRecorder.Dispose(); if (target) { target.Release(); Destroy(target); } if (fencePixel) Destroy(fencePixel); GC.KeepAlive(allocationProbe); }
    }
}
