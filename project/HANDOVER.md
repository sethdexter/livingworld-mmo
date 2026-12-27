# Handover of merging, building and shipping (27 Dec 2026)

From the thread "Build living-world simulation prototype" to "Make the game fun to play".

## Where things are
- Repository: `/mnt/project-files/livingworld-mmo/systems/base.bundle` (`git clone base.bundle`, all history). Head **d849039**. The same tree is unpacked in `/mnt/project-files/livingworld-mmo/prototype/`.
- Ready build of that head, NOT on the PC: `prototype/LivingWorld-windows.zip` and `prototype/build/` (7 zip parts, 3 source parts, `sums.txt`).
  zip sha256 `9110e75e38daa709459ac99531d6fd0640f6eaf0fed37cc513b957a3b59a0210`, source `086f29f60ed9aad610b92ab29e8e517800cfe54ed9842cd695e6f81cd08b5403`.
- The PC (`H:\projects\livingworld-mmo\prototype\Living World\LivingWorld.exe`) still runs 4e1daa1 (26 Dec 20:30). odyssues must give the go-ahead before anything replaces it, and the game must be closed for the swap.
- In d849039 on top of 4e1daa1: people keep their own ground (e59e054), walls on the ground and solid (958280b), wider reveal circle with leaves kept, online 85, play 09, 10, 11, online 86, play 12.
- Do not merge: `systems/99-UNFINISHED-*`, `play/09-UNFINISHED-*`, `play/09b-UNFINISHED-*`.

## Merge
`git -c user.name=Claude -c user.email=noreply@anthropic.com am --3way <patch>` (plain diffs: `git apply --3way`, then commit).

## Build and check (cloud)
- View: `cd godot && dotnet build LivingWorldView.sln`. Server: `dotnet build src/LivingWorld.Server -c Release`. Tests need `DOTNET_ROLL_FORWARD=Major`.
- Picture runs from `godot/`: `xvfb-run -a -s "-screen 0 1600x900x24" <Godot> --path . --rendering-method gl_compatibility --rendering-driver opengl3 --resolution 1600x900 --fixed-fps 20 -- <flags>`; count `ok` and `FAIL` lines. Flags: `--feel-shots <dir> --seed 2`, `--wild-shots`, `--roof-shots --seed 1`, `--ask-shots`, `--bed-shots`, `--down-shots --seed 3`, `--door-shots`, `--folk-shots <dir> --stand-only --seed 4` (fps 30), `--realm-shots <dir> --realm-wall --seed 2` (walks at walls and gates, 8 min), `--realm-crowd`, `--realm-late`.
- The PC's renderer (Forward+) can be drawn in the cloud: prefix `VK_ICD_FILENAMES=/usr/share/vulkan/icd.d/lvp_icd.json`, use `--rendering-method forward_plus --rendering-driver vulkan` (slow).

## Pack
From the repo root: `tools/pack_windows.sh "<Godot binary>"`; `strings -a out/windows/LivingWorld.exe | grep -c figures_v3/animations.json` must be 1; sums in `out/sums.txt`. Then
`git archive HEAD | tar -x -C $P/ && rm -f $P/build/*.part* && cp out/LivingWorld-windows.zip $P/ && cp out/pack/* out/prototype-source.zip out/sums.txt $P/build/` with `P=/mnt/project-files/livingworld-mmo/prototype`, and refresh `systems/base.bundle` with `git bundle create ... --all`.

## Ship to the PC (only with odyssues' go-ahead)
1. Copy `build/` parts with the device file-commit tool to `H:\projects\livingworld-mmo\prototype\build\` in three calls (parts 00-02; 03-05; 06 plus the three source parts and sums.txt), force on.
2. One Codex call (mode dev, cwd the prototype folder, quick model, low effort, 290 s): join the parts with `cmd /c copy /b`, check both SHA-256, `Expand-Archive -Force` the source over `.`, remove `.\update\Living World`, expand the build into `.\update`, and if no `LivingWorld*` process runs, `robocopy ".\update\Living World" ".\Living World" /MIR /NFL /NDL /NP` once (exit 1 means copied). Tell it never to print user folder names.
3. Never start a second game window while odyssues plays. Checks on the PC run from a `.cmd` in `reviews\`.

## Keep out of anything copied or shared
The server's `.key` file, `user://shared/password.txt`, `<land>.notes.txt`. Check: `git ls-files | grep -ciE "\.key$|password\.txt|notes\.txt"` must be 0.

## Open
- `--bed-shots --seed 2` on d849039: 7 ok, 1 FAIL ("at the door: F speak to Thea Slate"). Not looked into.
- `--folk-shots --gate-only --seed 1` ends with one FAIL about ways in at gates (older than the wall mend? not known).
- With leaves kept, wolves and boar under crowns are hard to see outside the reveal circle (its width is `Land.Sees` in RealmMain.cs, 0.2 of the camera distance, 3.4 to 9 m; houses: `SightHole` in Houses.cs, 2.8 m).
- odyssues' "cant move after you die": never reproduced.
- The systems thread asked (27 Dec 09:16) what the view can draw of daily life: Walker.Pose, Frame.Fires, Frame.Smoke. Not answered; the view has no sitting pose wired and does not open villagers' houses yet.
- Bugs list: `systems/BUGS.md`.
