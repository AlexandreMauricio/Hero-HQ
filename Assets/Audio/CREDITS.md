# Hero HQ sounds: sources, licences, credits

Every licence below was read at its source page on 2026-12-19, the day of the download. All are CC0 (https://creativecommons.org/publicdomain/zero/1.0/): free to use, change and sell inside a game, no credit needed. We credit everyone anyway.

## Credit lines to show
- **Battle music (OWNER: must not be forgotten):** Battle music: *Battle Theme A* by Alex Smith (cynicmusic.com, pixelsphere.org), loop version by Ferk
- **Team select, if chosen:** Team select music: *Treasure Hunter* by TAD
- **Team select, if chosen:** Team select music: *Epic Main Menu Theme* by Cleyton Kauffman - https://soundcloud.com/cleytonkauffman
- **Effects:** Some sound effects by Kenney (www.kenney.nl)

## Downloads
| Folder in downloads/ | Page | Author | Licence seen | SHA-256 starts |
|---|---|---|---|---|
| kenney-impact-sounds | https://kenney.nl/assets/impact-sounds | Kenney | CC0, page and License.txt | 029d734a |
| kenney-interface-sounds | https://kenney.nl/assets/interface-sounds | Kenney | CC0, page and License.txt | f2193d07 |
| kenney-music-jingles (not used yet) | https://kenney.nl/assets/music-jingles | Kenney | CC0, page and License.txt | b729ba57 |
| oga-cynic-battle-loop | https://opengameart.org/content/cynic-battle-loop | Ferk, from cynicmusic | CC0, page | 39195451 |
| (its original, not downloaded) | https://opengameart.org/content/battle-theme-a | cynicmusic (Alex Smith) | CC0, page and the author's own text | - |
| oga-treasure-hunter | https://opengameart.org/content/treasure-hunter | TAD | CC0, page | 379f3f2c |
| oga-epic-main-menu-theme | https://opengameart.org/content/epic-main-menu-theme-loop | Cleyton Kauffman | CC0, page | 7453fdfa |

Old comments from 2013 on the Battle Theme A page mention CC-BY-SA. The page's licence field and the author's description both say CC0 today.

## Made files (made/final is the set for the game; made/ogg holds everything, made/wav the masters)
"Script" = waves made by our own tools/make_sounds.py; ours. Kenney file names are from Impact Sounds unless marked.

| File | Made from | Author | Licence |
|---|---|---|---|
| sfx_01_tap | Interface Sounds click_001 + script | Kenney + us | CC0 |
| sfx_04_place_hero_01, 02 | impactPlate_medium_002, 000; impactSoft_medium_000, 001; impactWood_medium_000 | Kenney + us | CC0 |
| sfx_09_light_hit_comic_01-04 | impactPunch_medium_000-003; impactWood_light_000-003; script | Kenney + us | CC0 |
| sfx_09_light_hit_deep_01-04 | impactSoft_heavy_000-003; script | Kenney + us | CC0 |
| sfx_10_heavy_hit_comic_01-03 | impactPunch_heavy_000-002; impactPlank_medium_000-002; script | Kenney + us | CC0 |
| sfx_10_heavy_hit_deep_01-03 | impactMining_000-002; impactSoft_heavy_001-003; script | Kenney + us | CC0 |
| sfx_12_miss_01, 02 | script | us | ours |
| sfx_13_heal_01, 02 | script | us | ours |
| sfx_14_good_effect_01, 02 | impactMetal_light_000, 001; script | Kenney + us | CC0 |
| sfx_15_bad_effect_01, 02 | script | us | ours |
| sfx_16_knockout_01, 02 | impactPunch_heavy_003, 004; script | Kenney + us | CC0 |
| sfx_17_ultimate_fills_a, b | script | us | ours |
| sfx_18_windup | script | us | ours |
| sfx_19_slash | impactMetal_medium_000; script | Kenney + us | CC0 |
| sfx_20_sting_full, short | impactSoft_heavy_002; script | Kenney + us | CC0 |
| sfx_21_release_01, 02 | impactSoft_heavy_001, 002; script | Kenney + us | CC0 |
| mus_m2_battle_cynic | Cynic Battle Loop, last 25 ms blended into the start, levelled | Ferk / cynicmusic | CC0 |
| mus_m1_team_treasure_hunter | Treasure Hunter, cut to an exact loop, levelled | TAD | CC0 |
| mus_m1_team_epic_main_menu | Epic Main Menu Theme, levelled | Cleyton Kauffman | CC0 |

Rebuild: `python tools/make_sounds.py <this folder>`, then `python tools/build_page.py <this folder> <cut-in mock-up html>`.
