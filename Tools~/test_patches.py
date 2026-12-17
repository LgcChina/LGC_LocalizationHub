"""Offline regression tests. Run with python -B Tools~/test_patches.py."""
import copy
from contextlib import redirect_stdout
import io
import json
from pathlib import Path
import shutil
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

import patches

class FeedTests(unittest.TestCase):
    def setUp(self):
        temp = TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        base = Path(temp.name)
        self.feed = base/'feed'
        self.data = base/'Patches~'
        shutil.copytree(patches.DATA,self.data)
        redirected = patch.object(patches,'DATA',self.data)
        redirected.start()
        self.addCleanup(redirected.stop)
        self.file = self.data/'versions.json'
        self.cfg = json.loads(self.file.read_bytes())
        self.card = dict(adapter='ui-v1',name='测试窗口',kind='工具',description='仅用于离线验证',
                         package='assets',version='1.0.0',minHub='0.5.0')
        self.profile = dict(id='test_window',targets=[dict(assembly='Example.Editor',type='Example.Window',mode='both')],
                            entries=[dict(key='Open {0}',value='打开 {0}')])
        self.assertNotIn('test_window',self.cfg)
        self.cfg['test_window']=self.card

    def emit(self):
        self.file.write_bytes(json.dumps(self.cfg).encode())
        (self.data/'test_window.zh-Hans.json').write_bytes(json.dumps(self.profile).encode())
        with redirect_stdout(io.StringIO()):
            patches.emit(self.feed)
        return json.loads((self.feed/'index.json').read_bytes())

    def test_generation_and_history(self):
        start=self.emit()
        self.assertEqual(start,self.emit())
        self.assertEqual(start['schema'],1)
        item=next(p for p in start['patches'] if p['id']=='test_window')
        self.assertNotIn('targets',item)
        self.assertEqual(item['adapter'],'ui-v1')
        self.profile['entries'][0]['value']='选择 {0}'
        with self.assertRaises(ValueError): self.emit()
        self.assertEqual(start,json.loads((self.feed/'index.json').read_bytes()))
        self.card['version']='1.0.1'
        self.emit()
        self.assertEqual(len(list((self.feed/'test_window').glob('*.json'))),2)
        self.card['name']='新名称'
        with self.assertRaises(ValueError): self.emit()
        self.card['version']='0.9.0'
        with self.assertRaises(ValueError): self.emit()

    def test_invalid_targets(self):
        target=self.profile['targets'][0]
        for change in [dict(type='UnityEditor.EditorWindow'),dict(assembly='System.Core'),
                       dict(assembly='LgcChina.LocalizationHub'),dict(method='OnGUI'),
                       dict(mode='custom'),dict(type='*'),dict(assembly='../foo')]:
            self.profile['targets']=[dict(target,**change)]
            with self.subTest(change=change),self.assertRaises(ValueError): self.emit()
        for targets in [[],[target,target],[dict(target,type='T'+str(i)) for i in range(33)]]:
            self.profile['targets']=targets
            with self.assertRaises(ValueError): self.emit()
        self.assertFalse(self.feed.exists())

    def test_invalid_metadata(self):
        for change in [dict(adapter='script'),dict(package='..'),dict(minHub='0.4.0'),
                       dict(version='0.01.0'),dict(url='x'),dict(name='<b>'),dict(description='')]:
            self.cfg['test_window']=dict(self.card,**change)
            with self.subTest(change=change),self.assertRaises(ValueError): self.emit()
        for name in ['con','lpt9','ma','vrcsdk','../test_window']:
            with self.subTest(name=name),self.assertRaises(ValueError):
                if name in ('ma','vrcsdk'):
                    self.check_collision(name)
                else:
                    patches.check_profile(name,self.card,dict(self.profile,id=name))
        self.assertFalse(self.feed.exists())

    def check_collision(self,name):
        self.cfg['test_window']=self.card
        self.cfg[name]=self.card
        path=self.data/(name+'.zh-Hans.json')
        path.write_bytes(json.dumps(dict(self.profile,id=name)).encode())
        try: self.emit()
        finally:
            self.cfg.pop(name)
            path.unlink()

    def test_invalid_content(self):
        valid=copy.deepcopy(self.profile)
        row=valid['entries'][0]
        for change in [dict(id='other'),dict(script='file.cs'),dict(entries=[row,row]),
                       dict(entries=[dict(row,value='打开')]),dict(entries=[])]:
            self.profile=dict(valid,**change)
            with self.subTest(change=change),self.assertRaises(ValueError): self.emit()
        self.assertFalse(self.feed.exists())

if __name__ == '__main__':
    unittest.main()
