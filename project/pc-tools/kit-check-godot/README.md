Small Godot 4.7 project that builds kit houses from kit.json placements (or shows props) and saves a screenshot from the game's 50 degree camera.
Copy assets/v1/kit (gltf files, textures/, kit.json) into ./kit, then:
xvfb-run -a -s "-screen 0 1800x1000x24" godot --path . --rendering-driver opengl3 --resolution 1800x1000 -- <plan|planback|prop|file> <names,comma,separated> <gap m> <camera distance m> <out.png>
Godot for Linux: github.com/godotengine/godot/releases (4.7.2-stable, standard build). Runs on software rendering in the cloud container.
