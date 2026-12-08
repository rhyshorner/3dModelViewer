import json
import struct
from pathlib import Path

data = bytearray()
views = []
accessors = []

def vectors(items):
    offset = len(data)
    for item in items:
        data.extend(struct.pack("<3f", *item))
    views.append(dict(buffer=0, byteOffset=offset, byteLength=len(data)-offset, target=34962))
    accessors.append(dict(bufferView=len(views)-1, componentType=5126,
                          count=len(items), type="VEC3",
                          min=list(map(min, zip(*items))), max=list(map(max, zip(*items)))))
    return len(accessors)-1

def write(name, with_triangles, instance=False, nested=False):
    data.clear()
    views.clear()
    accessors.clear()
    primitives = []
    if with_triangles:
        for corners, imported in [
            ([(-2,-1,0),(2,-1,0),(2,1,0),(-2,-1,0),(2,1,0),(-2,1,0)], True),
            ([(2,-1,0),(2,-1,-1),(2,1,-1),(2,-1,0),(2,1,-1),(2,1,0)], False),
        ]:
            attrs = dict(POSITION=vectors(corners))
            if imported:
                attrs["NORMAL"] = vectors([(0,0.6,0.8)] * len(corners))
            primitives.append(dict(attributes=attrs, mode=4))
    primitives.append(dict(attributes=dict(POSITION=vectors([(10000, 0, 0), (10001, 0, 0)])), mode=1))
    model = dict(asset=dict(version="2.0"), scene=0, scenes=[dict(nodes=[0])],
                 nodes=[dict(mesh=0)], meshes=[dict(primitives=primitives)],
                 buffers=[dict(byteLength=len(data))], bufferViews=views, accessors=accessors)
    if instance:
        model["scenes"][0]["nodes"].append(1)
        model["nodes"].append(dict(mesh=0, translation=[6, 0, 0]))
    if nested:
        model["nodes"] = [
            dict(name="Assembly", translation=[3, 2, -1], children=[1, 3]),
            dict(name="Panel [P]", mesh=0, translation=[-7, 0, 0], scale=[2, 1, 0.5],
                 rotation=[0, 0, 0.70710678, 0.70710678], children=[2]),
            dict(name="Shelf [S]", mesh=0, translation=[2, -5, -3]),
            dict(mesh=0, translation=[6, 2, 2]),
        ]
    if name.endswith(".gltf"):
        model["buffers"][0]["uri"] = "resources/geometry.bin"
        Path(name).write_text(json.dumps(model), encoding="utf-8")
        (Path(name).parent / model["buffers"][0]["uri"]).write_bytes(data)
        return
    write_glb(name, model)


def write_glb(name, model):
    meta = json.dumps(model, separators=(",", ":")).encode()
    meta += b" " * (-len(meta) % 4)
    glb = struct.pack("<4sII", b"glTF", 2, 28+len(meta)+len(data))
    glb += struct.pack("<I4s",len(meta),b"JSON") + meta
    glb += struct.pack("<I4s",len(data),b"BIN\x00") + data
    Path(name).write_bytes(glb)

write("mixed.glb", True)
write("instance.glb", True, instance=True)
write("explosion-nested.glb", True, nested=True)
write("lines.glb", False)
Path("broken.glb").write_text("invalid glb")

# Closed 600 × 400 × 18 mm panel with a split straight top edge and a triangulated front.
data.clear()
views.clear()
accessors.clear()
lf, rf, rt, lt, mt = (-.3, -.2, .009), (.3, -.2, .009), (.3, .2, .009), (-.3, .2, .009), (0, .2, .009)
lb, rb, rbt, lbt, mb = (-.3, -.2, -.009), (.3, -.2, -.009), (.3, .2, -.009), (-.3, .2, -.009), (0, .2, -.009)
panel_triangles = [
    lf, rf, mt, rf, rt, mt, lf, mt, lt,
    lb, mb, rb, rb, mb, rbt, lb, lbt, mb,
    lf, lt, lbt, lf, lbt, lb, rf, rbt, rt, rf, rb, rbt,
    lt, mt, mb, lt, mb, lbt, mt, rt, rbt, mt, rbt, mb,
    lf, lb, rb, lf, rb, rf,
]
panel_position = vectors(panel_triangles)
write_glb("measurement-panel.glb", dict(asset=dict(version="2.0"), scene=0, scenes=[dict(nodes=[0])],
    nodes=[dict(name="Test panel", mesh=0)], meshes=[dict(primitives=[dict(attributes=dict(POSITION=panel_position))])],
    buffers=[dict(byteLength=len(data))], bufferViews=views, accessors=accessors))

Path("sidecars/resources").mkdir(parents=True)
write("sidecars/external.gltf", True, instance=True)
Path("missing-buffer.gltf").write_bytes(Path("sidecars/external.gltf").read_bytes())
Path("sidecars/external.obj").write_text("""mtllib resources/panel.mtl
o Panel
v 0 0 0
v 2 0 0
v 2 3 0
v 0 3 0
usemtl SidecarMaterial
f 1 2 3 4
""")
Path("sidecars/resources/panel.mtl").write_text("newmtl SidecarMaterial\nKd 0.2 0.4 0.8\n")

