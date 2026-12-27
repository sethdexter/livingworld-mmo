# 36: guilds, and newcomers' first tools

On top of a794383b.

## First tools
- Newcomers who learned a trade bring the light parts of its gear (nothing over 12 kg apiece), paid for out of their own purse before they came. Nobody brings a finished set.
- Without a full set they hire a bench that stands idle in the same village. Kin and guild fellows ask only for the wear. Others want part of what it saves. Somebody in the same craft refuses while more is made than sold.
- Somebody without the money for a set can now begin a craft if there is an idle bench to hire.
- Parts for a trade nobody in the family follows go back into the larder after a while.

## Guilds (Realm/RealmGuild.cs)
- Each thirty days, families of one craft around one market reckon what a guild would bring them: help when sick or without gear (worth more to a careful family with a thin purse), an end to underselling each other, learning from the best, and company. Against that stands what they put in.
- If at least three are better off, it begins. Whoever is not stays out. Members reckon again every month and leave when it no longer pays. Under three, it ends and the chest is shared out by what each put in.
- What they put in follows what the chest is asked for. The lowest price goes up while their goods sell and comes down when they do not, so outsiders can break it. Members short of coin sell under it.
- Members below the best of them learn twice as fast.

## The player
- At a well's work page: "Ask about them". Also on the K page of a workshop in a craft that has a guild.
- You need a finished workshop in that craft around that market, no fine there, and the first payment. The chest gives half the price of new gear when yours is worn out and you are short, after thirty days in it. You also learn faster. A stall of yours that sells the guild's ware well under its lowest price gets you put out.

## Code
- `Realm.Guilds`, `GuildOf`, `NotInGuild`, `JoinGuild`, `LeaveGuild`, `GuildGives`, `AskGuild`, `BenchFor`, `BenchesLent`, `GuildsBegun`, `GuildsEnded`, `GuildHelp`, `Family.Guild`.
- New: RealmGuild.cs, godot/MainGuild.cs, tests Guilds.cs. None of your files are touched, and there are no new keys.
- `--folk-shots <dir> --guild-only --seed 3` plays it. It lets years go by until there is a guild to join (about year 12).

## Tested
- 10 tests pass (4 new, 6 on workshops). Joining was played on screen in the cloud, with the workshop put there by the script.
- Six lands after 30 years: 8,578 people (33: 7,866; 35: 9,039). Coins balance.

## Not in yet
- The player cannot hire somebody's bench or start a guild. Guilds have no hall, and their meetings are not seen.
