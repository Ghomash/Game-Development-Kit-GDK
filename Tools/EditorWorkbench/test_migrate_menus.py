import tempfile,unittest
from pathlib import Path
from migrate_menus import plan,apply,restore,BASE,BACKUP
class Tests(unittest.TestCase):
 def setUp(self):
  self.tmp=tempfile.TemporaryDirectory();self.root=Path(self.tmp.name);self.base=self.root/BASE;self.base.mkdir(parents=True)
 def tearDown(self):self.tmp.cleanup()
 def put(self,name,s):
  p=self.base/name;p.write_bytes(s);return p
 def test_preserve_validation_priority_shortcut_comments_bom_and_references(self):
  old=b'\xef\xbb\xbf// [MenuItem("Ghomash/GameKit/Asset Library")]\r\n[MenuItem("Ghomash/GameKit/Asset Library %g", false, 15)]\r\n[MenuItem("Ghomash/GameKit/Asset Library %g", true, 15)]\r\nvoid X(){EditorApplication.ExecuteMenuItem("Ghomash/GameKit/Asset Library");}\r\n[MenuItem("Assets/Create/Ghomash/GameKit/X")]\r\n'
  p=self.put("X.cs",old);changes,routes,u=plan(self.root);self.assertEqual(len(routes),1);self.assertEqual(u,[])
  apply(self.root,changes,routes,u);after=p.read_bytes()
  self.assertIn(b'// [MenuItem("Ghomash/GameKit/Asset Library")]',after)
  self.assertIn(b'Ghomash/GDK/Assets/Browse Asset Library %g", true, 15',after)
  self.assertIn(b'ExecuteMenuItem("Ghomash/GDK/Assets/Browse Asset Library")',after)
  self.assertIn(b'Assets/Create/Ghomash/GameKit/X',after);self.assertTrue(after.startswith(b'\xef\xbb\xbf'))
  self.assertEqual(len(plan(self.root)[0]),0);restore(self.root);self.assertEqual(p.read_bytes(),old)
 def test_collision_refused(self):
  self.put("X.cs",b'[MenuItem("Ghomash/GameKit/Asset Library")]\n[MenuItem("Ghomash/GDK/Assets/Browse Asset Library")]')
  with self.assertRaises(ValueError):plan(self.root)
 def test_unknown_expression_reported(self):
  p=self.put("X.cs",b'[MenuItem(Prefix + "Thing")]');c,r,u=plan(self.root);self.assertFalse(c);self.assertEqual(len(u),1)
 def test_restore_refuses_changed_file(self):
  p=self.put("X.cs",b'[MenuItem("Ghomash/GameKit/Asset Library")]');c,r,u=plan(self.root);apply(self.root,c,r,u);p.write_bytes(p.read_bytes()+b'\n// independent edit')
  with self.assertRaises(ValueError):restore(self.root)
  self.assertTrue((self.root/BACKUP/"manifest.json").exists())
if __name__=="__main__":unittest.main()
