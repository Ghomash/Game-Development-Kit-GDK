"""Optional actual CLIP image embeddings. Explicit local checkpoint; never downloads a model."""
import os, math
from pathlib import Path
from PIL import Image
from visual_catalog import digest
from visual_vision import stable_hash

class LocalClip:
    def __init__(self,weights,architecture="ViT-B-32",device="cpu"):
        p=Path(weights).resolve()
        if not p.is_file():raise ValueError("Provide existing local CLIP checkpoint")
        # Only built-in architecture names, no hub identifiers/remote loading.
        if not architecture or not all(c.isalnum() or c in "-_" for c in architecture):raise ValueError("Use built-in OpenCLIP architecture name")
        if device not in ("cpu","cuda","mps"):raise ValueError("unsupported device")
        os.environ["HF_HUB_OFFLINE"]="1";os.environ["TRANSFORMERS_OFFLINE"]="1"
        try:
            import torch, open_clip
        except ImportError as e:raise RuntimeError("Optional image embeddings require torch and open_clip_torch installed locally") from e
        self.torch=torch;self.device=device
        self.id=stable_hash(["open_clip",getattr(open_clip,"__version__","unknown"),architecture,digest(p)])
        self.net,_,self.transform=open_clip.create_model_and_transforms(architecture,pretrained=str(p),device=device)
        self.net.eval()
    def vector(self,path):
        with Image.open(path) as raw:
            rgba=raw.convert("RGBA");im=Image.new("RGB",rgba.size,(45,50,59));im.paste(rgba,mask=rgba.getchannel("A"))
            x=self.transform(im).unsqueeze(0).to(self.device)
        with self.torch.no_grad():v=self.net.encode_image(x).float().cpu().flatten().tolist()
        n=math.sqrt(sum(t*t for t in v))
        if not v or not math.isfinite(n) or not n:raise ValueError("invalid CLIP vector")
        return [t/n for t in v]
