"""Offline unit and CLI tests; no Ollama or Unity needed."""
import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
import asset_retrieval as r

def make(key,name,status,group,category="Sprite"):
    return {"objectKey":key,"name":name,"path":"Assets/"+name+".png","status":status,
            "groupId":group,"groupBasis":"human family","unityCategory":category,"fields":[],
            "roles":[],"components":[]}

class TestRetrieval(unittest.TestCase):
    def setUp(self):
        self.items=[make("a","GoldCoin","approved","rewards"),make("b","SilverCoin","draft","rewards"),
                    make("c","Tree","approved","nature","Prefab")]
    def test_keywords_alias_and_trust(self):
        hits=r.rank(self.items,"سکه")
        self.assertEqual([x[1]["objectKey"] for x in hits],["a","b"])
        self.assertFalse(r.rank(self.items,"spaceship"))
    def test_similar(self):
        self.assertEqual(r.rank(self.items,"",self.items[0])[0][1]["objectKey"],"b")
    def test_vectors(self):
        self.assertAlmostEqual(r.cosine([1,0],[1,0]),1)
        self.assertEqual(r.rank(self.items,"reward",vectors={"a":[1,0],"b":[0,1],"c":[0,1]},qvec=[1,0])[0][1]["objectKey"],"a")
    def test_cli_and_stale(self):
        with tempfile.TemporaryDirectory() as d:
            root=Path(d)
            folder=root/"ProjectSettings/GDK/AssetIntelligence"
            folder.mkdir(parents=True)
            (folder/"discovery.json").write_text("{}")
            c={"schemaVersion":1,"createdUtc":"test","scopeName":"test",
               "assets":self.items,"groups":[],"inputSignature":r.input_signature(folder)}
            (folder/"agent_catalog.json").write_text(json.dumps(c))
            command=[sys.executable,str(Path(r.__file__).resolve()),"--project",d,"--query","coin"]
            out=subprocess.check_output(command,text=True)
            self.assertEqual([x["asset"]["objectKey"] for x in json.loads(out)["results"]],["a"])
            out=subprocess.check_output(command+["--include-unapproved"],text=True)
            self.assertEqual(len(json.loads(out)["results"]),2)
            (folder/"discovery.json").write_text('{"changed":true}')
            fail=subprocess.run(command,capture_output=True,text=True)
            self.assertEqual(fail.returncode,1)
            self.assertIn("rebuild",fail.stderr)
    def test_remote_endpoint_rejected(self):
        with self.assertRaises(ValueError):
            r.local_query({"endpoint":"http://example.org"},{}, "coin")

if __name__=="__main__":
    unittest.main()
