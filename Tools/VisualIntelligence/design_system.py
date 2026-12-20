#!/usr/bin/env python3
"""Regenerate component source measurements and proposed design tokens."""
import argparse,json
from pathlib import Path
from visual_catalog import OUT,read_jsonl,digest
from visual_recipes import RDIR
from visual_vision import pixels
NAMES={'button_green':'primary_action','button_blue':'secondary_action','button_red':'destructive_action','button_gray':'disabled_candidate','reward_icon_gold':'currency_icon','reward_icon_gem':'reward_icon','reward_icon_chest':'reward_icon','reward_icon_energy':'energy_icon','common_white_box':'content_panel','common_bg':'screen_background','common_tab_bg':'tab_background','common_tab_focus':'tab_selected','character_lv_bar':'progress_fill','checkbox_on':'selected_state','checkbox_off':'unselected_state','top_status_bg_white':'status_panel','popup_btn_close':'close_icon','time_icon':'time_icon','common_info_btn':'info_icon','txt_input_field_n':'input_background','toast_popup_bg':'toast_background','top_status_icon_gold':'currency_icon','top_status_icon_gem':'currency_icon','top_btn_icon_home':'home_icon','top_btn_icon_back':'back_icon','top_btn_icon_setting':'settings_icon','reward_menu_bg':'item_card','ribbon_bg_yellow':'reward_title'}
def build(root):
    catalog=read_jsonl(root/OUT/"gui_kit.jsonl");rows=[]
    for name,role in NAMES.items():
        matches=[r for r in catalog if r["name"]==name and r["kind"]=="sprite" and r["production_candidate"]]
        if len(matches)!=1:raise ValueError(f"{name}: ambiguous/missing candidate")
        r=matches[0]
        if digest(root/r["path"])!=r["source_sha256"]:raise ValueError("stale "+name)
        rows.append({"name":name,"role_proposed":role,"object_key":r["object_key"],"path":r["path"],"source_sha256":r["source_sha256"],
            "border_xyzw_v2":r["pixel_features_v2"]["border_xyzw"],"measurements":pixels(root/r["path"]),"component_evidence":"source_pixels_and_proposed_role_not_runtime_validated"})
    d=root/RDIR
    (d/"components.json").write_text(json.dumps({"schema_version":4,"items":rows},indent=2)+"\n")
    tokens={"schema_version":4,"reference_resolution_proposed":[1080,1920],"spacing_px_proposed":[8,16,24,32,48,64],
            "font_size_px_proposed":{"caption":28,"body":36,"heading":54,"display":72},
            "palette_source_samples":{r["role_proposed"]:r["measurements"]["palette_quantized"] for r in rows if r["role_proposed"] in ("primary_action","secondary_action","destructive_action","disabled_candidate","content_panel","screen_background")},
            "note":"Palette quantized from selected actual source PNG; tokens are proposed layout values, not extracted official design rules. Alpha/background affects final appearance. Use actual project font/RTL, target device and accessibility testing."}
    (d/"design_tokens.json").write_text(json.dumps(tokens,indent=2)+"\n")
    return len(rows)
if __name__=="__main__":
    p=argparse.ArgumentParser();p.add_argument("--root",type=Path,default=Path(__file__).resolve().parents[2]);a=p.parse_args()
    print("Source-measured component candidates:",build(a.root.resolve()))
