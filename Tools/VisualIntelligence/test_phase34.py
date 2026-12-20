import argparse, json, tempfile, threading, unittest
from pathlib import Path
from http.server import BaseHTTPRequestHandler,ThreadingHTTPServer
from PIL import Image
from visual_catalog import OUT,read_jsonl
from visual_vision import pixels,parse_model,provider_config,call_provider,evidence,all_catalog,stable_hash
from visual_recipes import RDIR,validate

ROOT=Path(__file__).resolve().parents[2]
SAMPLE={"caption":"A blue circle.","shapes":["circle"],"colors":["blue"],"style":["flat"],"motion":"radial","intensity":"low","role_suggestions":["icon"],"uncertainties":[]}
class Phase34Tests(unittest.TestCase):
    def test_recipe_counts_and_source_references(self):
        rows=json.loads((ROOT/RDIR/"recipes.json").read_text())["items"]
        self.assertEqual(validate(ROOT,rows),{"shader":45,"vfx":42,"ui":25,"cross":30})
    def test_recipe_invalid_reference(self):
        rows=json.loads((ROOT/RDIR/"recipes.json").read_text())["items"]
        row=next(r for r in rows if r["kind"]=="cross");row["ui_recipe"]="ui.missing"
        with self.assertRaises(ValueError):validate(ROOT,rows)
    def test_pixels_alpha(self):
        with tempfile.TemporaryDirectory() as d:
            p=Path(d)/"test.png"; im=Image.new("RGBA",(20,10),(0,0,0,0))
            im.paste((255,0,0,255),(0,0,10,10));im.save(p)
            a=pixels(p);self.assertEqual(a["visible_fraction"],.5)
            self.assertEqual(a["visible_bbox_normalized"],[0,0,.5,1])
            self.assertEqual(a["mean_saturation"],1)
    def test_model_schema_and_motion_gate(self):
        ev={"kind":"source_image","files":[{"path":"x"}],"evidence_level":"E2"}
        self.assertEqual(parse_model(json.dumps(SAMPLE),ev)["motion"],"unknown")
        timed={"kind":"unity_frames","files":[{"seconds":0},{"seconds":.5}],"evidence_level":"E4_editor_particle"}
        self.assertEqual(parse_model(json.dumps(SAMPLE),timed)["motion"],"radial")
        with self.assertRaises(ValueError):parse_model('{"caption":"bad"}',ev)
    def test_source_stale_and_prefab_without_render(self):
        source=next(r for r in all_catalog(ROOT) if r["kind"]=="sprite")
        self.assertEqual(evidence(ROOT,source,"source",1)[0]["kind"],"source_image")
        source=dict(source,source_sha256="wrong")
        self.assertIsNone(evidence(ROOT,source,"source",1)[0])
        prefab=next(r for r in all_catalog(ROOT) if r["kind"]=="vfx_prefab")
        self.assertIsNone(evidence(ROOT,prefab,"source",1)[0])
    def test_remote_requires_opt_in(self):
        a=argparse.Namespace(endpoint="https://example.com/v1",allow_remote=False,api_key_env=None,model="test")
        with self.assertRaises(ValueError):provider_config(a)
        a.allow_remote=True;self.assertEqual(provider_config(a),a.endpoint)
        a.endpoint="http://example.com/v1"
        with self.assertRaises(ValueError):provider_config(a)
    def test_provider_payloads_on_loopback_stub(self):
        requests=[]
        class Stub(BaseHTTPRequestHandler):
            def log_message(self,*a):pass
            def do_POST(self):
                payload=json.loads(self.rfile.read(int(self.headers["Content-Length"])))
                requests.append((self.path,payload))
                obj={"message":{"content":json.dumps(SAMPLE)}} if self.path=="/api/chat" else {"choices":[{"message":{"content":json.dumps(SAMPLE)}}]}
                data=json.dumps(obj).encode();self.send_response(200);self.send_header("Content-Length",str(len(data)));self.end_headers();self.wfile.write(data)
        server=ThreadingHTTPServer(("127.0.0.1",0),Stub);thread=threading.Thread(target=server.serve_forever,daemon=True);thread.start()
        try:
            with tempfile.TemporaryDirectory() as d:
                root=Path(d);Image.new("RGBA",(16,16),(0,0,255,255)).save(root/"x.png")
                ev={"kind":"source_image","files":[{"path":"x.png"}],"evidence_level":"E2"}
                for provider,base in [("ollama",""),("openai-compatible","/v1")]:
                    a=argparse.Namespace(endpoint=f"http://127.0.0.1:{server.server_port}"+base,allow_remote=False,api_key_env=None,model="stub-only",provider=provider,retries=0,timeout=5)
                    self.assertEqual(call_provider(a,root,ev)["motion"],"unknown")
                self.assertEqual(requests[0][0],"/api/chat")
                self.assertTrue(requests[0][1]["messages"][0]["images"])
                self.assertEqual(requests[1][0],"/v1/chat/completions")
                self.assertTrue(requests[1][1]["messages"][0]["content"][1]["image_url"]["url"].startswith("data:image/jpeg;base64,"))
        finally:server.shutdown();server.server_close();thread.join()
    def test_sample_observations_provenance(self):
        file=ROOT/"Library/GDKVisualIntelligence/vision/assistant_sample_observations.jsonl"
        if not file.exists():self.skipTest("optional evidence pack not installed")
        rows=read_jsonl(file);cat={r["object_key"]:r for r in all_catalog(ROOT)}
        self.assertEqual(len(rows),40)
        self.assertTrue(all(r["source_sha256"]==cat[r["object_key"]]["source_sha256"] for r in rows))
    def test_layout_mockups(self):
        path=ROOT/"Library/GDKVisualIntelligence/recipe_previews/index.json"
        if not path.exists():self.skipTest("optional preview pack not installed")
        rows=json.loads(path.read_text());self.assertEqual(len(rows),25)
        for r in rows:
            with Image.open(path.parent/r["image"]) as im:self.assertEqual(im.size,(540,960))
            self.assertEqual(r["evidence"],"offline_composition_mockup_not_unity")
if __name__=="__main__":unittest.main()
