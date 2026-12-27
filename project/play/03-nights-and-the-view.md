# play 03: nights, and the view in a fight (made on 074cac1)

- At night the ground close about whoever is on foot can be made out (land.gdshader `eyes`, set from MainWild.cs). Before, it was black under trees.
- In a fight the view draws back to 22 m and leans toward the foes, and goes back afterwards (`Regards`, MainWild.cs).
- Coming round after being struck down, the view is there at once instead of gliding over from the wood. In my picture the player stood on the trodden ground beside the house; I could not reproduce them on a wall. `Clear` now also keeps 11 m from the middle of large buildings (it was 3 m), which could have put somebody on one.

View only. Checked: `--wild-shots` on land 2 (exit 0, 11 ok, with a new check that the player is on the ground and out of doors). `--feel-shots` on land 2 passed (exit 0) before the last change to brightness. Not run: tests (nothing they build changed), Windows.

`xvfb-run -a -s "-screen 0 1600x900x24" godot --path godot --rendering-method gl_compatibility --rendering-driver opengl3 --resolution 1600x900 --fixed-fps 20 -- --wild-shots <dir> --seed 2`
