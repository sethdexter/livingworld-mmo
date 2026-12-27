# 95: a guild with somebody played in it holds

From the bug list ("a player can hardly ever found a guild", found with 93). My own pick; not asked for by odyssues in these words. Made on 0dc24d2; goes cleanly onto aed2dc5 (online 79 and play 06 are in).

## What was measured

Eight lands, sixteen years, nobody playing:

- Before year 9 hardly any craft has three households in one market (0 to 3 of about 40 craft and market pairs), so there is nobody to found a guild with. That is the land, not a fault: the rule asks for three who are each better off for it.
- From year 9 guilds begin by themselves, 2 to 12 a land by year 16, and four in five end again: a guild of three ends as soon as one household leaves the craft. At year 16 a land has 0 to 4 guilds, mostly smiths and innkeepers.
- A player who asks is told how many would come ("Only 1 of the 4 families would join. It takes three with you, and each has to be better off for it."). Being refused nearly always is how it should be: where three would gain, they have a guild already.

## The fault

A guild needs three to begin, and the one who asks counts as one of them. But at the monthly meeting only families were counted. So a guild a player founded with two families was given up at its first meeting, within thirty days, and so was any guild in which the player was the third left. The coin went back, and the player was simply out of a guild again.

## The mend

`src/LivingWorld.Sim/Realm/RealmGuild.cs`, `Meets`: somebody played who has put their part in is a fellow like any household. One line. Lands with nobody playing are untouched.

Also: a player who asks without the coin for the chest was told "None of the 4 families would join". Now, in the game played alone (`godot/MainShop.cs`): "Each would put 85 coins into the chest to begin with, and you have 40. Nobody keeps a chest with somebody who cannot." (`Realm.GuildWouldAsk`). The online page (`DealingsCraft.cs` line 56, the online thread's) can use the same.

## Tested

- New test `HiredBench.AGuildOfTwoFamiliesAndSomebodyPlayedHolds`: a player joins a smiths' guild, all but two families leave the craft, and the guild meets. Under the old rule: "the guild of Smiths round Penbeck was given up after 30 days with two families and somebody played in it". With the mend it holds and the player is in it.
- `HiredBench` and `Guilds` tests: 7 of 7. The guild play-through (`--guild-only`, land 1): 18 good steps, none failing.
- `git am` clean on aed2dc5, where the new test passes again; the game (9 warnings, none in these files), the server (0), the tests (12) and the online tests (2) build.
- No whole suite: with nobody playing a guild's fellows are all families, and the count is the same as before.
- No picture: nothing new is on the screen. A guild that stays is the change.

## Files

- `src/LivingWorld.Sim/Realm/RealmGuild.cs`
- `godot/MainShop.cs`
- `tests/LivingWorld.Tests/HiredBench.cs`

## Left open (in BUGS.md)

- Guilds of three flap: one household changing its work ends the guild, and it begins again a month or two later (land 8: 12 begun, 8 ended by year 16). A guild that held on with two, and ended only below that, would flap less. That changes lands with nobody playing and wants the whole suite.
- A player in a guild who cannot pay the month's part is put out at once; a family is let off until it can pay.
