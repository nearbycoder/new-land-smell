# Balance

The balance bot plays the real rules headless: `tools/bot.sh careful|sloppy|idle [seed] --fast --verbose [--act N] [--until N] [--minutes N]`.
Careful aims at the lowest shore and lets go in the bright band; sloppy points anywhere, lets go anyhow and shops at random; idle leaves the hum to it and looks in for half a minute out of every two and a half.
`--act N` starts in that act as somebody who plays normally reaches it (`Game.Typical`), `--until N` stops there, `--from file` goes on from a save.

## What keeps the island growing
- A summit has a proper height for its island: .35 + .24 x root(area). Past two thirds of that, and on any island over about 250 m2, a growing share of each eruption (up to 90%) comes out low on the flank on the side you point at (`Game.Breakout`), where it makes coast. Lava tubes add a fifth.
- The more of the island is hot, the less the next eruption brings up (`Choke`) and the faster all of it sets (`Crust`), so green comes back between eruptions. A big island also takes more lava for the same step (`Choke`, by area).
- Burnt ground regrows sooner than bare rock (ash), and growth is 1.45 to 1.7 times faster in acts 2 to 4.

## Money
- Everything is worth 1, 7, 60, 700, 9000 in acts 1 to 5 (`ActUnit`). Things with several levels have a price per level (`Data.steps`), so each act has some of each kind left to want.
- A request pays about two and a half minutes of income, a goal 20 seconds, a bolt 5, a festival 3.
- The three sleepers of act 3 cost 150 thousand, 4 million and 26 million. The last chamber of act 5 costs 1.7 billion: about as long as the climb takes.
