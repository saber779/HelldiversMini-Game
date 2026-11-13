extends Node

# Run using the installed Material Maker executable, which supplies its own
# renderer, node library, loader and export profiles. No Godot SDK is needed.
func _ready():
	# The stock 1.7 CLI starts loading graphs before the loader is ready on
	# this Windows build. An explicit scene waits for autoload initialization.
	await get_tree().process_frame
	await get_tree().process_frame
	call_deferred("export_surfaces")

func export_surfaces():
	var args = OS.get_cmdline_user_args()
	var project = args[0].replace("\\", "/")
	var loader = get_tree().root.get_node_or_null("mm_loader")
	if loader == null:
		printerr("MATERIAL_PIPELINE_ERROR mm_loader missing")
		get_tree().quit(1)
		return
	for material_name in ["StratifiedRock", "WeatheredBark", "ForestHumus", "AlluvialSoil", "NestChitin", "FactoryCoating"]:
		var graph = await loader.load_gen(project + "/Art/MaterialPipeline/MaterialMaker/" + material_name + ".ptex")
		if graph == null:
			printerr("MATERIAL_PIPELINE_ERROR failed to load " + material_name)
			get_tree().quit(2)
			return
		add_child(graph)
		var exports = 0
		for node in graph.get_children():
			if node.has_method("export_material"):
				print("MATERIAL_PIPELINE_EXPORT " + material_name)
				await node.export_material(project + "/Art/MaterialPipeline/Exports/" + material_name, "Unity/URP", 2048, true)
				exports += 1
		if exports != 1 or not FileAccess.file_exists(project + "/Art/MaterialPipeline/Exports/" + material_name + "_normal.png"):
			printerr("MATERIAL_PIPELINE_ERROR missing rendered output " + material_name)
			get_tree().quit(3)
			return
		graph.queue_free()
		await get_tree().process_frame
	print("MATERIAL_PIPELINE_EXPORT_COMPLETE")
	get_tree().quit()
