# SPDX-License-Identifier: GPL-3.0-or-later
# This one file uses Blender's Python interface and is therefore offered under Blender's own licence (docs/BORROWED.md).
# It is a separate program: it reads a plain scene file and writes a picture. Nothing else in the project imports it.
"""python blender_picture.py <scene.npz> <picture.png>"""
import json
import sys

import bpy
import mathutils
import numpy as np


def upright(points):
    """Our y is up, Blender's z is."""
    points = np.asarray(points, float)
    return np.stack([points[..., 0], -points[..., 2], points[..., 1]], -1)


def main(scene_file, picture):
    data = np.load(scene_file)
    told = json.loads(str(data["told"]))
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.system.use_online_access = False
    scene = bpy.context.scene
    for number, part in enumerate(told["parts"]):
        points, corners, sizes = upright(data[f"p{number}"]), data[f"c{number}"], data[f"s{number}"]
        mesh = bpy.data.meshes.new(part["name"])
        starts = np.concatenate([[0], np.cumsum(sizes)[:-1]])
        mesh.vertices.add(len(points))
        mesh.vertices.foreach_set("co", points.ravel())
        mesh.loops.add(len(corners))
        mesh.loops.foreach_set("vertex_index", corners)
        mesh.polygons.add(len(sizes))
        mesh.polygons.foreach_set("loop_start", starts)
        mesh.update(calc_edges=True)
        mesh.validate()
        mesh.polygons.foreach_set("use_smooth", np.full(len(mesh.polygons), part.get("smooth", True)))
        thing = bpy.data.objects.new(part["name"], mesh)
        scene.collection.objects.link(thing)
        if part.get("thick"):
            change = thing.modifiers.new("thick", "SOLIDIFY")
            change.thickness = part["thick"]
            change.offset = 0
        if part.get("finer"):
            change = thing.modifiers.new("finer", "SUBSURF")
            change.levels = change.render_levels = part["finer"]
        stuff = bpy.data.materials.new(part["name"])
        stuff.use_nodes = True
        shader = stuff.node_tree.nodes["Principled BSDF"]
        grey = part["grey"]
        shader.inputs["Base Color"].default_value = (grey, grey, grey, 1)
        shader.inputs["Roughness"].default_value = part.get("rough", .6)
        shader.inputs["Specular IOR Level"].default_value = part.get("shine", .25)
        if part.get("flat"):  # its own light: eyes and brows stay readable in shadow
            shader.inputs["Emission Color"].default_value = (grey, grey, grey, 1)
            shader.inputs["Emission Strength"].default_value = part["flat"]
        mesh.materials.append(stuff)
    see = told["camera"]
    lens = bpy.data.cameras.new("camera")
    lens.sensor_fit, lens.sensor_width, lens.sensor_height = "HORIZONTAL", 36, 36
    lens.lens = see["lens"]
    lens.clip_end = 1000
    eye = bpy.data.objects.new("camera", lens)
    right, up, back, place = (upright(see[k]) for k in ("right", "up", "back", "place"))
    eye.matrix_world = mathutils.Matrix([[right[i], up[i], back[i], place[i]] for i in range(3)] + [[0, 0, 0, 1]])
    scene.collection.objects.link(eye)
    scene.camera = eye
    for lamp in told["lamps"]:
        light = bpy.data.lights.new("lamp", "SUN")
        light.energy, light.angle = lamp["power"], lamp.get("soft", .15)
        thing = bpy.data.objects.new("lamp", light)
        way = upright(lamp["from"])
        thing.rotation_euler = mathutils.Vector(way).to_track_quat("Z", "Y").to_euler()
        scene.collection.objects.link(thing)
    world = bpy.data.worlds.new("sky")
    scene.world = world
    world.use_nodes = True
    sky = told.get("sky", .35)
    world.node_tree.nodes["Background"].inputs[0].default_value = (sky, sky, sky, 1)
    render = scene.render
    render.engine = "CYCLES"
    scene.cycles.device, scene.cycles.samples, scene.cycles.seed = "CPU", told["samples"], 1
    scene.cycles.use_adaptive_sampling = False
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 3
    render.film_transparent = True
    render.resolution_x, render.resolution_y = told["size"]
    render.threads_mode, render.threads = "FIXED", told.get("threads", 4)
    scene.view_settings.view_transform = "Standard"
    for name in dir(render):  # no date, no name of a machine inside the file
        if name.startswith("use_stamp"):
            setattr(render, name, False)
    render.image_settings.file_format = "PNG"
    render.image_settings.color_mode = "RGBA"
    render.filepath = picture
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    main(*sys.argv[1:3])
