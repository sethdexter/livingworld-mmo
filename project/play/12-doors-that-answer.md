# Play 12: doors that answer

One commit, made on: 4e1daa1, online 85, play 09, 10, 11, online 86 (it uses online 86's `Realm.CalledAt`). Apply after online 86.

Found by the online thread while matching play 10, all four in solo play:

1. F did nothing at the door of a household still adding to its house (the prompt asked `Complete: true`; now `Stage: House.Finished`, as online). 7 to 9 households a land.
2. "Show me their door" and the way to a rented bed led to the middle of the host's house for a household that lodges. `DoorOf` is now `Realm.CalledAt`.
3. A household in a tent could not be called on at all, so what it wanted could not be agreed. F by a tent: "call at the X family's tent", which opens their page and box (5 to 7 households a land).
4. Whoever a village holds something against was told only "They want nothing to do with you." at every door. The page now names the sum and has "Hear what it is and pay", which opens what is owed in the box (MainFolk.cs `Owed`); the same when what one built stands in a household's way.

Check: `--fixed-fps 20 -- --door-shots <dir> --seed 2` (tools/door.sh, about 2 minutes). Calls on every household of the land, then robs somebody, is fined, is shunned, pays and is dealt with again.
Lands 2, 3, 5: exit 0. 96, 75 and 81 households called on, none where F does nothing. --ask-shots and --bed-shots land 2: exit 0.

Not shown: a lodging household (none in the three lands at the start, so that line prints SKIP). Not run: unit tests, online tests, --folk-shots, Windows.
Pictures in 12-shots/.
