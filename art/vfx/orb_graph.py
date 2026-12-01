"""Shared generator of the pickup orb Shader Graphs (SG_FireOrb, SG_WaterOrb): URP Unlit, transparent, no shadows.

The graph is mechanical: property nodes -> one Custom Function node (File mode over the orb's Core.hlsl) -> Base Color /
Alpha blocks, and Position -> [optional vertex Custom Function, e.g. the water wobble] -> WindShield_Snap (the wind
shield shared vertex snap, reached through the include of WindShieldShared.hlsl in the Core.hlsl) -> Vertex Position.
Object ids are derived from names (and the config prefix) so the output is deterministic. All float properties are plain
floats (never 0-1 sliders).

Config (dict):
  prefix        id namespace ("fireorb")
  out_path      output .shadergraph
  include_guid  guid of the Core.hlsl
  surface_fn    Custom Function name of the fragment stage ("FireOrb_Surface", resolved as <name>_float)
  colors        [(name, (r, g, b, a))]; the first is the main colour; all HDR, all fed to the surface function
  floats        [(name, value, target)] target "surface" or "vertex"; surface floats follow the colours in the surface
                function's argument order, vertex floats follow positionOS in the vertex function's
  alpha_mode    m_AlphaMode of the target: 0 alpha blend, 2 additive
  surface_type  optional m_SurfaceType: 1 transparent (default), 0 opaque
  zwrite_control optional m_ZWriteControl: 2 force off (default, transparent), 0 automatic (opaque)
  vertex_fn     optional vertex Custom Function name (positionOS, vertex floats...) -> positionOS, run before the snap
"""
import hashlib
import json


