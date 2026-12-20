#!/usr/bin/env python3
"""Phase 4 curated, reproducible recipes bound to V3 asset keys.
Recipes are authored starting points; no Unity execution or visual-quality claim.
"""
import argparse,json,re
from collections import Counter
from pathlib import Path
from visual_catalog import OUT,read_jsonl,write_jsonl,digest,guid,meta_path
RDIR=OUT/"Recipes"
# title, keyword, set floats, animated property/from/to/duration or None, guidance
SHADERS=[
("soft_selection","OUTBASE_ON",{"_OutlineWidth":.012,"_OutlineAlpha":.9},None,"Keep a thin outline; test atlas padding."),
("bold_selection","OUTBASE_ON",{"_OutlineWidth":.027,"_OutlineAlpha":1},None,"Reserve stronger outline for focus."),
("inner_focus","INNEROUTLINE_ON",{"_InnerOutlineThickness":.6,"_InnerOutlineAlpha":.8},None,"Use when outer silhouette must remain unchanged."),
("reward_glow","GLOW_ON",{"_Glow":3,"_GlowGlobal":1},("_Glow",.5,3,.35),"Bloom is scene-dependent."),
("rare_item_glow","GLOW_ON",{"_Glow":1.5,"_GlowGlobal":1},None,"Subtle rarity accent."),
("hit_flash","HITEFFECT_ON",{"_HitEffectBlend":0},("_HitEffectBlend",.85,0,.15),"Restore after hit; never flash continuously."),
("gentle_flash","HITEFFECT_ON",{"_HitEffectBlend":0},("_HitEffectBlend",.35,0,.2),"Reduced-intensity impact."),
("dissolve_exit","FADE_ON",{"_FadeAmount":-.1,"_FadeBurnWidth":.06},("_FadeAmount",-.1,1,.55),"Use separate gameplay lifecycle; assign noise."),
("dissolve_enter","FADE_ON",{"_FadeAmount":1,"_FadeBurnWidth":.05},("_FadeAmount",1,-.1,.55),"Reset before reuse; assign noise."),
("locked_item","GREYSCALE_ON",{"_GreyscaleBlend":1,"_GreyscaleLuminosity":0},None,"Pair with a lock icon or label."),
("muted_item","GREYSCALE_ON",{"_GreyscaleBlend":.55,"_GreyscaleLuminosity":.1},None,"Less emphasis, not disabled logic."),
("hue_variant","HSV_ON",{"_HsvShift":35,"_HsvSaturation":1,"_HsvBright":1},None,"Inspect actual resulting color."),
("cool_variant","HSV_ON",{"_HsvShift":180,"_HsvSaturation":.9,"_HsvBright":1},None,"Hue shift, not guaranteed blue."),
("low_saturation","HSV_ON",{"_HsvSaturation":.5,"_HsvBright":.9},None,"Background/supporting sprite."),
("negative_pulse","NEGATIVE_ON",{"_NegativeAmount":0},("_NegativeAmount",.35,0,.25),"Brief stylized state only."),
("pixel_transition","PIXELATE_ON",{"_PixelateSize":128},("_PixelateSize",12,128,.5),"Test sprite resolution; UV sampling can vary."),
("posterized_icon","POSTERIZE_ON",{"_PosterizeNumColors":6,"_PosterizeGamma":1},None,"Check readability."),
("soft_blur","BLUR_ON",{"_BlurIntensity":2},None,"Do not blur interactive labels."),
("motion_accent","MOTIONBLUR_ON",{"_MotionBlurAngle":0,"_MotionBlurDist":.18},("_MotionBlurDist",.18,0,.18),"Direction must match movement."),
("ghost_sprite","GHOST_ON",{"_GhostColorBoost":1,"_GhostTransparency":.45},None,"Keep silhouette legible."),
("alpha_rim","ALPHAOUTLINE_ON",{"_AlphaOutlinePower":1.3,"_AlphaOutlineBlend":.65,"_AlphaOutlineGlow":1},None,"Check alpha edges."),
("hologram","HOLOGRAM_ON",{"_HologramStripesAmount":.25,"_HologramStripesSpeed":1,"_HologramMinAlpha":.4,"_HologramMaxAlpha":1},None,"Time-driven; do not rely on this alone for state."),
("chromatic_accent","CHROMABERR_ON",{"_ChromAberrAmount":.035,"_ChromAberrAlpha":.45},("_ChromAberrAmount",.035,0,.2),"Keep subtle; avoid small text."),
("glitch_accent","GLITCH_ON",{"_GlitchAmount":0},("_GlitchAmount",1.3,0,.18),"Optional reduced-motion fallback."),
("drop_shadow","SHADOW_ON",{"_ShadowX":.025,"_ShadowY":-.025,"_ShadowAlpha":.5},None,"Verify padding and sorting."),
("metal_shine","SHINE_ON",{"_ShineLocation":0,"_ShineWidth":.12,"_ShineGlow":1.8},("_ShineLocation",0,1,.65),"Single sweep on success."),
("subtle_shine","SHINE_ON",{"_ShineLocation":0,"_ShineWidth":.18,"_ShineGlow":.7},("_ShineLocation",0,1,.85),"Suitable for small highlight."),
("contrast_boost","CONTRAST_ON",{"_Contrast":1.2,"_Brightness":.04},None,"Check light and dark backgrounds."),
("cutout","ALPHACUTOFF_ON",{"_AlphaCutoffValue":.35},None,"Hard edge may remove soft details."),
("rounded_alpha","ALPHAROUND_ON",{"_AlphaRoundThreshold":.35},None,"Test source transparency."),
("hand_drawn","DOODLE_ON",{"_HandDrawnAmount":.6,"_HandDrawnSpeed":2},None,"Optional stylization, not for text."),
("gentle_wind","WIND_ON",{"_GrassWind":1.5,"_GrassSpeed":1},None,"Requires suitable anchored artwork."),
("ripple","ROUNDWAVEUV_ON",{"_RoundWaveStrength":.04,"_RoundWaveSpeed":1},None,"Avoid UI controls."),
("wave","WAVEUV_ON",{"_WaveAmount":2,"_WaveSpeed":1,"_WaveStrength":.2,"_WaveX":1},None,"Check UV borders."),
("uv_offset","OFFSETUV_ON",{"_OffsetUvX":.03,"_OffsetUvY":0},None,"Requires padding/repeat as applicable."),
("horizontal_reveal","CLIPPING_ON",{"_ClipUvRight":1},("_ClipUvRight",1,0,.45),"Direction is shader-specific; inspect preview."),
("radial_reveal","RADIALCLIPPING_ON",{"_RadialStartAngle":0,"_RadialClip":0},("_RadialClip",0,360,.65),"Inspect fill orientation."),
("scrolling_surface","TEXTURESCROLL_ON",{"_TextureScrollXSpeed":.2,"_TextureScrollYSpeed":0},None,"Only repeating assets."),
("zoom_accent","ZOOMUV_ON",{"_ZoomUvAmount":1},("_ZoomUvAmount",1.3,1,.25),"UV zoom, not Transform scale."),
("distortion","DISTORT_ON",{"_DistortAmount":.08,"_DistortTexXSpeed":.5,"_DistortTexYSpeed":.3},None,"Assign noise texture; verify edges."),
("warp","WARP_ON",{"_WarpStrength":.015,"_WarpSpeed":1,"_WarpScale":.5},None,"Subtle world deformation."),
("twist","TWISTUV_ON",{"_TwistUvAmount":0,"_TwistUvPosX":.5,"_TwistUvPosY":.5,"_TwistUvRadius":.8},("_TwistUvAmount",.5,0,.35),"Avoid clipping the silhouette."),
("rotate_uv","ROTATEUV_ON",{"_RotateUvAmount":0},("_RotateUvAmount",0,1.57,.5),"Texture rotation, not object rotation."),
("fisheye","FISHEYE_ON",{"_FishEyeUvAmount":0},("_FishEyeUvAmount",.15,0,.3),"Brief stylized deformation."),
("pinch","PINCH_ON",{"_PinchUvAmount":0},("_PinchUvAmount",.12,0,.3),"Subtle compression effect.")]
# Explicit theme combinations; every layer has start delay, duration and scale.
VFX=[
("coin_pickup","MoneyCoinBlast","SparkExplosionYellow",.12,.8,.55),
("gem_pickup","StarBurst","SparkExplosionBlue",.1,.7,.5),
("chest_open","MagicSoftExplosionYellow","MoneyCoinBlast",.2,1.2,.9),
("rare_reward","StarExplosionPink","MagicBuffBlue",.15,1.1,.8),
("level_up","MagicNovaYellow","ConfettiBlastBlue",.25,2,1.05),
("victory","ConfettiBlastBlue","StarExplosionOrange",.25,2.4,1.3),
("quest_complete","BigStarFilled","SparkExplosionYellow",.12,1.3,.8),
("achievement","StarBurst","MagicEnchantYellow",.18,1.4,.8),
("heal_small","HealOnce","HeartPoof",.1,.85,.55),
("heal_big","HealBig","HeartExplosion",.18,1.5,1.0),
("heal_nova","HealNova","MagicBuffGreen",.18,1.3,.9),
("shield_blue","ShieldBlue","MagicBuffBlue",.05,2,.8),
("shield_green","ShieldGreen","MagicBuffGreen",.05,2,.8),
("shield_break","MagicExplosionBlue","SparkRadialExplosionBlue",.08,1.1,.75),
("magic_cast_blue","MagicCircleBlue","MagicEnchantBlue",.2,1.5,.9),
("magic_cast_green","MagicCircleGreen","MagicEnchantGreen",.2,1.5,.9),
("magic_cast_yellow","MagicCircleYellow","MagicEnchantYellow",.2,1.5,.9),
("magic_impact","MagicExplosionPink","MagicSoftExplosionPink",.09,1.1,.8),
("frost_impact","FrostExplosionBlue","SparkExplosionBlue",.08,1,.7),
("electric_impact","LightningExplosionYellow","SparkRadialExplosionYellow",.06,1,.8),
("fire_impact","SmallExplosionFire","SmokeBurstDark",.1,1.2,.75),
("water_impact","LiquidExplosionWater","WaterRipple",.1,1.1,.8),
("acid_impact","LiquidExplosionAcid","CloudExplosionGreen",.12,1.1,.7),
("rock_impact","DustDirtyPoof","SmallExplosionFire",.04,.9,.55),
("metal_hit","MetalHit2D","SparkExplosion2D",.05,.65,.5),
("stun","StunExplosion","StarBurst2D",.15,1,.65),
("heavy_hit","SpikyExplosionFire","SmokeBurstDark",.12,1.3,1),
("enemy_disappear","SoulExplosionPurple","SmokeBurstWhite",.15,1.3,.8),
("dash_start","DustDirtyPoofSoft","SparkExplosionBlue",.1,.8,.5),
("landing","DustDirtyPoof","SmokeBurstWhite",.08,.8,.55),
("splash_small","WaterSurfaceSplashSmall","WaterRipple",.1,.9,.5),
("splash_large","WaterSurfaceSplash","BubbleBlastUnderwater",.12,1.5,.9),
("portal_blue","SimplePortalBlue","MagicNovaBlue",.15,2.4,1),
("portal_gold","SimplePortalGold","MagicNovaYellow",.15,2.4,1),
("portal_purple","SpinPortalPurple","MysticExplosionPurple",.2,2.4,1),
("ambient_fire","CartoonFireTorchRed","SmokeWhiteSoft",.15,5,.65),
("ambient_magic","FireFliesBlue","MagicAuraBlue",.15,5,.7),
("ambient_water","WaterFall2D","WaterRipple",.15,4,.65),
("balloon_pop","BalloonPopExplosion","StarPoof",.1,.85,.6),
("heart_reward","EmojiHeart","HeartPoof",.15,1.1,.7),
("bonus_coins","MoneyCoinDirectional","SparkRadialExplosionYellow",.15,1.3,.8),
("boss_defeat","ExplosionNovaFire","SmokeExplosionDark",.25,2.2,1.3)]
# 25 distinct screen patterns; normalized anchors in lower-left coordinate convention.
# Slot: name, sprite, rect, caption, role, binding.
def S(name,sprite,rect,label="",role="decoration",bind=""):return (name,sprite,rect,label,role,bind)
def title(text):return S("title","",(0.1,.87,.9,.96),text,"heading")
def button(name,label,rect=(.22,.08,.78,.17),sprite="button_green",bind=""):return S(name,sprite,rect,label,"action",bind or name)
def panel(rect=(.08,.2,.92,.97)):return S("panel","popup_bg",rect,role="panel")
def info(name,label,rect):return S(name,"common_white_box",rect,label,"content",name)
def icon(name,sprite,rect,bind=""):return S(name,sprite,rect,"","icon",bind)
def grid(n,cols,rect=(.12,.25,.88,.79),sprite="reward_menu_bg",icons=False,label_prefix="Item"):
    x,y,x2,y2=rect; rows=(n+cols-1)//cols; dx=(x2-x)/cols; dy=(y2-y)/rows
    slots=[]
    samples=["reward_icon_gold","reward_icon_gem","reward_icon_energy","reward_icon_chest","reward_icon_glove"]
    for i in range(n):
        l=x+i%cols*dx+.008;b=y2-(i//cols+1)*dy+.008;rr=x+(i%cols+1)*dx-.008;t=y2-i//cols*dy-.008
        slots.append(S(f"cell{i+1}",sprite,(l,b,rr,t),"" if icons else f"{label_prefix} {i+1}","content",f"items[{i}]"))
        if icons:
            slots.append(icon(f"cell{i+1}_icon",samples[i%len(samples)],(l+(rr-l)*.2,b+(t-b)*.28,rr-(rr-l)*.2,t-(t-b)*.1),f"items[{i}].icon"))
            slots.append(S(f"cell{i+1}_label","",(l+.009,b+.007,rr-.009,b+(t-b)*.27),f"{label_prefix} {i+1}","body",f"items[{i}].label"))
    return slots
UI=[
("main_menu","Main menu",[title("Adventure"),icon("hero","reward_icon_chest",(.26,.41,.74,.72)),button("play","PLAY",(.2,.25,.8,.35)),button("settings","Settings",(.26,.12,.74,.21),"button_blue")]),
("shop","Shop",[title("Shop"),icon("currency","top_status_icon_gold",(.77,.78,.87,.86),"currency"),*grid(6,2,icons=True),button("purchase","Buy")]),
("inventory","Inventory",[title("Inventory"),*grid(12,3,icons=True),button("equip","Equip")]),
("stage_select","Stage selection",[title("Choose stage"),*grid(9,3,label_prefix="Stage"),button("start","Start")]),
("reward_popup","Reward popup",[panel(),title("Reward"),icon("reward","reward_icon_gold",(.34,.48,.66,.72),"reward"),info("amount","+500",(.25,.34,.75,.44)),button("claim","Claim",(.24,.23,.76,.32))]),
("gameplay_hud","Gameplay HUD",[S("health_label","",(.04,.86,.14,.95),"HP","body"),S("health","character_lv_bar",(.16,.88,.62,.94),"Health","progress","health"),icon("gold","top_status_icon_gold",(.75,.88,.85,.96),"currency"),button("pause","II",(.86,.87,.98,.97),"button_blue"),button("skill","Skill",(.72,.04,.96,.16),"button_blue")]),
("pause_menu","Pause menu",[panel(),title("Paused"),button("resume","Resume",(.2,.58,.8,.68)),button("restart","Restart",(.2,.43,.8,.53),"button_blue"),button("exit","Exit",(.2,.28,.8,.38),"button_red")]),
("settings","Settings",[panel(),title("Settings"),info("music","Music",(.16,.65,.72,.75)),icon("music_toggle","checkbox_on",(.75,.65,.85,.75),"music"),info("sound","Sound",(.16,.49,.72,.59)),icon("sound_toggle","checkbox_on",(.75,.49,.85,.59),"sound"),button("apply","Apply",(.2,.28,.8,.39))]),
("victory","Victory",[title("Victory!"),icon("reward","reward_icon_chest",(.3,.48,.7,.75)),info("score","Score",(.18,.34,.82,.44)),button("continue","Continue",(.2,.16,.8,.27))]),
("defeat","Defeat",[panel(),title("Try again"),info("score","Best score",(.18,.53,.82,.64)),button("retry","Retry",(.2,.35,.8,.46)),button("home","Home",(.2,.22,.8,.31),"button_blue")]),
("daily_rewards","Daily rewards",[title("Daily rewards"),*grid(7,3,icons=True,label_prefix="Day"),button("claim","Claim")]),
("quest_list","Quest list",[title("Quests"),*grid(4,1,label_prefix="Quest"),button("claim","Collect")]),
("upgrade","Upgrade",[panel(),title("Upgrade"),icon("item","reward_icon_gem",(.32,.54,.68,.76),"item"),info("stats","Level 1 → 2",(.17,.43,.83,.53)),info("cost","Cost: 100",(.17,.32,.83,.42)),button("upgrade","Upgrade",(.2,.21,.8,.29))]),
("character_select","Character select",[title("Characters"),icon("selected","icon_thumbnail",(.34,.59,.66,.83),"selected"),*grid(4,2,(.12,.26,.88,.57),label_prefix="Hero"),button("select","Select")]),
("leaderboard","Leaderboard",[title("Ranking"),*grid(5,1,label_prefix="Rank"),button("back","Back",sprite="button_blue")]),
("profile","Profile",[title("Profile"),icon("avatar","icon_thumbnail",(.35,.63,.65,.84),"avatar"),info("name","Player",(.18,.5,.82,.61)),info("level","Level",(.18,.38,.82,.48)),info("score","High score",(.18,.26,.82,.36)),button("back","Back",sprite="button_blue")]),
("loading","Loading",[icon("logo","reward_icon_chest",(.3,.48,.7,.73)),S("progress","character_lv_bar",(.12,.22,.88,.28),"Loading","progress","progress"),S("message","",(.1,.13,.9,.2),"Preparing game","body","message")]),
("tutorial","Tutorial",[panel(),title("How to play"),icon("hint","common_info_btn",(.38,.57,.62,.76)),info("instruction","Tap to collect",(.17,.38,.83,.52)),button("next","Next",(.2,.23,.8,.32))]),
("confirm_purchase","Confirm purchase",[panel(),title("Confirm purchase"),icon("item","reward_icon_gem",(.36,.57,.64,.76),"item"),info("price","Price",(.17,.43,.83,.54)),button("cancel","Cancel",(.14,.25,.47,.36),"button_gray"),button("confirm","Buy",(.53,.25,.86,.36))]),
("insufficient_currency","Insufficient currency",[panel(),title("Not enough coins"),icon("currency","reward_icon_gold",(.36,.57,.64,.75)),info("message","More coins needed",(.16,.43,.84,.54)),button("shop","Open shop",(.2,.24,.8,.35),"button_blue")]),
("network_error","Network error",[panel(),title("Connection lost"),icon("error","icon_network_error",(.37,.56,.63,.75)),info("message","Check connection",(.17,.4,.83,.52)),button("retry","Retry",(.2,.24,.8,.35))]),
("mailbox","Mailbox",[title("Inbox"),*grid(4,1,label_prefix="Mail"),button("collect_all","Collect all")]),
("battle_pass","Battle pass",[title("Season pass"),S("progress","character_lv_bar",(.14,.79,.86,.84),"Progress","progress","progress"),*grid(8,2,(.12,.24,.88,.76),label_prefix="Tier"),button("claim","Claim")]),
("currency_hud","Currency HUD",[S("gold_bg","top_status_bg_white",(.05,.87,.46,.96),"","panel"),icon("gold","top_status_icon_gold",(.06,.88,.15,.95)),S("gold_value","",(.17,.88,.44,.95),"100","dark_text","gold"),S("gem_bg","top_status_bg_white",(.54,.87,.95,.96),"","panel"),icon("gem","top_status_icon_gem",(.55,.88,.64,.95)),S("gem_value","",(.66,.88,.93,.95),"25","dark_text","gems")]),
("toast","Toast",[S("toast","toast_popup_bg",(.12,.08,.88,.18),"Item collected","content","message")])]
# Explicit presentation event map: shader affects a separately supplied world renderer, not arbitrary UI.
CROSS=[
("coin_collected","reward_popup","coin_pickup","subtle_shine"),("gem_collected","reward_popup","gem_pickup","reward_glow"),("chest_opened","reward_popup","chest_open","metal_shine"),("rare_unlocked","inventory","rare_reward","rare_item_glow"),("level_up","upgrade","level_up","reward_glow"),("victory","victory","victory","metal_shine"),("quest_completed","quest_list","quest_complete","soft_selection"),("achievement_unlocked","reward_popup","achievement","rare_item_glow"),("health_restored","gameplay_hud","heal_small","gentle_flash"),("full_heal","gameplay_hud","heal_big","reward_glow"),("heal_area","gameplay_hud","heal_nova","reward_glow"),("shield_activated","gameplay_hud","shield_blue","alpha_rim"),("shield_broken","gameplay_hud","shield_break","hit_flash"),("spell_activated","gameplay_hud","magic_cast_blue","hologram"),("spell_impact","gameplay_hud","magic_impact","hit_flash"),("frost_hit","gameplay_hud","frost_impact","cool_variant"),("electric_hit","gameplay_hud","electric_impact","chromatic_accent"),("enemy_hit","gameplay_hud","metal_hit","hit_flash"),("enemy_defeated","gameplay_hud","enemy_disappear","dissolve_exit"),("dash","gameplay_hud","dash_start","motion_accent"),("landing","gameplay_hud","landing","gentle_flash"),("water_entered","gameplay_hud","splash_small","ripple"),("portal_entered","loading","portal_blue","dissolve_exit"),("portal_exited","gameplay_hud","portal_gold","dissolve_enter"),("fire_environment","gameplay_hud","ambient_fire","gentle_wind"),("magical_zone","gameplay_hud","ambient_magic","warp"),("bonus_collected","currency_hud","bonus_coins","subtle_shine"),("boss_defeated","victory","boss_defeat","dissolve_exit"),("purchase_success","reward_popup","coin_pickup","reward_glow"),("daily_claimed","daily_rewards","quest_complete","metal_shine")]
def load(root):
    cat={k:read_jsonl(root/OUT/(k+".jsonl")) for k in ("gui_kit","epic_toon_fx","shader_effects","shader_properties")}
    return cat
def resolve(rows,name,kind=None):
    matches=[r for r in rows if r.get("name")==name and (kind is None or r["kind"]==kind) and r.get("production_candidate",True)]
    if len(matches)>1 and kind=="sprite":
        common=[r for r in matches if "/ResourcesData/Sprite/Popup/" in r["path"]]
        if len(common)==1:matches=common
    if len(matches)!=1:raise ValueError(f"{name} ({kind}): {len(matches)} candidates")
    r=matches[0]
    return {k:r[k] for k in ("object_key","guid","local_id","path","source_sha256","meta_sha256")}|{"kind":r["kind"]}
def shader_texture(root,name):
    rel=Path("Assets/GDK/Plugins/AllIn1SpriteShader/Textures")/name
    p=root/rel
    return {"path":rel.as_posix(),"guid":guid(meta_path(p)),"source_sha256":digest(p),"meta_sha256":digest(meta_path(p))}
def recipe(kind,id,**kw):
    return {"schema_version":4,"id":kind+"."+id,"kind":kind,"title":id.replace("_"," ").title(),"status":"authored_unity_not_tested","evidence":"catalog_identity_and_source_properties_only","checks":["Resolve current keys and editor import","Inspect in target pipeline and resolution","Test repeated trigger and reset"],**kw}
def build(root):
    cat=load(root); props={p["name"]:p for p in cat["shader_properties"]};ks={r["keyword"]:r for r in cat["shader_effects"]}
    out=[]
    for id,k,values,anim,note in SHADERS:
        r=ks[k]; allowed={p["name"] for p in r["properties"]}
        if not set(values)<=allowed:raise ValueError((id,set(values)-allowed))
        a=[] if anim is None else [{"property":anim[0],"start":anim[1],"end":anim[2],"seconds":anim[3]}]
        tex=[]
        for prop,fn in [("_FadeTex","toonSeamlessNoise.png")] if k=="FADE_ON" else [("_DistortTex","seamlessNoise.png")] if k=="DISTORT_ON" else []:
            tex.append({"property":prop,**shader_texture(root,fn)})
        out.append(recipe("shader",id,shader_path=r["path"],shader_guid=r["guid"],shader_sha256=r["source_sha256"],shader_meta_sha256=r["meta_sha256"],keywords=[k]+r["required_keywords"],floats=[{"property":p,"value":v} for p,v in values.items()],textures=tex,animations=a,reset="Restore material baseline on stop/disable; never mutate shared material.",notes=note))
    for id,first,second,delay,duration,scale in VFX:
        layers=[]
        for i,name in enumerate((first,second)):
            asset=resolve(cat["epic_toon_fx"],name,"vfx_prefab")
            original=next(r for r in cat["epic_toon_fx"] if r["object_key"]==asset["object_key"])
            layers.append({"name":name,"asset":asset,"delay":0 if i==0 else delay,"duration":duration if i==0 else max(.15,round(duration-delay,2)),"scale":scale if i==0 else round(scale*.75,2),"loop_hint":original.get("loop_hint_v2"),"offset":[0,0,0]})
        out.append(recipe("vfx",id,layers=layers,reset="Stop and clear all particle systems on stop, disable, or repeated play. Authored duration is a cap, not measured clip length.",notes="World-space particle composition; verify render order, scaling and actual particle lifetime."))
    for id,label,slots in UI:
        elements=[]
        # Full screen backdrop only for full-screen pages; overlays must remain transparent.
        if id not in ("gameplay_hud","currency_hud","toast","reward_popup","pause_menu","upgrade","defeat","confirm_purchase","insufficient_currency","network_error","tutorial","settings"):
            slots=[S("background","common_bg",(0,0,1,1),role="background")]+slots
        for name,sprite,rect,text,role,bind in slots:
            elements.append({"name":name,"asset":resolve(cat["gui_kit"],sprite,"sprite") if sprite else None,
                "rect":list(rect),"text":text,"role":role,"binding":bind,"font_size":54 if role=="heading" else 36,"preserve_aspect":role=="icon"})
        out.append(recipe("ui",id,reference_width=1080,reference_height=1920,layout_name=label,elements=elements,reset="Bind real data/actions via GameKit; sample text is not gameplay state.",notes="Portrait normalized anchors, screen-space overlay preview. Verify Safe Area, RTL, fonts, localization and landscape before release."))
    for id,u,v,s in CROSS:
        out.append(recipe("cross",id,ui_recipe="ui."+u,vfx_recipe="vfx."+v,shader_recipe="shader."+s,event=id,
            event_order=["gameplay confirms event","update data-bound UI","trigger VFX and optional world-renderer shader","stop/reset feedback"],
            notes="Visual scaffold only; shader material is generated separately and must be assigned to an appropriate SpriteRenderer. Never apply base sprite shader to masked UI indiscriminately.",reset="Presentation reset does not alter authoritative game state."))
    validate(root,out)
    folder=root/RDIR;folder.mkdir(parents=True,exist_ok=True)
    (folder/"recipes.json").write_text(json.dumps({"schema_version":4,"items":out},indent=2,ensure_ascii=False)+"\n")
    for kind in ("shader","vfx","ui","cross"):write_jsonl(folder/(kind+".jsonl"),[x for x in out if x["kind"]==kind])
    return out
def validate(root,rows):
    cat=load(root); assetmap={r["object_key"]:r for k in ("gui_kit","epic_toon_fx") for r in cat[k]}
    effects={x["keyword"]:x for x in cat["shader_effects"]}
    ids={r["id"]:r for r in rows}
    if len(ids)!=len(rows):raise ValueError("duplicate IDs")
    def checkasset(a,kind):
        r=assetmap.get(a["object_key"])
        if not r or r["kind"]!=kind or not r["production_candidate"]:raise ValueError("wrong asset role/type")
        if any(a[k]!=r[k] for k in ("guid","local_id","path","source_sha256","meta_sha256")):raise ValueError("asset identity mismatch")
        p=root/a["path"]
        if digest(p)!=a["source_sha256"] or digest(meta_path(p))!=a["meta_sha256"]:raise ValueError("stale asset")
    for r in rows:
        kind=r["kind"]
        if r["schema_version"]!=4 or not re.fullmatch(r"[a-z]+\.[a-z0-9_]+",r["id"]) or r["status"]!="authored_unity_not_tested":raise ValueError("recipe schema")
        if kind=="shader":
            e=effects[r["keywords"][0]]
            if set(r["keywords"])!=set([e["keyword"]]+e["required_keywords"]):raise ValueError("wrong keyword dependencies")
            if r["shader_guid"]!=e["guid"] or r["shader_path"]!=e["path"] or digest(root/e["path"])!=r["shader_sha256"] or digest(meta_path(root/e["path"]))!=r["shader_meta_sha256"]:raise ValueError("shader stale")
            allowed={p["name"]:p for p in e["properties"]}
            def number(name,v):
                p=allowed[name]; lo,hi=p["range"]
                if not lo<=v<=hi:raise ValueError("shader range")
            for f in r["floats"]:number(f["property"],f["value"])
            for a in r["animations"]:
                number(a["property"],a["start"]);number(a["property"],a["end"])
                if a["seconds"]<=0 or a["property"] not in [f["property"] for f in r["floats"]]:raise ValueError("animation")
            for t in r["textures"]:
                if allowed[t["property"]]["type"]!="2D":raise ValueError("wrong texture property")
                p=root/t["path"]
                if guid(meta_path(p))!=t["guid"] or digest(p)!=t["source_sha256"] or digest(meta_path(p))!=t["meta_sha256"]:raise ValueError("texture stale")
        elif kind=="vfx":
            for l in r["layers"]:
                checkasset(l["asset"],"vfx_prefab")
                if l["delay"]<0 or l["duration"]<=0 or l["scale"]<=0 or len(l["offset"])!=3:raise ValueError("invalid VFX timing")
        elif kind=="ui":
            if len({e["name"] for e in r["elements"]})!=len(r["elements"]):raise ValueError("duplicate slot")
            for e in r["elements"]:
                x,y,z,w=e["rect"]
                if not (0<=x<z<=1 and 0<=y<w<=1):raise ValueError("invalid anchor")
                if e["asset"]:checkasset(e["asset"],"sprite")
                elif not e["text"]:raise ValueError("empty element")
        elif kind=="cross":
            for f,k in (("ui_recipe","ui"),("shader_recipe","shader"),("vfx_recipe","vfx")):
                if r[f] not in ids or ids[r[f]]["kind"]!=k:raise ValueError("bad recipe reference")
        else:raise ValueError("unknown recipe kind")
    return dict(Counter(r["kind"] for r in rows))
def main():
    p=argparse.ArgumentParser();p.add_argument("command",choices=["build","validate"]);p.add_argument("--root",type=Path,default=Path(__file__).resolve().parents[2]);a=p.parse_args()
    root=a.root.resolve();rows=build(root) if a.command=="build" else json.loads((root/RDIR/"recipes.json").read_text())["items"]
    print(json.dumps({"counts":validate(root,rows),"total":len(rows)},indent=2))
if __name__=="__main__":main()
