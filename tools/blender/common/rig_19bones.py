"""
Shared 19-bone rig builder for Blender 4.x / 5.x (glTF 2.0 / .glb pipeline).
Scale standard: 1 Blender Unit = 1 Meter, origin at bottom-center (0, 0, 0).
"""

import bpy
from mathutils import Vector

BONE_HIERARCHY = [
    # (name, parent_name, head_xyz_blender_z_up, tail_xyz_blender_z_up)
    ("Pelvis",        None,          (0.00, 0.00, 0.92), (0.00, 0.00, 1.08)),
    ("Spine",         "Pelvis",      (0.00, 0.00, 1.08), (0.00, 0.00, 1.30)),
    ("Chest",         "Spine",       (0.00, 0.00, 1.30), (0.00, 0.00, 1.50)),
    ("Neck",          "Chest",       (0.00, 0.00, 1.50), (0.00, 0.00, 1.60)),
    ("Head",          "Neck",        (0.00, 0.00, 1.60), (0.00, 0.00, 1.75)),
    ("UpperArm_L",    "Chest",       (-0.19, 0.00, 1.46), (-0.19, 0.00, 1.18)),
    ("UpperArm_R",    "Chest",       (0.19, 0.00, 1.46), (0.19, 0.00, 1.18)),
    ("Forearm_L",     "UpperArm_L",  (-0.19, 0.00, 1.18), (-0.19, 0.00, 0.93)),
    ("Forearm_R",     "UpperArm_R",  (0.19, 0.00, 1.18), (0.19, 0.00, 0.93)),
    ("Hand_L",        "Forearm_L",   (-0.19, 0.00, 0.93), (-0.19, 0.00, 0.85)),
    ("Hand_R",        "Forearm_R",   (0.19, 0.00, 0.93), (0.19, 0.00, 0.85)),
    ("Socket_Hand_L", "Hand_L",      (-0.19, -0.04, 0.87), (-0.19, -0.10, 0.87)),
    ("Socket_Hand_R", "Hand_R",      (0.19, -0.04, 0.87), (0.19, -0.10, 0.87)),
    ("Thigh_L",       "Pelvis",      (-0.10, 0.00, 0.86), (-0.10, 0.00, 0.44)),
    ("Thigh_R",       "Pelvis",      (0.10, 0.00, 0.86), (0.10, 0.00, 0.44)),
    ("Calf_L",        "Thigh_L",     (-0.10, 0.00, 0.44), (-0.10, 0.00, 0.06)),
    ("Calf_R",        "Thigh_R",     (0.10, 0.00, 0.44), (0.10, 0.00, 0.06)),
    ("Foot_L",        "Calf_L",      (-0.10, 0.00, 0.06), (-0.10, -0.16, 0.00)),
    ("Foot_R",        "Calf_R",      (0.10, 0.00, 0.06), (0.10, -0.16, 0.00)),
]


def create_shared_rig(name: str = "Rig_Shared19", height_scale: float = 1.0):
    arm_data = bpy.data.armatures.new(name)
    arm_obj = bpy.data.objects.new(name, arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.object.mode_set(mode="EDIT")
    created = {}
    for bone_name, parent_name, head, tail in BONE_HIERARCHY:
        eb = arm_data.edit_bones.new(bone_name)
        eb.head = Vector(head) * height_scale
        eb.tail = Vector(tail) * height_scale
        if parent_name is not None:
            eb.parent = created[parent_name]
        created[bone_name] = eb

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj
