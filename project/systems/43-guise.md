# 43: a hood and other clothes are things, and hiding costs trust

Made on 49d97f0. New file `Realm/RealmGuise.cs`, two lines in RealmPlayer.cs (LookedFor, Shuns), the "You" page and a new play-through part in godot/MainFolk.cs. New tests `Guise.cs`.

## What was there

Since patch 14 a wrong is known as far as it was seen and told: whoever has dealt with the player may know the face and name them, strangers only describe what they wore (`Wrong.Look`), and a hood hides the face from those who do not know it well. But the hood and "turn your coat" were free switches (`Settler.Dress`).

## What is new

- **A hood is a length of cloth.** `Spell Realm.MakeHood(Settler who)` takes one `Ware.Cloth` from the pack; `Settler.HasHood`. `Spell Realm.Hood(Settler who, bool up)` needs one.
- **Other clothes are a set of clothes.** `Spell Realm.ChangeClothes(Settler who)` takes one `Ware.Clothes` from the pack and puts it on. The old ones are left behind, and with them whatever anybody was told they looked like. Tailors make clothes from weavers' cloth, so going unknown now costs what those cost in that market.
- **Hiding costs trust.** `double Realm.FearOfStrangers(Settlement s)` (0 to 1) is the place's dread of what comes from outside plus what has been stolen there lately. With the hood up, a household that does not know the face well weighs that fear by how careful its head is (`bool Realm.Wary(Family f, Settler who)`), and if wary it shuns them like somebody it knows a wrong of: no trade, no work, no lending. Where the fear is above a half, the guards of the place look under hoods, so a hood no longer hides a named face from them there. In three lands at year 20 the fear was between 0.01 and 0.94, above a half in 8 of 31 places.
- For the page: `(int Wont, int Of) Realm.WaryIn(Settler who, Settlement s)` and `(int Named, int Described) Realm.SoughtIn(Settler who)`.

`Settler.Dress` stays public and free, because the old town and its tests use it. In the wider land the game now goes through the three methods above. **Online thread:** src/LivingWorld.Net/Dealings.cs lines 302 and 303 still call `Me.Dress` for "hood" and "coat"; they should call `Realm.Hood(Me, !Me.Hooded)` and `Realm.ChangeClothes(Me)`, and offer `Realm.MakeHood(Me)`.

## Checked

- 5 tests: 4 new (a hood is cloth and clothes are a set, and both are kept in a save; what strangers saw goes with the clothes; a known face is named whatever they wear, and frightened guards look under hoods; the careful will not deal with a hidden face where the place is afraid) and the older RealmTests.ACrimeMattersAsFarAsItIsSeenAndToldOf.
- Play-through `--folk-shots <dir> --guise-only --seed 3`: pictures 00p to 00s in systems/43-shots/.
- Families are not touched: nothing changes in a land without a hooded player.

## Still fixed, not from needs

- How much a hood hides (Justice.HoodHides 0.8), how long a description lasts (12 days), the half at which guards look under hoods.
- The hood is not drawn on the player, and other clothes do not change their colour on screen.
