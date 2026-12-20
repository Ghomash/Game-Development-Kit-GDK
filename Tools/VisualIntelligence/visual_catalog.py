#!/usr/bin/env python3
"""Build a versioned visual evidence sidecar for existing GDK object keys.
No Unity imports, vendor edits, model calls or fabricated render evidence.
"""
import argparse, csv, hashlib, json, re, sys, subprocess
from collections import Counter
from pathlib import Path

DOC = Path("Assets/GDK/Documentation/PackageDocs")
OUT = DOC / "VisualIntelligence"
ROOTS = {"epic_toon_fx": Path("Assets/GDK/Assets/Epic Toon FX"),
         "gui_kit": Path("Assets/GDK/Assets/GUI Kit Casual Game"),
         "allin1": Path("Assets/GDK/Plugins/AllIn1SpriteShader")}
SOURCE = {"epic_toon_fx": "Epic_Toon_FX_VisualCatalog.csv", "gui_kit": "GUI_Kit_Casual_Game_VisualCatalog.csv"}
SCHEMA = 3
def digest(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()
def write_jsonl(path, rows):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text("".join(json.dumps(r, ensure_ascii=False, sort_keys=True)+"\n" for r in rows), encoding="utf-8")
def read_jsonl(path):
    return [json.loads(l) for l in path.read_text(encoding="utf-8").splitlines() if l.strip()]
def guid(path):
    return re.search(r"^guid:\s*([0-9a-f]{32})$",path.read_text(encoding="utf-8-sig"),re.M)[1]
def meta_path(path):
    return Path(str(path)+".meta")
def split(s):
    return [x for x in (s or "").split(";") if x]
def num(s):
    return float(s) if s else None
def vocabulary(src,kind):
    text=(src["search_terms"]+" "+src["suggested_role_name_inferred"]+" "+src["relative_path"]).lower()
    rules={
        "reward":["reward","coin","gold","chest","confetti","celebrat","gem","levelup","level up"],
        "damage":["impact","damage","hit","blood","slash","explosion","splat"],
        "movement":["trail","dash","speed","wind","wave"],
        "magic":["magic","spell","portal","aura","energy"],
        "ambient":["smoke","cloud","rain","snow","fire","bubble"],
        "selection":["select","focus","highlight","outline"],
        "navigation":["arrow","back","close","next","prev"],
        "action_button":["button","btn"],
        "panel_background":["panel","popup","background","_bg"],
        "inventory_item":["item","inventory","equipment","icon"],
        "progress":["progress","gauge","bar","level"],
        "store":["shop","purchase","buy","price","sale"],
        "status":["lock","disabled","check","warning","fail","success"]}
    roles=sorted(k for k,terms in rules.items() if any(t in text for t in terms))
    motion_rules={"radial":["burst","explos","radial"],"directional":["directional","trail","missile"],"rising":["rising","rise","upward"],"falling":["rain","fall","drip"],"rotating":["rotate","circling","spin"],"looping":["loop"]}
    motion=sorted(k for k,terms in motion_rules.items() if any(t in text for t in terms)) if kind=="vfx_prefab" else []
    return roles,motion
def source_version(root):
    try:
        return subprocess.check_output(["git","-C",str(root),"rev-parse","HEAD"],text=True,stderr=subprocess.DEVNULL).strip()
    except (OSError,subprocess.CalledProcessError):
        return "unknown"
def build_assets(root, version):
    records=[]
    for pkg, filename in SOURCE.items():
        with (root/DOC/filename).open(encoding="utf-8-sig",newline="") as f:
            for src in csv.DictReader(f):
                rel=Path(src["relative_path"])
                if rel.is_absolute() or ".." in rel.parts: raise ValueError(f"unsafe path {rel}")
                path=ROOTS[pkg]/rel
                p=root/path
                key=src["object_key"]
                g, local=key.split(":")
                if not p.is_file() or guid(meta_path(p))!=g: raise ValueError(f"Missing or mismatched {key}: {path}")
                kind=src.get("kind") or "vfx_prefab"
                # Source file, not live Unity import; local ID is inherited, not independently proven.
                mode=re.search(r"^\s*spriteMode:\s*(\d+)",meta_path(p).read_text(errors="replace"),re.M)
                single=kind=="sprite" and mode is not None and mode[1]=="1" and local=="21300000"
                roles,motion=vocabulary(src,kind)
                tags=sorted(set(re.findall(r"[a-z0-9]+", (src["search_terms"]+" "+src["suggested_role_name_inferred"]).lower())))
                dependencies=split(src.get("material_paths"))+split(src.get("texture_dependencies"))+split(src.get("sprite_texture_dependencies"))
                record=dict(schema_version=SCHEMA,package=pkg,package_version=None,source_revision=version,
                    object_key=key,guid=g,local_id=local,path=path.as_posix(),name=src.get("object_name") or rel.stem,kind=kind,
                    family=src.get("family") or rel.parent.name,subfamily=src.get("subfamily") or rel.parent.as_posix(),
                    semantic_tags_inferred=tags,role_tags_inferred=roles,motion_tags_inferred=motion,classification_evidence="keyword heuristic; inspect actual visuals",suggested_role_inferred=src["suggested_role_name_inferred"],
                    color_name_hint=src.get("color_name_hint") or None,style_name_hint=src.get("style_name_hint") or None,
                    dimension_hint=src.get("dimension_folder") or None,texture_motifs_v2=src.get("observed_texture_motifs") or None,
                    components_v2=split(src.get("components")),dependency_paths_v2=[(ROOTS[pkg]/d).as_posix() for d in dependencies],
                    source_sha256=digest(p),meta_sha256=digest(meta_path(p)),identity_evidence="GUID verified in .meta; local ID inherited from V2 manifest",
                    visual_evidence="E2_source_pixels" if kind in ("sprite","preview_reference") else "E0_name_and_dependency_inference",
                    source_image_is_single_sprite=single,production_candidate=kind!="preview_reference" and not ("ResourcesData/Fonts/" in rel.as_posix()),
                    pixel_features_v2=dict(width=num(src.get("width_px")),height=num(src.get("height_px")),alpha_visible_fraction=num(src.get("visible_fraction_alpha32")),palette=split(src.get("approx_palette_hex")),bbox=src.get("normalized_visible_bbox_top_left") or None,border_xyzw=src.get("texture_importer_border_xyzw") or None),
                    loop_hint_v2={"True":True,"False":False}.get(src.get("loops_particles_manifest")),
                    existing_review=src.get("existing_review") or None,render_status="not_run",source_evidence_v2=src["evidence"])
                records.append(record)
    return sorted(records,key=lambda r:(r["package"],r["path"],r["object_key"]))

def build_shaders(root,version):
    base=ROOTS["allin1"]
    shader=base/"Shaders/AllIn1SpriteShader.shader"
    p=root/shader
    content=p.read_text(encoding="utf-8-sig")
    inspector=(root/base/"Scripts/Editor/AllIn1SpriteShaderMaterialInspector.cs").read_text(encoding="utf-8-sig")
    keywords=re.findall(r"^\s*#pragma shader_feature(?:_local)?\s+([A-Z0-9_]+)",content,re.M)
    props={}
    numbered={}
    for line in content.splitlines():
        m=re.match(r"\s*(?:\[[^\]]+\]\s*)*(_\w+)\s*\(\"([^\"]*)\",\s*(Range\([^)]*\)|\w+)\)\s*=\s*(.*?)(?:\s*//\s*(\d+))?\s*$",line)
        if not m: continue
        name,label,typ,default,index=m.groups()
        item={"name":name,"label":label,"type":typ,"default_source":default.strip()}
        if typ.startswith("Range"):
            item["range"]=[float(x) for x in typ[6:-1].split(",")]
        props[name]=item
        if index: numbered[int(index)]=name
    groups={}
    for m in re.finditer(r'GenericEffect\("([^"]+)",\s*"([A-Z0-9_]+)",\s*(-?\d+),\s*(-?\d+)',inspector):
        label,k,a,b=m.groups()
        groups[k]=(label,[numbered[i] for i in range(int(a),int(b)+1) if i in numbered])
    # Explicit inspector-specialized groups and optional modifiers; only existing properties retained.
    special={
        "GLOW_ON":("Glow",["_Glow","_GlowColor","_GlowGlobal"]),
        "OUTBASE_ON":("Outline",["_OutlineWidth","_OutlineColor","_OutlineAlpha"]),
        "INNEROUTLINE_ON":("Inner Outline",["_InnerOutlineThickness","_InnerOutlineColor","_InnerOutlineAlpha"]),
        "GRADIENT_ON":("Gradient",["_GradBlend","_GradTopLeftCol","_GradBotLeftCol"]),
        "GRADIENT2COL_ON":("Two-color Gradient",["_GradBlend","_GradTopLeftCol","_GradBotLeftCol"]),
        "RADIALGRADIENT_ON":("Radial Gradient",["_GradBlend","_GradBoostX","_GradBoostY"]),
        "CHANGECOLOR_ON":("Change Color",["_ColorChangeTolerance","_ColorChangeTarget","_ColorChangeNewCol"]),
        "COLORRAMP_ON":("Color Ramp",["_ColorRampLuminosity","_ColorRampTex"]),
        "GREYSCALE_ON":("Greyscale",["_GreyscaleBlend","_GreyscaleLuminosity","_GreyscaleTintColor"]),
        "POSTERIZE_ON":("Posterize",["_PosterizeNumColors","_PosterizeGamma"]),
        "BLUR_ON":("Blur",["_BlurIntensity"]),
        "OVERLAY_ON":("Overlay",["_OverlayBlend","_OverlayTex"]),
        "OVERLAYMULT_ON":("Multiply Overlay",["_OverlayBlend","_OverlayTex"]),
        "WIND_ON":("Wind",["_GrassWind","_GrassSpeed"]),
        "FADE_ON":("Dissolve",["_FadeAmount","_FadeBurnWidth","_FadeTex"]),
        "HITEFFECT_ON":("Hit Flash",["_HitEffectBlend","_HitEffectColor"]),
        "SHINE_ON":("Shine",["_ShineLocation","_ShineWidth","_ShineGlow"]),
        "HSV_ON":("Hue Shift",["_HsvShift","_HsvSaturation","_HsvBright"])}
    groups.update(special)
    parents={"GLOWTEX_ON":"GLOW_ON","OUTTEX_ON":"OUTBASE_ON","OUTDIST_ON":"OUTBASE_ON","OUTBASE8DIR_ON":"OUTBASE_ON","OUTBASEPIXELPERF_ON":"OUTBASE_ON","ONLYOUTLINE_ON":"OUTBASE_ON","ONLYINNEROUTLINE_ON":"INNEROUTLINE_ON","COLORRAMPOUTLINE_ON":"COLORRAMP_ON","GREYSCALEOUTLINE_ON":"GREYSCALE_ON","POSTERIZEOUTLINE_ON":"POSTERIZE_ON","BLURISHD_ON":"BLUR_ON","MANUALWIND_ON":"WIND_ON"}
    rows=[]
    for k in dict.fromkeys(keywords):
        label,names=groups.get(k,(k.removesuffix("_ON").replace("_"," ").title(),[]))
        selected=[props[x] for x in names if x in props]
        primary=next((x for x in selected if "range" in x),None)
        values=[] if not primary else [round(primary["range"][0]+(primary["range"][1]-primary["range"][0])*f,5) for f in (0.25,0.5,0.75)]
        rows.append(dict(schema_version=SCHEMA,package="allin1",package_version=None,source_revision=version,kind="shader_keyword",path=shader.as_posix(),
            guid=guid(meta_path(p)),object_key=guid(meta_path(p))+":"+k,keyword=k,required_keywords=[parents[k]] if k in parents else [],
            name=label,properties=selected,sweep_property=primary["name"] if primary else "",sweep_values=values,source_sha256=digest(p),meta_sha256=digest(meta_path(p)),
            visual_evidence="E0_shader_source_not_rendered",render_status="not_run",mapping_evidence="source declaration + inspector group; unmapped modifier has no parameter sweep",
            compatibility="Verify shader.isSupported and active render pipeline; no mobile performance claim"))
    variants=[]
    for variant in sorted((root/base/"Shaders").glob("*.shader")):
        v=variant.read_text(encoding="utf-8-sig")
        declared=re.findall(r"^\s*#pragma shader_feature(?:_local)?\s+([A-Z0-9_]+)",v,re.M)
        names=re.findall(r'(?m)^\s*Shader\s+"([^"]+)"',v)
        variants.append({"path":variant.relative_to(root).as_posix(),"name":names[0] if names else None,
                         "declared_keywords":sorted(set(declared)),"source_sha256":digest(variant),
                         "guid":guid(meta_path(variant)),"support_status":"not_tested"})
    return rows, list(props.values()),variants

def build(root):
    ver=source_version(root)
    assets=build_assets(root,ver)
    shaders,props,variants=build_shaders(root,ver)
    for pkg in SOURCE:
        write_jsonl(root/OUT/(pkg+".jsonl"),[x for x in assets if x["package"]==pkg])
    write_jsonl(root/OUT/"shader_effects.jsonl",shaders)
    write_jsonl(root/OUT/"shader_properties.jsonl",props)
    write_jsonl(root/OUT/"shader_variants.jsonl",variants)
    summary={"schema_version":SCHEMA,"revision":ver,"asset_records":dict(Counter(x["kind"] for x in assets)),
             "shader_keywords":len(shaders),"shader_properties":len(props),"shader_variants":len(variants),"single_sprite_source_files":sum(x["source_image_is_single_sprite"] for x in assets),
             "rendered_in_unity":0,"note":"Source snapshot; Unity evidence written separately; commercial package versions unknown."}
    (root/OUT/"summary.json").write_text(json.dumps(summary,indent=2)+"\n")
    return summary

def validate(root):
    assets=[r for pkg in SOURCE for r in read_jsonl(root/OUT/(pkg+".jsonl"))]
    shaders=read_jsonl(root/OUT/"shader_effects.jsonl")
    keys=[r["object_key"] for r in assets+shaders]
    assert len(keys)==len(set(keys)), "duplicate object key"
    assert all(r["schema_version"]==SCHEMA for r in assets+shaders)
    for r in assets+shaders:
        p=root/r["path"]
        assert p.is_file() and guid(meta_path(p))==r["guid"], r["path"]
        assert digest(p)==r["source_sha256"] and digest(meta_path(p))==r["meta_sha256"], "stale: "+r["path"]
        assert r["render_status"]=="not_run"
    propnames={p["name"] for p in read_jsonl(root/OUT/"shader_properties.jsonl")}
    assert all(not r["sweep_property"] or r["sweep_property"] in propnames for r in shaders)
    return {"validated_assets":len(assets),"validated_shader_keywords":len(shaders),"unique_keys":len(keys)}

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("command",choices=["build","validate"])
    parser.add_argument("--root",type=Path,default=Path(__file__).resolve().parents[2])
    args=parser.parse_args()
    print(json.dumps((build if args.command=="build" else validate)(args.root.resolve()),indent=2))
if __name__=="__main__": main()
