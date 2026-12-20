import argparse,json,tempfile,unittest,threading
from http.server import BaseHTTPRequestHandler,ThreadingHTTPServer
from pathlib import Path
from PIL import Image
from visual_search import build_index,rank,embed
from visual_quality import evaluate,template,DEFAULT,digest,mockups,model_review
ROOT=Path(__file__).resolve().parents[2]
def args(query,**kw):
    d=dict(query=query,color=None,reference=None,require_color=False,model=None,package="all",kind="all",template=None,role=None,context="all",platform=None,dimension=None,loop="any",include_reference=False,limit=10,color_weight=1.5,reference_weight=2,semantic_weight=3)
    d.update(kw);return argparse.Namespace(**d)
CASES=[("button blue","sprite","button_blue"),("دکمه آبی","sprite","button_blue"),("reward icon gold","sprite","reward_icon_gold"),("MoneyCoinBlast","vfx_prefab","MoneyCoinBlast"),("Water Ripple","vfx_prefab","WaterRipple"),("Shield Blue","vfx_prefab","ShieldBlue"),("Main Menu","recipe_ui","Main Menu"),("Shop","recipe_ui","Shop"),("Inventory","recipe_ui","Inventory"),("پنجره پاداش","recipe_ui","Reward Popup"),("Gameplay Hud","recipe_ui","Gameplay Hud"),("Pause Menu","recipe_ui","Pause Menu")]
def benchmark(index):
    rows=[]
    for q,k,n in CASES:
        result=rank(index,args(q,kind=k),ROOT); names=[r["name"] for r in result["results"]]
        pos=names.index(n)+1 if n in names else None
        rows.append(dict(query=q,kind=k,expected=n,rank=pos,top10=names))
    return dict(scope="small known-item smoke benchmark; not broad relevance or VLM benchmark",queries=rows,hit_at_10=sum(r["rank"] is not None for r in rows)/len(rows),mrr_at_10=sum(1/r["rank"] if r["rank"] else 0 for r in rows)/len(rows))
class Retrieval(unittest.TestCase):
    @classmethod
    def setUpClass(cls):cls.index=build_index(ROOT)
    def test_benchmark(self):self.assertGreaterEqual(benchmark(self.index)["hit_at_10"],.8)
    def test_no_match(self):self.assertEqual(rank(self.index,args("zzqnonexistentthingxyz"),ROOT)["status"],"no_match")
    def test_exclude_reference(self):self.assertFalse(rank(self.index,args("preview",kind="preview_reference"),ROOT)["results"])
    def test_context_isolation(self):
        r=rank(self.index,args("button blue",context="world"),ROOT)
        self.assertNotIn("button_blue",[x["name"] for x in r["results"]])
    def test_color_evidence(self):
        r=rank(self.index,args("button",color="blue",kind="sprite",require_color=True),ROOT)
        self.assertTrue(r["results"]);self.assertTrue(all(x["components"]["source_color"]>=.30 for x in r["results"]))
    def test_reference_palette(self):
        with tempfile.TemporaryDirectory() as d:
            p=Path(d)/"ref.png";Image.new("RGB",(10,10),(0,70,230)).save(p)
            r=rank(self.index,args("button",kind="sprite",reference=p),ROOT)
            self.assertTrue(any(x["components"]["source_palette_similarity"] is not None for x in r["results"]))
    def test_role_excludes_recipes(self):self.assertFalse(rank(self.index,args("shop",template="test",role="test",kind="recipe_ui"),ROOT)["results"])
