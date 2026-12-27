1. **High** — `src/LivingWorld.Sim/Fray.cs:283`. A club can hit a player who moves behind a wall during the wind-up. Impact checks distance and angle only, and the wind-up check already skips the last 1.2 m, so a wall close to the player can also be missed from the start.  
   **Fix** — Check the full troll-to-player strike path for walls at impact.

2. **High** — `src/LivingWorld.Sim/Fray.cs:213`. Player strikes can kill trolls on the other side of a solid wall and earn bounties from cover. A troll behind a wall can also take the hit meant for a farther, unobstructed foe.  
   **Fix** — Exclude targets whose strike path is blocked before choosing the nearest foe.

3. **Medium** — `src/LivingWorld.Sim/Fray.cs:202`. The player’s impact is always processed before troll impacts in the same frame. At 20 FPS, a lethal player hit scheduled 20 ms after a lethal club hit can cancel that club hit if both are due in one frame. At 144 FPS, the club lands first and cancels the player’s swing.  
   **Fix** — Resolve impacts in elapsed-time order, with a stable rule for simultaneous impacts.

4. **Medium** — `src/LivingWorld.Sim/Fray.cs:317`. Every frame while the player is down calls `Break()` and resets all retreat clocks. The 14-second catch-up never fires while the player remains down, so trolls can stay in the fight list indefinitely if separation keeps them outside the 0.6 m home radius. For example, two healthy trolls returning to the same point from opposite sides at 144 FPS can settle about 0.77 m from home after each walk.  
   **Fix** — Start the retreat once on knockout and preserve the clocks of foes already leaving.

5. **Medium** — `src/LivingWorld.Sim/Trolls.cs:77`. A newly dispatched band gets its first march decrement in the dispatch hour. It arrives at `Hour + March(s) - 1` and fights two hours later, so a battle forecast for 16:00 actually resolves at 15:00.  
   **Fix** — Calculate the forecast with the dispatch-hour march decrement included.

6. **Medium** — `src/LivingWorld.Sim/Fray.cs:256`. Returning trolls bypass the three-foe limit when they resume pursuit. Three new trolls can join while others are leaving, then a returning troll can turn back toward the player. Hitting a returning troll can also put it back in the active states at lines 228–237.  
   **Fix** — Apply the active-foe limit to retreat reactivation and preserve the retreat when a hit lands with all slots full.

7. **Medium** — `src/LivingWorld.Sim/Fray.cs:271`. State changes discard elapsed time. A troll already in striking position can spend an entire one-second frame entering `Swinging` without landing its club, even though impact is due after 0.42 seconds. Another full frame can be discarded when that swing transitions to recovery.  
   **Fix** — Carry unused frame time through state transitions and advance each timer only for time spent in its state.

8. **Low** — `src/LivingWorld.Sim/Fray.cs:199`. A NaN frame delta poisons active swing clocks, so the comparisons that land and finish those swings stop working. Negative deltas can also increase the player’s winded timer and push overlapping trolls closer together.  
   **Fix** — Reject nonfinite or negative frame deltas before changing combat state.
