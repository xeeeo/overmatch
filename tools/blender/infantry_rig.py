"""Rigid weights preserve the authored armour, kit and boots in one skinned mesh."""
import bpy
from mathutils import Vector

SEGMENTS = {
    'Boot': 'Foot', 'BootSole': 'Foot', 'Gaiter': 'Shin',
    'TrouserShin': 'Shin', 'Shin': 'Shin', 'KneePatch': 'Shin', 'KneePad': 'Shin',
    'TrouserThigh': 'Thigh', 'Thigh': 'Thigh', 'ThighPlate': 'Thigh',
}


def tag(parts=None, index=0):
    if parts is None:
        parts = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    bpy.context.view_layer.update()
    for obj in parts:
        segment = SEGMENTS.get(obj.name.split('.')[0])
        side = 'L' if sum((obj.matrix_world @ v.co).y for v in obj.data.vertices)>0 else 'R'
        group = obj.vertex_groups.new(name=f'Step{index}' + (side + segment if segment else 'Body'))
        group.add(list(range(len(obj.data.vertices))), 1., 'REPLACE')


def bind(mesh):
    # After joining and fitting, find pivots in the final model's coordinate system.
    groups = {g.name: [] for g in mesh.vertex_groups}
    for v in mesh.data.vertices:
        assert len(v.groups) == 1, (mesh.name, v.index)
        groups[mesh.vertex_groups[v.groups[0].group].name].append(mesh.matrix_world @ v.co)

    def centre(name, height):
        pts = groups[name]
        lo = Vector(min(p[i] for p in pts) for i in range(3))
        hi = Vector(max(p[i] for p in pts) for i in range(3))
        return Vector(((lo.x+hi.x)/2, (lo.y+hi.y)/2, lo.z+(hi.z-lo.z)*height))

    arm = bpy.data.armatures.new('Infantry')
    rig = bpy.data.objects.new('Infantry', arm)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode='EDIT')

    def bone(name, point, parent=None):
        b = arm.edit_bones.new(name)
        b.head = point
        b.tail = point + Vector((0, 0, .08))
        b.parent = parent
        return b

    root = bone('Ground', Vector((0, 0, 0)))
    for i in range(len(groups)//7):
        prefix = f'Step{i}'
        hips = []
        for side in ('L','R'):
            name = prefix+side
            hip = centre(name+'Thigh', .93)
            knee = centre(name+'Shin', .88)
            foot = centre(name+'Foot', .88)
            foot.x -= .025
            knee.x = (hip.x+foot.x)/2
            hips.append(hip)
            for part, point in [('Thigh',hip), ('Shin',knee), ('Foot',foot)]:
                bone(name+part, point, root)
        bone(prefix+'Body', (hips[0]+hips[1])/2, root)
    assert len(arm.edit_bones)==len(groups)+1
    bpy.ops.object.mode_set(mode='OBJECT')
    mesh.parent = rig
    mesh.modifiers.new('Gait', 'ARMATURE').object = rig
