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
- When land is the only goal left, a big island stops asking for more lava: nobody waits long for the last few metres.

## Requests
- With every place at the front of the queue taken, somebody who has waited nearly four minutes with little to show sorts it out themselves and the next one gets a turn. A request that has no place just now goes to the back.

## More about money
- A request pays about two and a half minutes of income, a goal 20 seconds, a bolt 5, a festival 3.
- The three sleepers of act 3 cost 150 thousand, 4 million and 26 million. The last chamber of act 5 costs 2.2 billion.

## Measured (seed 7, 29 December, the rules as they are now)
Full runs from a new game to the credits, all three pass every check.

| player | act 1 | act 2 | act 3 | act 4 | act 5 and ending | credits at | longest wait with nothing new |
|---|---|---|---|---|---|---|---|
| careful | 8:40 | 26:52 | 17:02 | 18:46 | 41:16 | 1:52:37 | 2.6 min (act 3) |
| sloppy | 16:00 | 44:50 | 30:15 | 35:15 | 44:09 | 2:50:30 | 3.9 min (act 4) |
| idle | 18:13 | 37:30 | 32:30 | 32:36 | 30:40 | 2:31:30 | 3.3 min (act 3) |

Each act includes the 40 second sleep that ends it. The careful bot never reads, looks round or hesitates, so a person takes longer.

Last reading before the end of each act: green share, people (readings are five minutes apart, so careful act 1 is from 5:00).

| player | act 1 | act 2 | act 3 | act 4 |
|---|---|---|---|---|
| careful | .16, 5 | .45, 152 | .38, 248 | .48, 167 |
| sloppy | .50, 32 | .55, 137 | .39, 376 | .55, 264 |
| idle | .67, 25 | .75, 226 | .63, 400 | .61, 279 |

Everything bought, eight loud minutes, then half an hour of nobody (measured just before the request queue fix): green .60 to .68 and 250 to 344 people in acts 2 to 4.
