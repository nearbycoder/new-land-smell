# Trailer: 35 seconds

Real gameplay from the shipped build, the game's own music, no narrator. The joke is in the captions and the scale is in the pictures: one black rock at the start, a chain of islands at the end. Nothing after the first glimpse of The Deep is shown. The ending is not in it, and neither is the old one.

**Picture:** 1920 x 1080, 30 fps, tier 3, no interface except where noted. **Files:** `site/media/trailer.mp4` (H.264 high, yuv420p, about 8 Mbit/s, faststart), `site/media/trailer.webp` (the frame at 24.5 s), `site/media/trailer.vtt`.

## Shots

Coordinates are rules units, x right and z away. `cam` is yaw, elevation, distance and an optional point to look at. `-fps 30` fixes the time step, so a slow machine still films at full speed. Start each command two seconds before the cut and trim.

| # | Time | Length | Picture | Words on screen | Sound |
| --- | --- | --- | --- | --- | --- |
| 1 | 0:00 | 3.0 | Flat pearl sea at dawn, wide. A faint red glow under the water, dead centre | **You are a volcano.** | Water, one low note |
| 2 | 0:03 | 2.5 | Closer. The hold: the sea bulges, steam, the ring fills. HUD on, so the ring is visible | **It is your first day.** | The note rises with the pressure |
| 3 | 0:05.5 | 2.5 | Let go. Cut on the release, 4 frames of silence, then the first eruption. Black rock breaks the surface | | Boom, then the melody starts |
| 4 | 0:08 | 1.5 | Tight on the rock. The gull lands and leaves a fish | **Somebody is pleased.** | One gull |
| 5 | 0:09.5 | 4.0 | Act 2, midday. Lava runs to the left, the pull point swings right, the lava turns to follow it into the sea | **Point. It goes there.** | Drums in, hiss at the shore |
| 6 | 0:13.5 | 3.0 | Same island, sped up: rock to moss to forest | | Birds one by one |
| 7 | 0:16.5 | 3.5 | Village close up. Lava comes round the hill, people walk off with lamp and goldfish, sit in deckchairs | **They always get out in time.** | Luggage wheels, polite applause |
| 8 | 0:20 | 2.0 | Review card in the game's own type: "Very warm. Floor was lava. Would evacuate again." | (the card) | Rubber stamp |
| 9 | 0:22 | 2.0 | Act 3, golden hour. Slow orbit over four islands, ferries, mirror sea | | Full theme |
| 10 | 0:24 | 2.5 | Act 4. Ash, lightning, harbour lights. Biggest eruption of the film | | Thunder on the beat |
| 11 | 0:26.5 | 2.5 | The Inside: a rock bud cracks open and glows. HUD off | **Do some work on yourself.** | Crystal crack |
| 12 | 0:29 | 2.5 | Act 5. Black. One ember. Cyan lights come on around it. Cut to black before anything opens its eyes | | Everything drops out but the low note |
| 13 | 0:31.5 | 3.5 | Logo over the dawn sea of shot 1, the same red glow, now with a second, smaller sound: a hiccup | **New Land Smell.** Play free in your browser | Last note, then a hiccup |

Shot 13 hints at the ending without showing it: only the sound, no second glow.

## Commands

`B` is the Linux build. Film at a fixed rate and record the window, or take numbered shots.

```sh
F="-size 1920x1080 -fps 30 -tier 3 -nosave -stay -seed 11"
B $F -fresh -hud 0 -do "time .27; cam 0 14 95; wait 6"                                                        # 1 and 13
B $F -fresh -do "time .28; cam 10 24 60; wait 1; hold 1 6 -3; until band; release; wait 5"                      # 2 and 3, one take
B $F -fresh -hud 0 -do "time .29; hold 1 6 -3; until band; release; until calm; hold 1 6 -3; until band; release; cam 25 12 26 0 1 0; wait 6"   # 4
B $F -act 2 -hud 0 -do "time .5; cam -20 30 82; hold 1 -26 -14; until band; release; wait 1.6; aim 26 -16; wait 4"   # 5
B $F -act 2 -hud 0 -do "time .42; cam -20 26 78; hold 1 14 -10; until band; release; until calm; speed 20; wait 5"    # 6
B $F -act 2 -hud 0 -do "time .7; cam 30 13 34 -14 2 -8; hold 1 -14 -8; until band; release; wait 6"              # 7, look at the first village with stats and move the point there
B $F -act 3 -hud 0 -do "time .72; cam 0 20 110; wait .2; orbit 24 0; wait 4"                                      # 9, an orbit call every frame gives a steady turn
B $F -act 4 -hud 0 -do "buy all; time .8; cam -35 17 100; hold 1 12 -12; until band; release; wait 5"            # 10
B $F -act 2 -hud 0 -do "give 1e7; wait 1; shot inside"                                                          # 11, open the Inside with its own key and buy one bud on camera
B $F -act 5 -hud 0 -do "cam 0 12 70; wait 2; hold 1 0 -6; until band; release; wait 4"                          # 12, stop above 2600 m: the cliff has eyebrows
```

Before and after pictures for the site use the same trick, with technique numbers 0 to 11 in the order of the brief:

```sh
B $F -act 2 -hud 0 -do "time .66; cam 15 16 70; wait 3; shot gfx-reflection-on; lab 6 off; wait .3; shot gfx-reflection-off"
```

| Number | File name on the site | Number | File name on the site |
| --- | --- | --- | --- |
| 0 | `gfx-noise` | 6 | `gfx-reflection` |
| 1 | `gfx-normals` | 7 | `gfx-caustics` |
| 2 | `gfx-roughness` | 8 | `gfx-rim` |
| 3 | `gfx-ao` | 9 | `gfx-fog` |
| 4 | `gfx-shadows` | 10 | `gfx-bloom` |
| 5 | `gfx-sss` | 11 | `gfx-aces` |

## Other loops for the site

All silent, 960 x 720 for the three lessons (the frame is 4:3), 1920 x 1080 for the hero, under 4 MB each, first frame equal to the last where possible.

| File | Length | What |
| --- | --- | --- |
| `hero.mp4`, `hero.webp` | 10 to 14 s | Act 2 or 3 at gold hour, slow orbit, one eruption. Summit in the middle, sky in the top third: the title sits on the sky and the label covers the lower left |
| `hold.mp4` | 4 s | The ring fills, HUD on |
| `letgo.mp4` | 5 s | A full eruption |
| `steer.mp4` | 6 s | Lava turning to follow the pull point |

## Captions

`trailer.vtt` repeats the words on screen and names the sounds that matter ("[boom]", "[a gull]", "[a small hiccup]"), so the last joke works without sound.

## Edit

Hard cuts on the beat. No whip pans, no zoom effects. Never faster than one cut a second. Loudness -16 LUFS, true peak under -1 dB.
