# RealmMain.cs review

- **High · 145–149** — The first Next after a skip runs outside fault handling. If it throws, the waiting panel stays up and run mode can start another skip. Return the frame from the skip task under the gate and consume it through the existing success branch.
- **High · 156–160** — A failed Next leaves the hour fraction at 1, so even paused playback retries every render tick. A successful retry advances time while paused. Check faults before the hour threshold and reset the fraction to zero on failure.
- **Medium · 100–102, 147** — Waiting discards the prefetched hour. A day jump advances 25 hours, or 26 with a pending Next. Subtract one for the destination frame and one for any pending frame from the Skip argument.
- **Medium · 123–125** — QueueFree leaves an old decade skip running alongside the new world, retaining the old scene until completion. Signal cancellation on exit, check it after the pending task and use Skip’s daily stop callback.
