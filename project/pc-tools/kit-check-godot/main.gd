extends Node3D
var anims: Dictionary
var kit: Dictionary
var cache := {}
var shots := []
var errors := 0

func load_gltf(file: String) -> Node3D:
	if not cache.has(file):
		var doc := GLTFDocument.new(); var st := GLTFState.new()
		var err := doc.append_from_file(ProjectSettings.globalize_path("res://kit/" + file), st)
		if err != OK:
			print("LOAD FAIL ", file, " ", err); errors += 1; return Node3D.new()
		cache[file] = doc.generate_scene(st)
	return cache[file].duplicate()

func place(parent: Node3D, file: String, x: float, y: float, z: float, rot: float) -> void:
	var n := load_gltf(file); parent.add_child(n); n.position = Vector3(x, y, z); n.rotation_degrees.y = rot

func house(name: String, at: Vector3, yaw: float) -> void:
	var root := Node3D.new(); add_child(root); root.position = at; root.rotation_degrees.y = yaw
	for q in kit["plans"][name]["placements"]:
		place(root, kit["pieces"][q["piece"]]["file"], q["x"], q["y"], q["z"], q["rot_y"])

func cut(name: String, at: Vector3, top: int) -> void:   # a plan without its roof, up to storey 'top', with its furniture
	var root := Node3D.new(); add_child(root); root.position = at
	for q in kit["plans"][name]["placements"]:
		if q["stage"] != "roof" and int(q["storey"]) <= top: place(root, kit["pieces"][q["piece"]]["file"], q["x"], q["y"], q["z"], q["rot_y"])
	for q in kit["plans"][name].get("furnish", []):
		if int(q["storey"]) <= top: place(root, kit["props"][q["prop"]]["file"], q["x"], q["y"], q["z"], q["rot_y"])

func scene(name: String) -> void:   # an example scene from kit.json: props, pieces and whole plans
	for q in kit["scenes"][name]["placements"]:
		if q.has("plan"): house(q["plan"], Vector3(q["x"], q["y"], q["z"]), q["rot_y"])
		elif q.has("prop"): place(self, kit["props"][q["prop"]]["file"], q["x"], q["y"], q["z"], q["rot_y"])
		else: place(self, kit["pieces"][q["piece"]]["file"], q["x"], q["y"], q["z"], q["rot_y"])
	if name == "harbour":
		var w := MeshInstance3D.new(); var b := BoxMesh.new(); b.size = Vector3(200, 0.1, 100); w.mesh = b
		var wm := StandardMaterial3D.new(); wm.albedo_color = Color(0.12, 0.17, 0.2); w.material_override = wm; w.position = Vector3(0, -1.5, 52); add_child(w)
		var g := get_node("ground") as MeshInstance3D; (g.mesh as PlaneMesh).size = Vector2(400, 200); g.position.z = -98

func spots(name: String, at: Vector3) -> void:   # a piece or prop with a figure standing on each of its use spots
	var root := Node3D.new(); add_child(root); root.position = at
	var f: String = kit["props"][name]["file"] if kit["props"].has(name) else kit["pieces"][name]["file"]
	place(root, f, 0, 0, 0, 0)
	for sp in kit["use_spots"][name]:
		var beast: bool = sp["use"] in ["beast", "horse"]
		var fam: Dictionary = anims["families"]["quadruped" if beast else "human"]["clips"]
		var n := load_gltf("horse.gltf" if sp["use"] == "horse" else "ox.gltf" if beast else "townsman.gltf"); var hold := Node3D.new(); root.add_child(hold); hold.add_child(n)
		hold.position = Vector3(sp["pos"][0], sp["pos"][1], sp["pos"][2]); hold.rotation_degrees.y = sp["face"]
		if not fam.has(sp["clip"]): print("FAIL no clip ", sp["clip"], " for ", name); continue
		var pose: Dictionary = fam[sp["clip"]]["poses"][2]
		for k in pose:
			if k == "root": n.position = Vector3(pose[k]["pos"][0], pose[k]["pos"][1], pose[k]["pos"][2]); n.rotation_degrees = Vector3(pose[k]["rot"][0], pose[k]["rot"][1], pose[k]["rot"][2]); continue
			var b := n.find_child(k, true, false) as Node3D
			if b: b.rotation_degrees = Vector3(pose[k][0], pose[k][1], pose[k][2])

