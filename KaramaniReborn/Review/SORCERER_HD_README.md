# Pasha Sorcerer HD-05 — source integration

- 53 source poses, 9 authored groups, 13 aliases; 1312 x 1393 RGBA, 50 PPU. Existing role-specific HD loader automatically selects hd/sorcerer; no gameplay or rendering code changes. Captain remains the pixel fallback.
- Staff contacts at 0.30 / 0.75 s (low sweep and thrust), slam at 0.50, flame release at 0.90, orbs at 1.00, teleport smoke at 0.35. Both phases use the same art; original extra flame wave and cooldown logic retained.
- Transparent PNG walk; other clips sourced from corrected GIFs or initial previews. Original walk poses and minor color/matte artifacts retained; no new art. Independent purple wave, orb, ground ring, staff trail, dropped staff layers not integrated; existing gameplay effects unchanged. No separate run or airborne artwork: aliases reuse own poses.
- Static atlas, bounds and timing checks passed; Unity editor tests added, not run (Unity unavailable). No Windows build included or rebuilt.