def build(cfg):
    prefix = cfg["prefix"]
    include_guid = cfg["include_guid"]
    surface_fn = cfg["surface_fn"]
    vertex_fn = cfg.get("vertex_fn")
    objects = []

    def oid(name):
        return hashlib.md5((prefix + ":" + name).encode()).hexdigest()

    def guid_serialized(name):
        h = hashlib.md5((prefix + "-guid:" + name).encode()).hexdigest()
        return "-".join([h[:8], h[8:12], h[12:16], h[16:20], h[20:32]])

    def ref(name):
        return {"m_Id": oid(name)}

    def add(obj):
        objects.append(obj)
        return obj

    def slot(kind, name, slot_id, display, slot_type, extra=None):
        o = {"m_SGVersion": 0, "m_Type": "UnityEditor.ShaderGraph." + kind, "m_ObjectId": oid(name), "m_Id": slot_id,
             "m_DisplayName": display, "m_SlotType": slot_type, "m_Hidden": False, "m_HideConnector": False,
             "m_ShaderOutputName": display, "m_StageCapability": 3, "m_CustomBinding": "", "m_Labels": []}
        zero = {"Vector1MaterialSlot": 0.0, "Vector2MaterialSlot": {"x": 0.0, "y": 0.0},
                "Vector3MaterialSlot": {"x": 0.0, "y": 0.0, "z": 0.0},
                "PositionMaterialSlot": {"x": 0.0, "y": 0.0, "z": 0.0},
                "Vector4MaterialSlot": {"x": 0.0, "y": 0.0, "z": 0.0, "w": 0.0},
                "ColorRGBAMaterialSlot": {"x": 0.0, "y": 0.0, "z": 0.0, "w": 0.0}}[kind]
        o["m_Value"] = zero
        o["m_DefaultValue"] = zero
        if kind == "Vector1MaterialSlot":
            o["m_LiteralMode"] = False
        if extra:
            o.update(extra)
        return add(o)

    def prop_common(kind, name):
        return {"m_SGVersion": 1, "m_Type": "UnityEditor.ShaderGraph.Internal." + kind, "m_ObjectId": oid("prop" + name),
                "m_Guid": {"m_GuidSerialized": guid_serialized(name)}, "promotedFromAssetID": "", "promotedFromCategoryName": "",
                "promotedOrdering": -1, "m_Name": name, "m_DefaultRefNameVersion": 1, "m_RefNameGeneratedByDisplayName": name,
                "m_DefaultReferenceName": "_" + name, "m_OverrideReferenceName": "", "m_GeneratePropertyBlock": True,
                "m_UseCustomSlotLabel": False, "m_CustomSlotLabel": "", "m_DismissedVersion": 0, "m_Precision": 0,
                "overrideHLSLDeclaration": False, "hlslDeclarationOverride": 0, "hideConnector": False, "m_Hidden": False,
                "m_PerRendererData": False, "m_customAttributes": []}

    def node_common(kind, name, version, x, y, w, h, slots):
        return {"m_SGVersion": version, "m_Type": "UnityEditor.ShaderGraph." + kind, "m_ObjectId": oid(name),
                "m_Group": {"m_Id": ""}, "m_Name": "Property" if kind == "PropertyNode" else name,
                "m_DrawState": {"m_Expanded": True, "m_Position": {"serializedVersion": "2", "x": x, "y": y, "width": w, "height": h}},
                "m_Slots": [ref(s) for s in slots], "synonyms": [], "m_Precision": 0, "m_PreviewExpanded": False,
                "m_DismissedVersion": 0, "m_PreviewMode": 0, "m_CustomColors": {"m_SerializableColors": []}}

    properties = []
    edges = []
    surface_in = []  # (name, slot kind, slot id on the surface node)
    vertex_in = []   # (name, slot id on the vertex node)
    main_color = cfg["colors"][0][0]

    for i, (name, rgba) in enumerate(cfg["colors"]):
        p = prop_common("ColorShaderProperty", name)
        p["m_Value"] = dict(zip("rgba", rgba))
        p["isMainColor"] = name == main_color
        p["m_ColorMode"] = 1  # HDR
        properties.append(add(p))
        surface_in.append((name, "Vector4MaterialSlot", 1 + i))
    next_surface = 1 + len(cfg["colors"])
    for name, value, target in cfg["floats"]:
        p = prop_common("Vector1ShaderProperty", name)
        p.update({"m_Value": value, "m_FloatType": 0, "m_LiteralFloatMode": False, "m_RangeValues": {"x": 0.0, "y": 1.0},
                  "m_SliderType": 0, "m_SliderPower": 3.0, "m_EnumType": 0, "m_CSharpEnumString": "",
                  "m_EnumNames": ["Default"], "m_EnumValues": [0]})
        properties.append(add(p))
        if target == "surface":
            surface_in.append((name, "Vector1MaterialSlot", next_surface))
            next_surface += 1
        else:
            vertex_in.append((name, 1 + len(vertex_in)))
    snap = prop_common("Vector2ShaderProperty", "SnapResolution")
    snap["m_Value"] = {"x": 320.0, "y": 180.0, "z": 0.0, "w": 0.0}
    properties.append(add(snap))

    nodes = []
    y = -700
    for name, kind, slot_id in surface_in:
        out_kind = "ColorRGBAMaterialSlot" if kind == "Vector4MaterialSlot" else "Vector1MaterialSlot"
        slot(out_kind, "pslot" + name, 0, "Out", 1)
        n = add(node_common("PropertyNode", "pnode" + name, 0, -700, y, 130, 34, ["pslot" + name]))
        n["m_Property"] = ref("prop" + name)
        nodes.append("pnode" + name)
        edges.append(("pnode" + name, 0, "surface", slot_id))
        y += 50
    slot("Vector2MaterialSlot", "pslotSnapResolution", 0, "Out", 1)
    n = add(node_common("PropertyNode", "pnodeSnapResolution", 0, -700, y, 130, 34, ["pslotSnapResolution"]))
    n["m_Property"] = ref("propSnapResolution")
    nodes.append("pnodeSnapResolution")
    y += 50
    vertex_out = 1 + len(vertex_in)
    for name, slot_id in vertex_in:
        slot("Vector1MaterialSlot", "pslot" + name, 0, "Out", 1)
        n = add(node_common("PropertyNode", "pnode" + name, 0, -700, y, 130, 34, ["pslot" + name]))
        n["m_Property"] = ref("prop" + name)
        nodes.append("pnode" + name)
        edges.append(("pnode" + name, 0, "vertex", slot_id))
        y += 50

    for pos in ("posSnap", "posSurface"):
        slot("PositionMaterialSlot", pos + "Slot", 0, "Out", 1, extra={"m_Space": 0})
        n = add(node_common("PositionNode", pos, 0, -700, -950 if pos == "posSnap" else -1000, 140, 130, [pos + "Slot"]))
        n.update({"m_Space": 0, "m_PositionSource": 0})
        nodes.append(pos)

    if vertex_fn:
        slot("Vector3MaterialSlot", "vertIn", 0, "positionOS", 0)
        vertex_slots = ["vertIn"]
        for name, slot_id in vertex_in:
            slot("Vector1MaterialSlot", "vslot" + name, slot_id, name[0].lower() + name[1:], 0)
            vertex_slots.append("vslot" + name)
        slot("Vector3MaterialSlot", "vertOut", vertex_out, "wobbledOS", 1)
        vertex_slots.append("vertOut")
        n = add(node_common("CustomFunctionNode", "vertex", 1, -500, -900, 260, 300, vertex_slots))
        n.update({"m_Name": vertex_fn + " (Custom Function)", "m_SourceType": 0, "m_FunctionName": vertex_fn,
                  "m_FunctionSource": include_guid, "m_FunctionBody": ""})
        nodes.append("vertex")

    # WindShield_Snap_float lives in WindShieldShared.hlsl, which the Core.hlsl includes.
    slot("Vector3MaterialSlot", "snapIn", 0, "positionOS", 0)
    slot("Vector2MaterialSlot", "snapRes", 1, "resolution", 0)
    slot("Vector3MaterialSlot", "snapOut", 2, "snappedOS", 1)
    n = add(node_common("CustomFunctionNode", "snap", 1, -300, -600, 260, 300, ["snapIn", "snapRes", "snapOut"]))
    n.update({"m_Name": "WindShield_Snap (Custom Function)", "m_SourceType": 0, "m_FunctionName": "WindShield_Snap",
              "m_FunctionSource": include_guid, "m_FunctionBody": ""})
    nodes.append("snap")

    slot("Vector3MaterialSlot", "surfPos", 0, "positionOS", 0)
    surface_slots = ["surfPos"]
    for name, kind, slot_id in surface_in:
        slot(kind, "sslot" + name, slot_id, name[0].lower() + name[1:], 0)
        surface_slots.append("sslot" + name)
    color_id = next_surface
    alpha_id = next_surface + 1
    slot("Vector3MaterialSlot", "surfColor", color_id, "color", 1)
    slot("Vector1MaterialSlot", "surfAlpha", alpha_id, "alpha", 1)
    surface_slots += ["surfColor", "surfAlpha"]
    n = add(node_common("CustomFunctionNode", "surface", 1, -300, -300, 260, 300, surface_slots))
    n.update({"m_Name": surface_fn + " (Custom Function)", "m_SourceType": 0, "m_FunctionName": surface_fn,
              "m_FunctionSource": include_guid, "m_FunctionBody": ""})
    nodes.append("surface")

    def block(name, descriptor, kind, display, out_name, stage, extra):
        slot_obj = {"m_SGVersion": 0, "m_Type": "UnityEditor.ShaderGraph." + kind, "m_ObjectId": oid(name + "Slot"), "m_Id": 0,
                    "m_DisplayName": display, "m_SlotType": 0, "m_Hidden": False, "m_HideConnector": False,
                    "m_ShaderOutputName": out_name, "m_StageCapability": stage, "m_CustomBinding": "", "m_Labels": []}
        slot_obj.update(extra)
        add(slot_obj)
        b = node_common("BlockNode", name, 0, 0.0, 0.0, 0.0, 0.0, [name + "Slot"])
        b["m_Name"] = descriptor
        b["m_PreviewExpanded"] = True
        b["m_SerializedDescriptor"] = descriptor
        add(b)

    v3 = {"m_Value": {"x": 0.0, "y": 0.0, "z": 0.0}, "m_DefaultValue": {"x": 0.0, "y": 0.0, "z": 0.0}}
    block("bPos", "VertexDescription.Position", "PositionMaterialSlot", "Position", "Position", 1, dict(v3, m_Space=0))
    block("bNormal", "VertexDescription.Normal", "NormalMaterialSlot", "Normal", "Normal", 1, dict(v3, m_Space=0))
    block("bTangent", "VertexDescription.Tangent", "TangentMaterialSlot", "Tangent", "Tangent", 1, dict(v3, m_Space=0))
    block("bColor", "SurfaceDescription.BaseColor", "ColorRGBMaterialSlot", "Base Color", "BaseColor", 2,
          {"m_Value": {"x": 0.5, "y": 0.5, "z": 0.5}, "m_DefaultValue": {"x": 0.5, "y": 0.5, "z": 0.5}, "m_ColorMode": 0,
           "m_DefaultColor": {"r": 0.5, "g": 0.5, "b": 0.5, "a": 1.0}})
    block("bAlpha", "SurfaceDescription.Alpha", "Vector1MaterialSlot", "Alpha", "Alpha", 2,
          {"m_Value": 1.0, "m_DefaultValue": 1.0, "m_LiteralMode": False})
    nodes += ["bPos", "bNormal", "bTangent", "bColor", "bAlpha"]

    if vertex_fn:
        edges += [("posSnap", 0, "vertex", 0), ("vertex", vertex_out, "snap", 0)]
    else:
        edges += [("posSnap", 0, "snap", 0)]
    edges += [("pnodeSnapResolution", 0, "snap", 1), ("posSurface", 0, "surface", 0),
              ("snap", 2, "bPos", 0), ("surface", color_id, "bColor", 0), ("surface", alpha_id, "bAlpha", 0)]

    add({"m_SGVersion": 1, "m_Type": "UnityEditor.Rendering.Universal.ShaderGraph.UniversalTarget", "m_ObjectId": oid("target"),
         "m_Datas": [], "m_ActiveSubTarget": ref("subtarget"), "m_AllowMaterialOverride": False, "m_SurfaceType": cfg.get("surface_type", 1),
         "m_ZTestMode": 4, "m_ZWriteControl": cfg.get("zwrite_control", 2), "m_AlphaMode": cfg["alpha_mode"], "m_RenderFace": 2, "m_AlphaClip": False,
         "m_CastShadows": False, "m_ReceiveShadows": False, "m_DisableTint": False, "m_Sort3DAs2DCompatible": False,
         "m_AdditionalMotionVectorMode": 0, "m_AlembicMotionVectors": False, "m_SupportsLODCrossFade": False,
         "m_CustomEditorGUI": "", "m_SupportVFX": False})
    add({"m_SGVersion": 2, "m_Type": "UnityEditor.Rendering.Universal.ShaderGraph.UniversalUnlitSubTarget", "m_ObjectId": oid("subtarget"),
         "m_KeepLightingVariants": False, "m_DefaultDecalBlending": True, "m_DefaultSSAO": True})
    add({"m_SGVersion": 0, "m_Type": "UnityEditor.ShaderGraph.CategoryData", "m_ObjectId": oid("category"), "m_Name": "",
         "m_ChildObjectList": [{"m_Id": p["m_ObjectId"]} for p in properties]})

    graph = {"m_SGVersion": 3, "m_Type": "UnityEditor.ShaderGraph.GraphData", "m_ObjectId": oid("graph"),
             "m_Properties": [{"m_Id": p["m_ObjectId"]} for p in properties], "m_Keywords": [], "m_Dropdowns": [],
             "m_CategoryData": [ref("category")], "m_Nodes": [ref(n) for n in nodes], "m_GroupDatas": [], "m_StickyNoteDatas": [],
             "m_Edges": [{"m_OutputSlot": {"m_Node": ref(a), "m_SlotId": sa}, "m_InputSlot": {"m_Node": ref(b), "m_SlotId": sb}}
                         for a, sa, b, sb in edges],
             "m_VertexContext": {"m_Position": {"x": 236.0, "y": -887.0}, "m_Blocks": [ref("bPos"), ref("bNormal"), ref("bTangent")]},
             "m_FragmentContext": {"m_Position": {"x": 236.0, "y": -687.0}, "m_Blocks": [ref("bColor"), ref("bAlpha")]},
             "m_PreviewData": {"serializedMesh": {"m_SerializedMesh": "{\"mesh\":{\"instanceID\":0}}", "m_Guid": ""}, "preventRotation": False},
             "m_Path": "Shader Graphs", "m_GraphPrecision": 1, "m_PreviewMode": 2, "m_OutputNode": {"m_Id": ""}, "m_SubDatas": [],
             "m_ActiveTargets": [ref("target")]}

    ids = [o["m_ObjectId"] for o in objects] + [graph["m_ObjectId"]]
    assert len(ids) == len(set(ids)), "duplicate object id"
    with open(cfg["out_path"], "w", encoding="utf-8", newline="\n") as f:
        f.write(json.dumps(graph, indent=4) + "\n\n")
        f.write("\n\n".join(json.dumps(o, indent=4) for o in objects) + "\n")
    print("wrote", cfg["out_path"], len(objects) + 1, "objects")
