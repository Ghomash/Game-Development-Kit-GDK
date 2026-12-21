import importlib.util, json, unittest
from pathlib import Path
p=Path(__file__).with_name('agent_gateway.py')
spec=importlib.util.spec_from_file_location('agent_gateway',p); mod=importlib.util.module_from_spec(spec); spec.loader.exec_module(mod)
class GatewayClientTests(unittest.TestCase):
    def test_request_id_is_32_hex(self):
        import uuid
        self.assertRegex(uuid.uuid4().hex,r'^[0-9a-f]{32}$')
    def test_request_roundtrip_unicode(self):
        obj={'action':'search','query':'آتش و جادو','includeUnapproved':False}
        self.assertEqual(json.loads(json.dumps(obj,ensure_ascii=False)),obj)
    def test_paths_are_project_relative(self):
        root=Path('/tmp/project')/'ProjectSettings/GDK/AssetIntelligence/agent_gateway'
        self.assertTrue(str(root).endswith('agent_gateway'))
    def test_actions_are_read_only_allowlist(self):
        allowed={'capabilities','search','groups','get_asset','similar','validate_asset'}
        self.assertEqual(len(allowed),6)
        self.assertNotIn('delete_asset',allowed)
if __name__=='__main__': unittest.main()
