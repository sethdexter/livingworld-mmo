1. **High** — `godot/Main.cs:170`. If the queued hour faults while playback is waiting at the hour boundary, `Broke()` clears `_next` and sets `_broken`, but the same update falls through to `Queue()` and starts another hour on a potentially half-updated world.  
   Exit the scheduling branch immediately after `Broke()`.

2. **High** — `godot/MainFray.cs:145`, `godot/MainFray.cs:226`, `godot/Crowd.cs:294`, `godot/Crowd.cs:354`. An engaged troll can survive as a fighting extra after its band is destroyed. Combat only sees the previous draw’s nearby walkers, so it can miss a death at the end of the hour or outside the watch radius. If the next frame has only a body for that ID, the extra can still attack and `_hidden` suppresses the real body.  
   Reconcile active foes against the current frame’s full warrior and body data before stepping combat, and hand off each dead ID to one corpse renderer.

3. **Medium** — `godot/MainFray.cs:168`, `godot/Main.cs:94`. A killing blow during hour generation blocks the render thread on `_gate` for the rest of `_maker.Next()`, freezing the killing blow, crowd, and input processing until the worker releases the lock.  
   Submit kills asynchronously to the simulation and deliver the result back to the render thread.

4. **Medium** — `godot/Main.cs:94`, `godot/MainFray.cs:164`. A kill that lands after the worker takes `_gate` misses the next hour’s calculation, even though the player is still in the shown hour. Hiding the troll masks its model, but the queued hour may already include a battle outcome that counted it as alive.  
   Finalize the next hour only after applying kills from the shown hour, or recompute the prepared hour from a checkpoint when a late kill invalidates it.

5. **Medium** — `godot/Main.cs:171`. Switching from a slower pace to three seconds per hour late in the hour can leave almost no lead time for `Queue()`. At 95% through a slow hour with no pending task, the worker gets about 150 ms before playback reaches the boundary and the walkers visibly wait if it needs longer.  
   Stage speed increases until the pending frame is ready when the new pace would cut the lead time short.

6. **Medium** — `godot/MainFray.cs:117`, `godot/MainFray.cs:161`. Tab clears the foes and their draw state but leaves a started swing active, and the update still steps and poses that swing in the overhead view. Dropping back down before it finishes leaves the player rooted by a blow from the abandoned fight.  
   Cancel the active swing and release the combat pose when ending a fight.

7. **Medium** — `godot/Main.cs:339`, `godot/MainFray.cs:267`. Tab and the overhead camera commands still work during the knockdown. If the player goes overhead before recovery, `ComeRound()` moves the camera to a close view of the market while `_walking` stays false and the house system is given an on-foot position.  
   Block view transitions during knockdown, or make recovery restore a consistent walk and camera mode.

8. **Medium** — `godot/Main.cs:171`. If playback has reached the boundary and is waiting on the worker, pressing Pause stops the clock increment but still allows the completed frame to be installed. The hour, crowd, and wound recovery can all advance while paused.  
   Keep completed frames pending while paused and install them after playback resumes.

9. **Medium** — `godot/MainFray.cs:61`, `godot/MainFray.cs:137`, `godot/MainFray.cs:159`, `godot/Main.cs:194`. During a paused fight, the player can walk away from frozen foes, change weapons with G, and change shield stance. The join check still runs, so walking into notice range can also pull a new troll out of the frozen crowd.  
   Freeze on-foot movement, combat commands, guard changes, and foe recruitment together while a fight is paused.

10. **Medium** — `godot/Main.cs:153`, `godot/Main.cs:360`, `godot/MainFray.cs:126`, `godot/MainFray.cs:267`. Starting a multi-hour skip while struck down suspends the wake-up timer. When the skip finishes, `RestTo()` spends the elapsed hours before `ComeRound()` sets the player's post-knockdown health, so even a skip of several days leaves the player down and then newly wounded.  
    **Fix:** Resolve knockdown recovery before applying the skipped hours of wound mending.

11. **Low** — `godot/Main.cs:408`, `godot/MainFray.cs:159`. With sword and shield equipped, right-click raises the shield and also clears the player’s click-to-walk destination and camera follow. Tapping the shield therefore cancels a route.  
    **Fix:** Consume right-click as shield input in the armed on-foot mode before handling navigation.
