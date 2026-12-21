import base64,io,json,unittest
from unittest.mock import patch
from PIL import Image
import local_asset_v2 as v
import local_asset_knowledge as k
import test_local_asset_v2 as fixtures
from test_local_asset_engine import sample

class KnowledgeTests(unittest.TestCase):
    def setUp(self):
        self.fixture=fixtures.V2Tests();self.fixture.setUp()
        self.addCleanup(self.fixture.tearDown)
        self.root=self.fixture.root;self.db=self.fixture.db
    def test_preview_letterbox_and_provenance(self):
        i=self.fixture.item("a","One");f=i["frames"][0]
        data=k.save_standard(self.root,f,128)
        with Image.open(self.root/data["path"]) as im:self.assertEqual(im.size,(128,128))
        self.assertEqual(data["source_frame_sha256"],f["sha256"])
        self.assertEqual(v.digest(self.root/f["path"]),f["sha256"])
    def test_specialist_schemas_and_worker(self):
        i=self.fixture.item("a","One");self.fixture.scan(i)
        def reply(*args):
            payload=args[2]
            fields=payload["format"]["properties"]
            return {"done":True,"message":{"content":json.dumps({key:[] for key in fields})}}
        self.assertNotEqual(k.schema_for("ui"),k.schema_for("vfx"))
        self.fixture.a.specialist=True
        with patch("local_asset_knowledge.request",side_effect=reply):
            self.fixture.run_job()
        r=v.current(self.db,i)
        self.assertEqual(r["specialist"]["route"],"icon")
        self.assertEqual(len(r["standard_previews"]),1)
        self.assertIn("preview_quality",r)
    def test_cross_package_graph_and_scope(self):
        a,b=self.fixture.item("a","One","coin_gold"),self.fixture.item("b","Two","coin_blue")
        self.fixture.scan(a,b);self.fixture.run_job()
        items=v.scope_items(self.db,self.fixture.a);g=k.knowledge(self.root,self.db,items)
        self.assertEqual(len([n for n in g["nodes"] if n["kind"]=="package"]),2)
        self.assertTrue(any(e["relation"]=="visual_family_candidate" for e in g["edges"]))
        self.assertTrue(any(n["kind"]=="group" for n in g["nodes"]))
        self.assertEqual(self.db.execute("SELECT count(*) FROM knowledge_snapshots").fetchone()[0],1)
        scoped=k.knowledge(self.root,self.db,{a["object_key"]:a})
        self.assertFalse(any(n["kind"]=="group" for n in scoped["nodes"]))
        self.assertFalse(any(n["id"]==b["object_key"] for n in scoped["nodes"]))
    def test_v3_merge_and_scope(self):
        i=self.fixture.item("a","One");self.fixture.scan(i);self.fixture.run_job()
        r={"key":i["object_key"],"identity_type":"asset","path":i["path"],"package":"v3_package","kind":"sprite","source_sha256":i["source_sha256"],"meta_sha256":i["meta_sha256"],"name":"coin"}
        with patch("visual_search.build_index",return_value={"records":[r]}),patch("visual_search.rank",return_value={"results":[r]}):
            out=v.unified(self.root,self.db,v.scope_items(self.db,self.fixture.a),v.defaults(query="coin",category="icon",include_v3=True))
        self.assertEqual(len(out["results"]),1)
        self.assertEqual(set(out["results"][0]["sources"]),{"local_v2","visual_v3"})
        self.assertEqual(out["results"][0]["path"],i["path"])
if __name__=="__main__":unittest.main()
