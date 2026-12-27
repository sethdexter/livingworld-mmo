# Play 08: a stall of your own that earns while you are away

Made on 610b85b. Found by playing that aim for 30 days as a player who does only what the list says.

- **Where it would pay:** `Realm.StallFor` looks for a market within 1.5 km of a ready workshop of the player's own, and counts what their goods would sell there, less the stuff they are made of, the village's cut, the helper and the ground. `RealmStalls.cs` is new.
- **Led all the way** under one id, `stall.best`: planks, the ground, a helper, goods, buying a little extra when it runs low, fetching the coins, and giving it up when it cannot pay.
- **Only with goods in hand.** Living by buying and reselling ruined a beginner twice (500 coins became 232 and 10), so nobody without a workshop is sent to take a stall. The long aim says so.
- Whoever has their heart on a stall is led first to a craft that could keep one.
- The stall page says about how many a day would go and at what price, has an "Ask N" button, can put goods out while keeping enough to eat, and can take the coins while leaving three days' pay. "Empty the till" still makes the helper leave.
- `Shelve` asks `GoesFor` (a little under what others ask) when no price was set. This also holds online.

Check (up to 9 minutes, from the repository root):

    xvfb-run -a -s "-screen 0 1600x900x24" godot --path godot --rendering-method gl_compatibility --rendering-driver opengl3 --resolution 1600x900 --fixed-fps 20 -- --stall-shots <dir> --seed 3

That run brings the player 1,000 coins on top of the usual 500, as if after some weeks of earning. Lands 2, 3 and 5, exit 0: a baker with a stall ended with 5,333 coins, a butcher with a stall with 4,804, and a sawyer who was never offered one with 2,708. With the usual 500 coins, none of the last six runs reached a stall in 30 days. Where a life begins varies between runs, so the figures do too. After those three runs only one line of text and a test were changed.

Unit tests: StallOfOnesOwn (new, 3), and Livings, Ambitions, Dealing, Keeping and AStallSells pass. Online SharedDealings: 20 pass. --trade-shots land 3: exit 0.

Known and left: online, the stall page still has only "empty the till" (Dealings.cs), so fetching coins there sends the helper away. Helpers sometimes leave and have to be found again.

Not checked: how long the list takes to work out now, --feel-shots, --wild-shots, --roof-shots, --land-shots, --folk-shots, the whole unit suite, the other online tests, Windows.
