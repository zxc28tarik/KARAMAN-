# Janissary Archer HD-06 — source integration

- 38 source poses, 8 groups, 12 aliases, 1024 × 930 RGBA, 50 PPU. Blue Janissary source art. All groups are from preview GIFs; source walk is explicitly still open for alternating-leg correction (duzeltme-04). No new art generated.
- Existing profiles and projectiles untouched. Horizontal release 0.45 s (frame 4), upward release 0.60 s (frame 4), dagger impact 0.25 s (frame 3), backstep airborne pose 0.08 s. Backstep uses source hop while horizontal displacement is handled by game; generic aerial poses reuse it as a placeholder.
- Role-specific hd/archer is used only by Archer. Shared pixel archer fallback remains for Musketeer and ZehirliOkcu; new HD archer is not loaded as their fallback. When their own HD atlas is added it can still be loaded.
- Separate flying arrow and fallen bow sprites are not imported; current gameplay projectile visuals and origin are unchanged. Per-clip body height and pivot are estimated from preview art. Some matte edges and walking continuity may require visual correction.
- Static bounds, frame contents, timing and archive consistency checked; editor test added but not run (Unity unavailable). No executable built or included.
