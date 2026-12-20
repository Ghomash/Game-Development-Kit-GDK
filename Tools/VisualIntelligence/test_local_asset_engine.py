import argparse, json, tempfile, threading, unittest
from pathlib import Path
from http.server import BaseHTTPRequestHandler,ThreadingHTTPServer
from PIL import Image
from local_asset_engine import *
def sample():
    return dict(caption="Golden coin with a raised star.",subject="gold coin",primary_category="icon",subcategory="currency",suggested_subcategory="",art_styles=["cartoon"],themes=["casual"],perspective="front",dominant_colors=["gold"],apparent_materials=["metallic"],shapes=["circle"],visual_features=["raised_star"],mood=[],composition="single_object",motion="static",primary_use="currency display",alternative_uses=["shop"],tags=["coin","gold","reward"],context_inferences=[dict(topic="shop rewards",source="folder_path",rationale="Shop/Rewards folder")],uncertainties=[],confidence={k:"medium" for k in ("subject","category","appearance","application")})
class LocalTests(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory();self.root=Path(self.temp.name)
        p=self.root/"Assets/Shop/Rewards/coin.png";p.parent.mkdir(parents=True)
        im=Image.new("RGBA",(20,20),(180,140,20,255));im.save(p)
        Path(str(p)+".meta").write_text("fixture")
        guid="a"*32;key=guid+":21300000";f=self.root/BASE/"previews"/(guid+"_21300000")/"front.png";f.parent.mkdir(parents=True);im.save(f)
        self.item=dict(object_key=key,guid=guid,local_id="21300000",path="Assets/Shop/Rewards/coin.png",file_name="coin.png",folder_path="Assets/Shop/Rewards",asset_name="gold_coin",asset_type="sprite",package_name="Shop Pack",package_type="ui_graphics",package_root="Assets/Shop",package_evidence="configured_folder_rule",source_sha256=digest(p),meta_sha256=digest(Path(str(p)+".meta")),status="ready",dependencies=[],frames=[dict(path=f.relative_to(self.root).as_posix(),sha256=digest(f),view="front",seconds=0,nonBackgroundFraction=.5)],width=20,height=20,evidence="fixture")
        self.scan=dict(schema_version=1,status="complete",includes=["Assets/Shop"],excludes=["Assets/Shop/Ignore"],items=[self.item])
        atomic_json(self.root/BASE/"scan.json",self.scan)
        self.a=argparse.Namespace(include=[],exclude=[],model=MODEL,port=11434,timeout=5,resolution=256,max_frames=3,retries=0,limit=0,force=False,query="gold coin",category=None,package=None,kind=None,top=10)
    def tearDown(self):self.temp.cleanup()
    def test_scope_boundary(self):
        self.assertTrue(selected("Assets/Shop/Coin.png",["Assets/Shop"],[]))
        self.assertFalse(selected("Assets/Shopping/Coin.png",["Assets/Shop"],[]))
        self.assertFalse(selected("Assets/Shop/Ignore/Coin.png",["Assets/Shop"],["Assets/Shop/Ignore"]))
    def test_scope_narrow(self):
        self.a.exclude=["Assets/Shop/Rewards"];self.assertEqual(load_scope(self.root,self.a)[1],{})
    def test_outside_scope_manifest(self):
        self.scan["excludes"]=["Assets/Shop/Rewards"];atomic_json(self.root/BASE/"scan.json",self.scan)
        with self.assertRaises(ValueError):load_scope(self.root,self.a)
    def test_conflicting_category(self):
        s=sample();s["subcategory"]="sword"
        with self.assertRaises(ValueError):validate_output(s,self.item["frames"])
    def test_static_motion_gated(self):self.assertEqual(validate_output(sample(),self.item["frames"])["motion"],"unknown")
    def test_stale_preview(self):
        (self.root/self.item["frames"][0]["path"]).write_bytes(b"corrupted")
        with self.assertRaises(ValueError):check(self.root,self.item)
    def test_context_fingerprint(self):
        fp=fingerprint(self.item,self.item["frames"],self.a,"model-digest");self.item["package_type"]="vfx"
        self.assertNotEqual(fp,fingerprint(self.item,self.item["frames"],self.a,"model-digest"))
    def test_loopback_end_to_end(self):
        requests=[];data=sample()
        class Handler(BaseHTTPRequestHandler):
            def log_message(self,*a):pass
            def do_GET(self):
                self.send({"models":[{"name":MODEL,"digest":"fixture-model-digest"}]})
            def do_POST(self):
                requests.append(json.loads(self.rfile.read(int(self.headers["Content-Length"]))))
                self.send({"done":True,"message":{"content":json.dumps(data)}})
            def send(self,d):
                self.send_response(200);self.end_headers();self.wfile.write(json.dumps(d).encode())
        server=ThreadingHTTPServer(("127.0.0.1",0),Handler);th=threading.Thread(target=server.serve_forever,daemon=True);th.start()
        self.a.port=server.server_port
        try:
            _,items=load_scope(self.root,self.a)
            self.assertEqual(analyze(self.root,self.a,items)["counts"],{"success":1})
            self.assertEqual(analyze(self.root,self.a,items)["counts"],{"cached":1})
            self.assertEqual(len(requests),1)
            text=requests[0]["messages"][1]["content"]
            for x in ("coin.png","Assets/Shop/Rewards","Shop Pack","ui_graphics","gold_coin"):self.assertIn(x,text)
            self.assertIn("format",requests[0]);self.assertTrue(requests[0]["messages"][1]["images"])
            self.assertEqual(search(self.root,items,self.a)[0]["key"],self.item["object_key"])
            self.assertTrue(any(g["group"]=="Shop Pack" for g in groups(self.root,items)))
            self.assertTrue((self.root/BASE/"assets.jsonl").is_file())
            (self.root/self.item["path"]).write_bytes(b"changed")
            self.assertEqual(search(self.root,items,self.a),[])
        finally:server.shutdown();server.server_close();th.join()
if __name__=="__main__":unittest.main()
