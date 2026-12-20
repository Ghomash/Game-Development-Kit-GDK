import argparse, copy, json, tempfile, threading, unittest
from pathlib import Path
from http.server import BaseHTTPRequestHandler,ThreadingHTTPServer
from PIL import Image
import local_asset_v2 as v
import gdk_asset_gateway as gw
from test_local_asset_engine import sample

class V2Tests(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory();self.root=Path(self.temp.name);self.db=v.connect(self.root)
        self.requests=[];self.owner=self
        class H(BaseHTTPRequestHandler):
            def log_message(self,*a):pass
            def reply(self,x):
                self.send_response(200);self.end_headers();self.wfile.write(json.dumps(x).encode())
            def do_GET(self):self.reply({"models":[{"name":v.MODEL,"digest":"vl-fixture"},{"name":"embed-local","digest":"embedding-fixture"}]})
            def do_POST(self):
                req=json.loads(self.rfile.read(int(self.headers["Content-Length"])))
                self.server.owner.requests.append(req)
                if self.path=="/api/embed":self.reply({"embeddings":[[3,4]]});return
                o=sample()
                if self.server.owner.conflict and "Image-only independent pass" in req["messages"][0]["content"]:
                    o.update(subject="ruby gemstone",primary_category="item",subcategory="collectible",tags=["gem","ruby"])
                self.reply({"done":True,"message":{"content":json.dumps(o)}})
        self.conflict=False;self.server=ThreadingHTTPServer(("127.0.0.1",0),H);self.server.owner=self
        self.th=threading.Thread(target=self.server.serve_forever,daemon=True);self.th.start()
        self.a=v.defaults(port=self.server.server_port,timeout=5,retries=0,blind="never")
    def tearDown(self):
        self.db.close();self.server.shutdown();self.server.server_close();self.th.join();self.temp.cleanup()
    def item(self,letter,folder,name="coin",color=(200,140,20,255)):
        p=self.root/f"Assets/{folder}/{name}.png";p.parent.mkdir(parents=True,exist_ok=True)
        im=Image.new("RGBA",(24,24),color);im.paste((50,20,30,255),(3,3,7,9));im.save(p)
        Path(str(p)+".meta").write_text("fixture-"+letter)
        guid=letter*32;f=self.root/v.BASE/"previews"/(guid+"_21300000")/"front.png";f.parent.mkdir(parents=True,exist_ok=True);im.save(f)
        return dict(object_key=guid+":21300000",guid=guid,local_id="21300000",path=p.relative_to(self.root).as_posix(),file_name=p.name,folder_path=p.parent.relative_to(self.root).as_posix(),asset_name=name,asset_type="sprite",package_name=folder,package_type="ui_graphics",package_root="Assets/"+folder,package_evidence="configured_folder_rule",source_sha256=v.digest(p),meta_sha256=v.digest(Path(str(p)+".meta")),status="ready",dependencies=[],frames=[dict(path=f.relative_to(self.root).as_posix(),sha256=v.digest(f),view="front",seconds=0,nonBackgroundFraction=.5)],width=24,height=24,evidence="fixture")
    def scan(self,*items):
        v.atomic_json(self.root/v.BASE/"scan.json",dict(schema_version=1,status="complete",includes=["Assets"],excludes=[],items=list(items)))
        v.register(self.root,self.db)
    def run_job(self,a=None,max_tasks=0):
        job=v.enqueue(self.root,self.db,a or self.a)["job"];return job,v.worker(self.root,self.db,job,max_tasks)
    def test_global_catalog_retains_prior_scopes(self):
        a,b=self.item("a","Shop"),self.item("b","VFX")
        self.scan(a);self.run_job();self.scan(b);self.run_job()
        items=v.scope_items(self.db,self.a);self.assertEqual(len(items),2)
        self.assertEqual(len(v.search(self.root,self.db,items,v.defaults(query="coin"))),2)
        self.assertEqual(len(v.scope_items(self.db,v.defaults(exclude=["Assets/VFX"]))),1)
    def test_pause_resume_and_limit(self):
        self.scan(self.item("a","Shop"),self.item("b","Shop","coin_blue"))
        job=v.enqueue(self.root,self.db,self.a)["job"];v.control(self.db,job,"pause")
        with self.assertRaises(ValueError):v.worker(self.root,self.db,job)
        v.control(self.db,job,"resume");s=v.worker(self.root,self.db,job,1);self.assertEqual(s["status"],"queued")
        self.assertEqual(s["counts"]["pending"],1);self.assertEqual(v.worker(self.root,self.db,job)["status"],"complete")
    def test_cancel_and_retry(self):
        self.scan(self.item("a","Shop"));job=v.enqueue(self.root,self.db,self.a)["job"]
        v.control(self.db,job,"cancel");self.assertEqual(v.stats(self.db,job)[0]["counts"],{"canceled":1})
        v.control(self.db,job,"retry");self.assertEqual(v.worker(self.root,self.db,job)["counts"],{"success":1})
    def test_cache_and_stale(self):
        i=self.item("a","Shop");self.scan(i);self.run_job();_,s=self.run_job();self.assertEqual(s["counts"],{"cached":1})
        self.assertEqual(len(self.requests),1)
        (self.root/i["path"]).write_bytes(b"changed")
        self.assertEqual(v.search(self.root,self.db,v.scope_items(self.db,self.a),v.defaults(query="coin")),[])
    def test_review_is_independent_and_reject_filters(self):
        i=self.item("a","Shop");self.scan(i);self.run_job();key=i["object_key"]
        r=v.review_asset(self.root,self.db,key,{"tags":["approved_tag"]},"approve","Human","fixture")
        self.assertEqual(r["observation"]["tags"],["approved_tag"]);self.assertEqual(r["model_observation"]["tags"],sample()["tags"])
        self.assertEqual(len(v.search(self.root,self.db,v.scope_items(self.db,self.a),v.defaults(query="approved_tag"))),1)
        v.review_asset(self.root,self.db,key,{},"reject","Human","fixture")
        self.assertEqual(v.search(self.root,self.db,v.scope_items(self.db,self.a),v.defaults(query="coin")),[])
    def test_blind_conflict_retains_context(self):
        self.conflict=True;i=self.item("a","Shop");self.scan(i);self.run_job(v.defaults(port=self.server.server_port,retries=0,blind="always"))
        r=v.current(self.db,i);self.assertIn("category_disagreement",r["analysis_flags"]);self.assertEqual(r["observation"]["subject"],"ruby gemstone");self.assertEqual(r["contextual_observation"]["subject"],"gold coin")
        self.assertNotIn("Shop/coin.png",self.requests[1]["messages"][1]["content"])
    def test_embedding_similarity_relationships_compose(self):
        a,b=self.item("a","Shop","coin_gold"),self.item("b","Shop","coin_blue")
        self.scan(a,b);self.run_job();items=v.scope_items(self.db,self.a)
        self.assertEqual(v.embedding_index(self.root,self.db,items,v.defaults(port=self.server.server_port,embedding_model="embed-local"))["new"],2)
        res=v.search(self.root,self.db,items,v.defaults(query="economic benefit",embedding_model="embed-local",port=self.server.server_port))
        self.assertEqual(len(res),2);self.assertAlmostEqual(res[0]["components"]["text_embedding_cosine"],1)
        self.assertEqual(v.similar(self.root,self.db,items,a["object_key"],5)[0]["key"],b["object_key"])
        self.assertTrue(any(x["relation"]=="color_variant" for x in v.relationships(self.root,self.db,items)))
        self.assertEqual(v.compose(self.root,self.db,items,v.defaults(query="coin",roles="icon,vfx"))["slots"][1]["status"],"no_match")
    def test_visual_reference_and_benchmark(self):
        i=self.item("a","Shop");self.scan(i);self.run_job();items=v.scope_items(self.db,self.a)
        r=v.search(self.root,self.db,items,v.defaults(reference=self.root/i["frames"][0]["path"]))
        self.assertGreater(r[0]["components"]["visual_histogram_dhash"],.99)
        labels=self.root/"labels.json";v.atomic_json(labels,[{"key":i["object_key"],"subject":"coin","category":"icon","query":"coin","hallucination":False}])
        b=v.benchmark(self.root,self.db,items,labels);self.assertEqual(b["category_accuracy"],1);self.assertEqual(b["hit_at_5"],1)
    def test_mcp_scope_and_contract(self):
        i=self.item("a","Shop");self.scan(i);self.run_job()
        res=gw.rpc(self.root,self.db,{"jsonrpc":"2.0","id":1,"method":"tools/list"},[],[])
        self.assertTrue(res["result"]["tools"])
        m={"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"get_asset","arguments":{"key":i["object_key"]}}}
        self.assertTrue(gw.rpc(self.root,self.db,m,["Assets/Other"],[])["result"]["isError"])
        self.assertFalse(gw.rpc(self.root,self.db,m,["Assets/Shop"],[])["result"]["isError"])
    def test_scan_history_registers_without_latest_analysis(self):
        a,b=self.item("a","Shop"),self.item("b","VFX")
        v.atomic_json(self.root/v.BASE/"scan_history"/"001.json",dict(schema_version=1,status="complete",created_at="2026-01-01",includes=["Assets/Shop"],excludes=[],items=[a]))
        self.scan(b)
        self.assertEqual(len(v.scope_items(self.db,self.a)),2)
    def test_clip_adapter_and_preview_tool(self):
        from unittest.mock import patch
        class Fake:
            id="fixture-clip"
            def __init__(self,*a):pass
            def vector(self,p):return [.6,.8]
        i=self.item("a","Shop");self.scan(i);self.run_job();items=v.scope_items(self.db,self.a)
        with patch("local_image_embeddings.LocalClip",Fake):
            args=v.defaults(clip_weights=Path("fixture"),reference=self.root/i["frames"][0]["path"])
            self.assertEqual(v.clip_index(self.root,self.db,items,args)["new"],1)
            self.assertAlmostEqual(v.search(self.root,self.db,items,args)[0]["components"]["clip_image_cosine"],1)
        m={"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"get_preview","arguments":{"key":i["object_key"]}}}
        res=gw.rpc(self.root,self.db,m,["Assets/Shop"],[])
        self.assertEqual(res["result"]["content"][0]["type"],"image")
    def test_gateway_handoff_requires_manifest_identity(self):
        i=self.item("a","GDK/Shop");self.scan(i);self.run_job()
        path=self.root/"Assets/GameKit/AI/AssetManifest.json"
        v.atomic_json(path,{"assets":[{"objectKey":i["object_key"],"guid":i["guid"],"localFileId":i["local_id"],"path":i["path"]}]})
        result=gw.prepare(self.root,self.db,i["object_key"],"fixture_template","fixture_role")
        self.assertEqual(result["status"],"pending_live_validation")
        d=v.read(self.root/"Library/GDKVisualIntelligence/retrieval/last_search.json")
        self.assertEqual(d["results"][0]["eligibility"],"pending_gateway_role_validation")
        v.review_asset(self.root,self.db,i["object_key"],{},"reject","human","fixture")
        with self.assertRaises(ValueError):gw.prepare(self.root,self.db,i["object_key"],"fixture_template","fixture_role")
    def test_recover_running_task(self):
        self.scan(self.item("a","Shop"));j=v.enqueue(self.root,self.db,self.a)["job"]
        self.db.execute("UPDATE jobs SET status='running' WHERE id=?",(j,));self.db.execute("UPDATE tasks SET status='running' WHERE job=?",(j,));self.db.commit()
        self.assertEqual(v.worker(self.root,self.db,j)["counts"],{"success":1})
if __name__=="__main__":unittest.main()
