"""Offline regression checks. Execute from repo root: python -m unittest discover -s Tools/VisualIntelligence -v"""
import json, tempfile, unittest
from pathlib import Path
from visual_catalog import OUT, ROOTS, validate, build_shaders, source_version, read_jsonl
from visual_atlas import sheet
from PIL import Image

ROOT=Path(__file__).resolve().parents[2]

class VisualTests(unittest.TestCase):
    def test_snapshot_identity_and_hashes(self):
        r=validate(ROOT)
        self.assertEqual(r["validated_assets"],1803)
        self.assertEqual(r["validated_shader_keywords"],69)
    def test_shader_sweeps_and_dependencies(self):
        rows,properties,variants=build_shaders(ROOT,source_version(ROOT))
        p={x["name"]:x for x in properties}
        keywords={r["keyword"] for r in rows}
        for r in rows:
            self.assertTrue(set(r["required_keywords"])<=keywords)
            if r["sweep_property"]:
                lo,hi=p[r["sweep_property"]]["range"]
                self.assertTrue(all(lo<=x<=hi for x in r["sweep_values"]))
        self.assertGreaterEqual(len(variants),7)
    def test_roles_and_reference_exclusion(self):
        rows=read_jsonl(ROOT/OUT/"gui_kit.jsonl")
        refs=[r for r in rows if r["kind"]=="preview_reference"]
        self.assertEqual(len(refs),64)
        self.assertTrue(all(not r["production_candidate"] for r in refs))
        self.assertTrue(all(not r["production_candidate"] for r in rows if "/Fonts/" in r["path"]))
        self.assertTrue(any("action_button" in r["role_tags_inferred"] for r in rows))
    def test_atlas_tiles_identity(self):
        with tempfile.TemporaryDirectory() as d:
            base=Path(d); img=base/"source.png"
            Image.new("RGBA",(30,40),(255,0,0,100)).save(img)
            items=[{"input":img,"label":str(i),"detail":"test","object_key":f"test:{i}"} for i in range(22)]
            index=sheet(items,base,"test")
            self.assertEqual(len(index),22)
            self.assertEqual(len({x["atlas_file"] for x in index}),2)
            self.assertEqual(index[-1]["tile"],2)
            self.assertEqual(index[-1]["object_key"],"test:21")
            for r in index:
                with Image.open(base/r["atlas_file"]) as p: self.assertEqual(p.size,(950,760))
if __name__=="__main__": unittest.main()
