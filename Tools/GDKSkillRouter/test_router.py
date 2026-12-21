import json,tempfile,unittest,zipfile
from pathlib import Path
from import_sources import install,DEST,SOURCES
from router import build_catalog,route,BASE,ROUTER
from activate_router import activate
from validate_tasks import validate

class RouterTests(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory(); self.addCleanup(self.temp.cleanup)
        self.root=Path(self.temp.name)
        for p in (BASE/"references/game-feel-intensity-and-feedback-budget.md",ROUTER/"workflows/juice.md"):
            f=self.root/p; f.parent.mkdir(parents=True,exist_ok=True); f.write_text("native")
        self.zips=[]
        for i,name in enumerate(SOURCES):
            z=self.root/(name+".zip"); self.zips.append(z)
            with zipfile.ZipFile(z,"w") as a:
                a.writestr("repo/game-feel/SKILL.md","---\nname: game-feel\ndescription: game juice feedback\n---\nUnique source "+str(i))
                a.writestr("repo/godot-game-feel/SKILL.md","---\nname: godot-game-feel\ndescription: game juice\n---")
                a.writestr("repo/COMMERCIAL-LICENSE.md","excluded")
                a.writestr("repo/resources/image.bin",b"\x00\xff")
                a.writestr("repo/.github/workflows/test.yml","inert")
    def test_import_and_route(self):
        install(self.root,self.zips)
        install(self.root,self.zips)
        c=build_catalog(self.root)
        self.assertEqual(set(c["sources"].values()),{"verified"})
        self.assertTrue(c["duplicates"])
        for n in SOURCES:
            d=self.root/DEST/n
            self.assertFalse((d/"COMMERCIAL-LICENSE.md").exists())
            self.assertEqual((d/"resources/image.bin").read_bytes(),b"\x00\xff")
            self.assertTrue((d/".github/workflows/test.yml").exists())
        r=route(self.root,"game juice")
        ext=[e for e in r["selected"] if e["path"].startswith("ThirdParty")]
        self.assertEqual(len(ext),1)
        self.assertNotIn("godot",ext[0]["path"])
        self.assertLessEqual(r["bytes_used"],r["byte_budget"])
        self.assertEqual(route(self.root,"بازخورد")["topics"],["juice"])
        self.assertEqual(route(self.root,"unrelated")["status"],"clarify_intent")
        self.assertEqual(route(self.root,"game juice",0)["selected"],[])
        self.assertFalse([e for e in route(self.root,"game juice",max_external=0)["selected"] if e["path"].startswith("ThirdParty")])
    def test_changed_source_refused(self):
        install(self.root,self.zips)
        p=self.root/DEST/next(iter(SOURCES))/"resources/image.bin"
        p.write_bytes(b"edited")
        with self.assertRaises(ValueError): install(self.root,self.zips)
        self.assertEqual(p.read_bytes(),b"edited")
        self.assertIn("unverified_or_changed",build_catalog(self.root)["sources"].values())
    def test_zip_traversal(self):
        with zipfile.ZipFile(self.zips[0],"a") as z: z.writestr("../escaped","bad")
        with self.assertRaises(ValueError): install(self.root,self.zips)
    def test_activation(self):
        p=self.root/"AGENTS.md"; p.write_bytes(b"Existing rules")
        self.assertEqual(activate(self.root),"activated")
        before=p.read_bytes()
        self.assertEqual(activate(self.root),"already active")
        self.assertEqual(p.read_bytes(),before)
        self.assertTrue(before.startswith(b"Existing rules"))
    def test_task_validation(self):
        t={"id":"T1","intent":"clear feedback","implementation_target":"existing component","depends_on":[],"inspected_evidence":[],"assets":[],"acceptance_checks":["confirm action"],"rollback":"restore prefab","status":"planned","test_evidence":[]}
        d={"design_intent":"clarity","player_problem":"unclear outcome","hypothesis":"players notice result","tasks":[t]}
        self.assertEqual(validate(d),[])
        t["status"]="tested_pass"; self.assertTrue(validate(d))

if __name__=="__main__": unittest.main()
