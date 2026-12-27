# Tools of the play thread (copied 26 Dec 2026, about 20:45 UK)

These lay in /home/user on the stopped thread's machine. Paths inside them assume the repository at /home/user/livingworld (cloned from ../../systems/base.bundle) and write to /tmp.

- `feel.sh wild.sh roof.sh land.sh trade.sh stall.sh <seed>`: one unattended play each, drawn off screen. Result in /tmp/<name><seed>.log (last line "exit N") and pictures in /tmp/<name><seed>/. Start with `bash`, with stdin from /dev/null when in the background. Build the view first (`cd godot && dotnet build -c Debug`) and check it succeeded: a failed build runs the old game and still says "0 failing". trade.sh takes up to 7 minutes, stall.sh up to 9.5; three side by side work.
- `sub.py`: `sub(path, old, new)` replaces exactly one occurrence or fails.
- `probe/`: a console program on the rules alone (no picture): six trades in two villages each of lands 1 to 4, 30 days with and without the stall aim, about 7 minutes. It needs the path to LivingWorld.Sim in its project file.