const TINTS := [Color(0.36, 0.33, 0.27), Color(0.4, 0.2, 0.17), Color(0.3, 0.34, 0.4), Color(0.25, 0.28, 0.22), Color(0.42, 0.34, 0.22), Color(0.3, 0.24, 0.32)]
func person(spec: String, at: Vector3) -> void:   # name or name:clip:pose, with the per-person cloth colour and livery put on, as the game does
	var q := spec.split(":"); var n := load_gltf(q[0] + ".gltf"); add_child(n); n.position = at
	var sh := Shader.new(); sh.code = "shader_type spatial; uniform sampler2D tex: source_color, filter_linear_mipmap; uniform vec3 tint: source_color; uniform vec3 livery: source_color; void fragment(){ vec3 c = texture(tex, UV).rgb; ALBEDO = c * mix(vec3(1.0), tint, step(0.5, COLOR.r)) * mix(vec3(1.0), livery, step(0.5, COLOR.g)); ROUGHNESS = 0.95; }"
	var m := ShaderMaterial.new(); m.shader = sh; m.set_shader_parameter("tint", TINTS[int(at.x * 7.0) % TINTS.size()]); m.set_shader_parameter("livery", Color(0.42, 0.12, 0.1))
	for c in n.find_children("*", "MeshInstance3D", true, false):
		m.set_shader_parameter("tex", (c.mesh.surface_get_material(0) as BaseMaterial3D).albedo_texture); c.material_override = m
	if q.size() > 1:
		var pose: Dictionary = anims["families"]["human"]["clips"][q[1]]["poses"][int(q[2])]
		for k in pose:
			if k == "root": n.position = at + Vector3(pose[k]["pos"][0], pose[k]["pos"][1], pose[k]["pos"][2]); n.rotation_degrees = Vector3(pose[k]["rot"][0], pose[k]["rot"][1], pose[k]["rot"][2]); continue
			var b := n.find_child(k, true, false) as Node3D
			if b: b.rotation_degrees = Vector3(pose[k][0], pose[k][1], pose[k][2])

func _ready() -> void:
	anims = JSON.parse_string(FileAccess.get_file_as_string("res://kit/animations.json"))
	kit = JSON.parse_string(FileAccess.get_file_as_string("res://kit/kit.json"))
	var env := Environment.new(); env.background_mode = Environment.BG_COLOR; env.background_color = Color(0.2, 0.22, 0.24)
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR; env.ambient_light_color = Color(0.55, 0.58, 0.65); env.ambient_light_energy = 0.9
	var we := WorldEnvironment.new(); we.environment = env; add_child(we)
	var sun := DirectionalLight3D.new(); sun.rotation_degrees = Vector3(-50, 35, 0); sun.light_energy = 1.1; sun.shadow_enabled = true; add_child(sun)
	var ground := MeshInstance3D.new(); var pm := PlaneMesh.new(); pm.size = Vector2(400, 400); ground.mesh = pm
	var gm := StandardMaterial3D.new(); gm.albedo_color = Color(0.2, 0.24, 0.17); ground.material_override = gm; ground.position.y = -0.02; ground.name = "ground"; add_child(ground)
	var args := OS.get_cmdline_user_args(); var mode: String = args[0]; var names: PackedStringArray = args[1].split(","); var gap := float(args[2]); var dist := float(args[3]); var out: String = args[4]
	var i := 0
	for n in names:
		var at := Vector3(i * gap, 0, 0)
		if mode == "plan": house(n, at, 0)
		elif mode == "planback": house(n, at, 180)
		elif mode == "scene": scene(n)
		elif mode == "spots": spots(n, at)
		elif mode.begins_with("cut"): cut(n, at, int(mode.substr(3)))
		elif mode == "people": person(n, at)
		elif mode == "file": place(self, n + ".gltf", at.x, 0, 0, 0)
		else: place(self, kit["props"][n]["file"], at.x, 0, 0, 25)
		i += 1
	var cam := Camera3D.new(); cam.fov = 45; add_child(cam)
	var target := Vector3((names.size() - 1) * gap / 2.0, float(args[7]) if args.size() > 7 else 2.5, 0)
	var yaw := deg_to_rad(float(args[5]) if args.size() > 5 else 0.0); var pit := deg_to_rad(float(args[6]) if args.size() > 6 else 50.0)
	cam.position = target + Vector3(sin(yaw) * cos(pit), sin(pit), cos(yaw) * cos(pit)) * dist; cam.look_at(target); cam.current = true
	for f in 6: await get_tree().process_frame
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png(out)
	print("SHOT ", out, " errors=", errors)
	get_tree().quit()
