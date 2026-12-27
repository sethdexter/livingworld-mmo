# 61: a house nobody sees to falls in

Since 58 a house built by hand weathers, but however long it was left it stood. In a land many people build in, what nobody keeps up has to come down again by itself. The land already has the measure: a village work that has lost three tenths of its timber with nobody mending it falls into ruin.

## What it does

- **A hand-built house falls in when three tenths of its timber is spoiled.** At a twenty-fifth a year that is seven and a half years with not one plank set. Any plank set pushes it back.
- **It is told long before.** The roof leaks more each year (58), the page shows what wants making good, and now also how long it has left: "Left as it is, it falls in in about N years", then "within the year".
- **When it falls, every square comes down** the way squares come down that people pull down, so the screen and the server already take the pieces off.
- **Of the planks left lying, the rotten share is gone;** the blocks are whole.
- The village hears of it, and the keeper's page says so for thirty days.
- The ground is free again once it is cleared.

## Numbers

None new: three tenths is the land's own measure for a building nobody mends (`FallsIn`), a twenty-fifth a year the villagers' rot.

At the server's default pace (an hour lasts 600 seconds) seven and a half game years are about 150 real days.

Measured in the play-through (seed 3, the prototype's hut, 145 planks): after seven years 40.6 planks are spoiled, the roof lets in 80% of the weather and 59 days are left; on day 1621 it falls and all 67 pieces come off.

## A choice for odyssues

A player who is away is not spared: their house weathers and falls like anybody's. If absent players' houses should be spared, or the time should be longer, that is one line to change. It is listed in BUGS.md.

## For the other threads

- Nothing to wire: the fall goes through `Realm.PulledDown(who)` and `Realm.ClearedAway(who)` as pulling down does.
- **Both:** your words still say "people pulled down what you built". `Realm.FellIn(who)` is true from the fall until `ClearedAway`, so ask it first and word it as a fall. `Settler.HomeFellOn` keeps the day.
- `Realm.DaysToFallIn(keeper)` for a page.
- `ClearedAway` now takes the rotten share off the planks you left lying on those squares that day (`LeaveLying` before `ClearedAway`, as you both do).
- New play-through: `--folk-shots <dir> --ruin-only --seed 3`, script /home/user/ruinshots.sh (about 7 minutes).

## Pictures

- `61-shots/01u-about-to-fall-in.png`
- `61-shots/01v-fallen-in.png`

## Checked

- New test Ruin.cs: two houses side by side over seven and a half years, one patched each year and standing, one left and fallen; saved and read back; the planks left lying. With the weathering, built-ground and saving tests: 7 pass.
- Lands with nobody playing are unchanged (seeds 1 and 4).
- The play-through, seed 3, all checks ok.

## Not done

See BUGS.md, lines for 61.
