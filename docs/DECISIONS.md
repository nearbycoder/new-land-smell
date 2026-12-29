# Decisions

- **One button and a direction.** Pressing builds pressure and pulls lava to the finger at the same time, so there is no mode switch between "build" and "steer".
- **One currency.** Everything that lives on the island leaves offerings. Memories (one per dormancy) are the only other thing you collect.
- **Upgrades survive dormancy.** The land, the life and the people stay behind on the old island and keep paying. Starting again is a gift, never a loss.
- **Old islands keep their real shape** as 64 x 64 height snapshots and stand on the horizon for the rest of the game. The credits pan along them.
- **The story is geology.** Island chains really are made by a fixed hot spot under a moving plate. That is why there is a line of islands on the old chart, and why there is always a next one.
- **The rules know nothing about Unity.** They compile as a console program, so a bot can play the whole game in minutes.
- **Models, textures and key art are Blood programs** (bloodshot). A small C# tool bakes ambient occlusion into the corners and packs them.

## Release day, afternoon of 2026-12-29

- Songs are not part of the browser's first download. They lie beside the game as MP3 and are fetched when their act begins. Everything else comes at once.
- The loading picture stays until the title is really drawn. The page then sets `__kitTest.ready`.
- One shock ring for an eruption, however many openings the island has. It is foam, not a line. The gold ring stays a clean line on purpose: it is the reward for good timing.
- Numbers over the island add up when they would overlap on the screen, not when they are close in the world.
- The save test runs in the real player: read again, damaged, cut, both copies lost, and from a newer version (`tools/savetest.sh`).
- v1.0.0 waits for all four downloads. The Android build shares two heavy places with seven other games, so it comes last.

## 1.0.1, 29 December, late afternoon

- A fresh player who knew only the address played eight minutes. They understood "Hold" at once, wanted the next upgrade, and named three things that put them off: waits like "about 54 min" for something they had a minute later, a goal called "Something green" that stood still, and a counter that faded while holding. All three are fixed; the goal went from 40 to 25 square metres and keeps its best value.
- The wait on an upgrade is now what is missing divided by what really came in during the last minute (never less than the steady rate). Above twenty minutes it says how much is missing instead: an eruption shortens it anyway.
- The number merging had been switched off by accident by a comment in the middle of a line. It now compares places on the screen.
- `UnityWebRequest` is only named in the browser build. Naming it anywhere makes Unity ask Android for the internet; `tools/android.sh check` now fails if that comes back.
- The bot compares a loaded game with the live one after both have run for a second if the rates differ: the rate is counted twice a second, so the live one can be half a second old.
- Left as it is: the moon's path on the water is bright, and the sky's clouds are a little blotchy.
