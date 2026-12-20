#!/usr/bin/env python3
"""Offline UI wireframe with real source sprites; NOT a Unity render."""
import argparse,json,math
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
from visual_catalog import OUT,read_jsonl,digest
from visual_recipes import RDIR,validate

def sliced(im,size,border):
    w,h=size; iw,ih=im.size
    l,b,r,t=border
    # Approximate 1080 reference / 540 canvas scale, not Unity PPU or final 9-slice.
    left,right,top,bottom=[max(0,round(v*.5)) for v in (l,r,t,b)]
    if not any(border):return im.resize(size,Image.Resampling.LANCZOS)
    if left+right>=w or top+bottom>=h:return im.resize(size,Image.Resampling.LANCZOS)
    sx=[0,min(iw,l),max(0,iw-r),iw]; sy=[0,min(ih,t),max(0,ih-b),ih]
    dx=[0,left,w-right,w];dy=[0,top,h-bottom,h]
    out=Image.new("RGBA",size)
    for i in range(3):
        for j in range(3):
            a,c=sx[i],sx[i+1];b,d=sy[j],sy[j+1]
            tw,th=dx[i+1]-dx[i],dy[j+1]-dy[j]
            # Zero-width/height source center is common in this kit. Sample the seam
            # pixel rather than leaving the entire destination center transparent.
            if tw>0 and th>0:
                if c<=a and i==1: a=max(0,min(iw-1,a-1));c=a+1
                if d<=b and j==1: b=max(0,min(ih-1,b-1));d=b+1
                if c>a and d>b:
                    out.paste(im.crop((a,b,c,d)).resize((tw,th),Image.Resampling.LANCZOS),(dx[i],dy[j]))
    return out
def render(root,r,records,dest):
    w,h=540,960
    canvas=Image.new("RGBA",(w,h),(30,40,58,255))
    for e in r["elements"]:
        x0,y0,x1,y1=e["rect"]; l=round(x0*w); t=round((1-y1)*h); rw=max(1,round((x1-x0)*w));rh=max(1,round((y1-y0)*h))
        a=e["asset"]
        if a:
            with Image.open(root/a["path"]) as raw:
                im=raw.convert("RGBA")
                if e["preserve_aspect"]:
                    im.thumbnail((rw,rh),Image.Resampling.LANCZOS)
                    canvas.alpha_composite(im,(l+(rw-im.width)//2,t+(rh-im.height)//2))
                else:
                    b=records[a["object_key"]]["pixel_features_v2"].get("border_xyzw") or "0,0,0,0"
                    canvas.alpha_composite(sliced(im,(rw,rh),[int(float(x)) for x in b.split(",")]),(l,t))
        if e["text"]:
            draw=ImageDraw.Draw(canvas);size=int(e["font_size"]*.5)
            color="#202836" if e["role"]=="dark_text" or (a and e["role"]=="content") else "white"
            # Contrast pick for sample UI labels only; actual font and Unity material differ.
            if a and e["role"]=="content":
                pixel=canvas.getpixel((l+rw//2,t+rh//2));lum=.2126*pixel[0]+.7152*pixel[1]+.0722*pixel[2]
                color="#172438" if lum>140 else "white"
            while size>=8:
                font=ImageFont.truetype("DejaVuSans-Bold.ttf",size)
                box=draw.textbbox((0,0),e["text"],font=font,stroke_width=0)
                if box[2]-box[0]<=rw*.9 and box[3]-box[1]<=rh*.85:break
                size-=1
            draw.text((l+rw/2,t+rh/2),e["text"],font=font,anchor="mm",fill=color,stroke_width=1,stroke_fill="#1f2c42" if color=="white" else "#e1e9ec")
    p=dest/(r["id"].replace(".","_")+".png")
    canvas.convert("RGB").save(p)
    return {"recipe_id":r["id"],"image":p.name,"evidence":"offline_composition_mockup_not_unity","sha256":digest(p)}
def main():
    p=argparse.ArgumentParser();p.add_argument("--root",type=Path,default=Path(__file__).resolve().parents[2]);a=p.parse_args()
    root=a.root.resolve();recipes=json.loads((root/RDIR/"recipes.json").read_text())["items"];validate(root,recipes)
    records={r["object_key"]:r for r in read_jsonl(root/OUT/"gui_kit.jsonl")}
    dest=root/"Library/GDKVisualIntelligence/recipe_previews";dest.mkdir(parents=True,exist_ok=True)
    results=[render(root,r,records,dest) for r in recipes if r["kind"]=="ui"]
    (dest/"index.json").write_text(json.dumps(results,indent=2))
    board=Image.new("RGB",(5*230,5*430),(25,31,43));draw=ImageDraw.Draw(board)
    for i,r in enumerate(results):
        with Image.open(dest/r["image"]) as raw:
            im=raw.copy();im.thumbnail((216,384));x=i%5*230+7;y=i//5*430+6
            board.paste(im,(x,y));draw.text((x,y+390),r["recipe_id"].replace("ui.",""),fill="white")
    board.save(dest/"layout_overview.png")
    print("Offline source-sprite layout mockups:",len(results))
if __name__=="__main__":main()