a, b, c, d, e, f = (0, 0, 0), (2, 0, 0), (2, 3, 0), (0, 3, 0), (2, 0, -1), (2, 3, -1)
facets = [
    ((0, 0, 1), (a, b, c)),
    ((0, 0, 1), (a, c, d)),
    ((1, 0, 0), (b, e, f)),
    ((1, 0, 0), (b, f, c)),
]
ascii_stl = ["solid"]
binary_stl = bytearray(80) + struct.pack("<I", len(facets))
for normal, corners in facets:
    ascii_stl += ["  facet normal %s %s %s" % normal, "    outer loop"]
    ascii_stl.extend("      vertex %s %s %s" % vertex for vertex in corners)
    ascii_stl += ["    endloop", "  endfacet"]
    binary_stl.extend(struct.pack("<12fH", *(normal + sum(corners, ())), 0))
Path("folded-ascii.stl").write_text("\n".join(ascii_stl + ["endsolid", ""]))
Path("folded-binary.STL").write_bytes(binary_stl)

# A dense single-region STL exercises the asynchronous cold snap path.
grid_size = 90
grid = bytearray(80) + struct.pack("<I", 2 * grid_size * grid_size)
for x in range(grid_size):
    for y in range(grid_size):
        p, q, r, s = (x, y, 0), (x + 1, y, 0), (x + 1, y + 1, 0), (x, y + 1, 0)
        for corners in (p + q + r, p + r + s):
            grid.extend(struct.pack("<12fH", 0, 0, 1, *corners, 0))
Path("dense-planar.stl").write_bytes(grid)

Path("panel.ply").write_text("""ply
format ascii 1.0
element vertex 4
property float x
property float y
property float z
element face 1
property list uchar int vertex_indices
end_header
0 0 0
2 0 0
2 3 0
0 3 0
4 0 1 2 3
""")
Path("panel.off").write_text("OFF\n4 1 0\n0 0 0\n2 0 0\n2 3 0\n0 3 0\n4 0 1 2 3\n")

Path("centimetres-z-up.dae").write_text("""<?xml version="1.0" encoding="UTF-8"?>
<COLLADA xmlns="http://www.collada.org/2005/11/COLLADASchema" version="1.4.1">
  <asset><unit name="centimeter" meter="0.01"/><up_axis>Z_UP</up_axis></asset>
  <library_geometries><geometry id="mesh"><mesh>
    <source id="positions">
      <float_array id="xyz" count="12">0 0 0 2 0 0 2 3 0 0 3 0</float_array>
      <technique_common><accessor source="#xyz" count="4" stride="3">
        <param name="X" type="float"/><param name="Y" type="float"/><param name="Z" type="float"/>
      </accessor></technique_common>
    </source>
    <vertices id="vertices"><input semantic="POSITION" source="#positions"/></vertices>
    <triangles count="2"><input semantic="VERTEX" source="#vertices"/><p>0 1 2 0 2 3</p></triangles>
  </mesh></geometry></library_geometries>
  <library_visual_scenes><visual_scene id="scene"><node id="assembly">
    <translate>10 20 30</translate><node id="panel"><instance_geometry url="#mesh"/></node>
  </node></visual_scene></library_visual_scenes>
  <scene><instance_visual_scene url="#scene"/></scene>
</COLLADA>
""")

# A 3DS file is a tree of little-endian chunks with lengths that include their headers.
def chunk(tag, payload):
    return struct.pack("<HI", tag, len(payload) + 6) + payload

vertices = chunk(0x4110, struct.pack("<H12f", 4, *(a + b + c + d)))
faces = chunk(0x4120, struct.pack("<H8H", 2, 0, 1, 2, 0, 0, 2, 3, 0))
panel = chunk(0x4000, b"Panel\0" + chunk(0x4100, vertices + faces))
Path("panel.3ds").write_bytes(chunk(0x4D4D, chunk(0x3D3D, panel)))

Path("panel.fbx").write_text("""; FBX 7.4.0 project file
FBXHeaderExtension: {
    FBXHeaderVersion: 1003
    FBXVersion: 7400
}
GlobalSettings: {
    Version: 1000
    Properties70: {
        P: "UpAxis", "int", "Integer", "",2
        P: "UpAxisSign", "int", "Integer", "",1
        P: "UnitScaleFactor", "double", "Number", "",1
    }
}
Objects: {
    Geometry: 1, "Geometry::Panel", "Mesh" {
        Vertices: *12 { a: 0,0,0,2,0,0,2,3,0,0,3,0 }
        PolygonVertexIndex: *4 { a: 0,1,2,-4 }
    }
    Model: 2, "Model::Panel", "Mesh" {
        Properties70: {
            P: "Lcl Translation", "Lcl Translation", "", "A",10,20,30
        }
    }
}
Connections: {
    C: "OO",1,2
    C: "OO",2,0
}
""")
Path("invalid.stl").write_text("invalid mesh")
Path("unsupported.viewer-test").write_text("unknown format")
Path("excluded.stp").write_text("ISO-10303-21;")