class Gate(unittest.TestCase):
    def setUp(self):
        self.t=tempfile.TemporaryDirectory();self.root=Path(self.t.name);self.run=self.root/"run";self.run.mkdir()
        self.scene=self.root/"scene.unity";self.scene.write_text("test fixture only")
        im=Image.new("RGB",(50,40),(10,60,180));im.paste((50,200,40),(0,0,20,20));im.save(self.run/"frame_00.png")
        scenes=[dict(path="scene.unity",sha256=digest(self.scene))]
        self.req=dict(runId="run",scenes=scenes,width=50,height=40,frames=1,samples=30)
        self.cap=dict(schema_version=6,scope="editor_playmode",status="captured",runId="run",scenes=scenes,scenePath="scene.unity",unityVersion="synthetic",pipeline="synthetic",graphicsDevice="synthetic",platform="synthetic",expectedWidth=50,expectedHeight=40,sampleCount=30,frameMedianMs=10,frameP95Ms=15,frameMaxMs=20,allocatedMemoryBytes=100,editorAudit=[],frames=[dict(file="frame_00.png",sha256=digest(self.run/"frame_00.png"),width=50,height=40,issues=[])])
        self.save("request.json",self.req);self.save("capture.json",self.cap);self.save("completion.json",dict(status="captured",runId="run"))
    def tearDown(self):self.t.cleanup()
    def save(self,name,doc):p=self.run/name;p.write_text(json.dumps(doc));return p
    def status(self,**kw):return evaluate(self.root,self.run,DEFAULT,**kw)["status"]
    def review(self):
        r=template(self.run,self.cap);r.update(reviewer="fixture",verdict="approve",checklist={k:True for k in r["checklist"]});return r
    def test_review_required(self):self.assertEqual(self.status(),"needs_review")
    def test_review_pass(self):self.assertEqual(self.status(review=self.save("review.json",self.review())),"pass_editor_scope")
    def test_missing_receipt(self):
        (self.run/"completion.json").unlink();self.assertEqual(self.status(),"blocked")
    def test_tampered_frame(self):
        (self.run/"frame_00.png").write_bytes(b"bad");self.assertEqual(self.status(),"blocked")
    def test_stale_scene(self):
        self.scene.write_text("changed");self.assertEqual(self.status(),"blocked")
    def test_wrong_review(self):
        r=self.review();r["capture_sha256"]="wrong";self.assertEqual(self.status(review=self.save("review.json",r)),"blocked")
    def test_error_not_waivable(self):
        self.cap["editorAudit"]=[dict(code="missing_scripts",severity="error",message="test")];self.save("capture.json",self.cap);self.assertEqual(self.status(review=self.save("review.json",self.review())),"fail")
    def test_warning_requires_explicit_review(self):
        self.cap["frameP95Ms"]=40;self.cap["frameMaxMs"]=50;self.save("capture.json",self.cap);r=self.review();self.assertEqual(self.status(review=self.save("review.json",r)),"needs_review")
        r.update(accepted_warning_codes=["editor_frame_budget"],notes="fixture explanation");self.assertEqual(self.status(review=self.save("review.json",r)),"pass_editor_scope")
    def test_provider_loopback(self):
        class Handler(BaseHTTPRequestHandler):
            def log_message(self,*a):pass
            def do_POST(self):
                data=json.loads(self.rfile.read(int(self.headers["Content-Length"])))
                if self.path=="/api/embed":obj={"embeddings":[[3,4] for _ in data["input"]]}
                else:
                    assert data["messages"][0]["images"]
                    obj={"message":{"content":json.dumps({"summary":"fixture","issues":[],"uncertainties":["fixture"]})}}
                self.send_response(200);self.end_headers();self.wfile.write(json.dumps(obj).encode())
        server=ThreadingHTTPServer(("127.0.0.1",0),Handler)
        thread=threading.Thread(target=server.serve_forever,daemon=True);thread.start()
        try:
            a=argparse.Namespace(provider="ollama",endpoint="http://127.0.0.1:"+str(server.server_port),model="fixture",api_key_env=None,allow_remote=False,timeout=5)
            self.assertEqual(embed(a,["fixture"]),[[.6,.8]])
            self.assertEqual(model_review(self.root,self.run,a)["status"],"advisory_only_unreviewed")
        finally:server.shutdown();server.server_close();thread.join()
    def test_mockup_never_runtime(self):self.assertEqual(mockups(self.run,DEFAULT)["status"],"not_runtime_evidence")
if __name__=="__main__":unittest.main()
