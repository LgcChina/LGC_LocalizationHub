import hashlib,json,io,tarfile,uuid,re,zipfile,gzip
from pathlib import Path
import argparse
from patches import prepare

parser=argparse.ArgumentParser(description='打包 LGC 汉化中心。校验模块词典和 Unity 资源 GUID。')
parser.add_argument('--out',type=Path,required=True,help='产物目录，须位于本包目录之外')
a=parser.parse_args()
p=Path(__file__).resolve().parents[1]
out=a.out.resolve()
if p==out or p in out.parents:
    parser.error('请将发行文件放在本包之外。')
out.mkdir(parents=True,exist_ok=True)
meta=json.loads((p/'package.json').read_text(encoding='utf-8-sig'))
version=meta['version']
source=(p/'Editor/Core/LocalizationTool.cs').read_text(encoding='utf-8')
assert f'Version="{version}"' in source
assert meta['url'].endswith(f"/v{version}/{meta['name']}-{version}.zip")
def sha(data):
    return hashlib.sha256(data).hexdigest()
def included(x):
    rel=x.relative_to(p)
    return not any(i.startswith('.') or i.endswith('~') for i in rel.parts) and (
        rel.parts[0]=='Editor' or rel.parts[0]=='Editor.meta' or rel.parts[0] in
        ('package.json','package.json.meta','LICENSE.md','LICENSE.md.meta','README.md','README.md.meta',
         'AI_LOCALIZATION.md','AI_LOCALIZATION.md.meta',
         'CHANGELOG.md','CHANGELOG.md.meta','THIRD_PARTY_NOTICES.md','THIRD_PARTY_NOTICES.md.meta'))

assets={x.relative_to(p).as_posix():sha(x.read_bytes()) for x in p.rglob('*') if x.is_file() and included(x)}
assert 'AI_LOCALIZATION.md' in assets and 'AI_LOCALIZATION.md.meta' in assets
ids=re.findall(r'new\s+HubModule\(\s*"([a-z0-9_-]+)"',source)
assert ids and len(ids)==len(set(ids))==len(re.findall(r'new\s+HubModule\(',source)), 'Use unique literal module IDs'
remote={m['id']:m for m,_ in prepare()}
local={f.name.removesuffix('.zh-Hans.json') for f in (p/'Editor/Data').glob('*.zh-Hans.json')}
native={k for k,item in remote.items() if 'adapter' not in item}
assert local.isdisjoint(remote) and set(ids)==local.union(native)
assert not any(f'Editor/Data/{key}.zh-Hans.json' in f for f in assets for key in remote)
feed=(p/'Editor/Core/PatchFeed.cs').read_text(encoding='utf-8')
for name,info in remote.items():
    if name not in native:
        assert name not in ids and info['adapter']=='ui-v1'
        print(name,'data only',info['version'])
        continue
    assert f'case "{name}":' in feed
    if info['version']=='1.0.0':
        assert info['sha256'] in feed and f'bytes={info["bytes"]}' in feed
    print(name,'online',info['version'])
required={
    'ma':'components menus literals uiLiterals controls',
    'vrcfury':'titles enumEntries patterns choiceSets componentTitles',
    'vrcsdk':'accountEntries componentEnums componentTitles dialogs componentMenus panelEntries panelTemplates panelFragments worldEntries'
}
for name in sorted(local):
    raw=(p/f'Editor/Data/{name}.zh-Hans.json').read_bytes()
    assert 10<=len(raw)<=4*1024*1024,name
    data=json.loads(raw)
    for section in ['entries']+required.get(name,'').split():
        rows=data[section]
        assert isinstance(rows,list) and rows,(name,section)
        if section=='choiceSets':
            assert all(e['values'] and all(isinstance(v,str) for v in e['values']) for e in rows)
        elif section in ('components','literals'):
            fields=('path','text') if section=='components' else ('typePrefix','source','value')
            assert all(all(e[k].strip() for k in fields) for e in rows)
        else:
            assert len({e['key'] for e in rows})==len(rows) and all(e['key'].strip() and e['value'].strip() for e in rows),(name,section)
            # MA uses semantic keys. SDK fragments may omit English plural suffixes.
            if name not in required or section in ('patterns','panelTemplates'):
                assert all(sorted(re.findall(r'{(\d+)[^{}]*}',e['key']))==sorted(re.findall(r'{(\d+)[^{}]*}',e['value'])) for e in rows),(name,section)
    print(name,'entries:',len(data['entries']))
pkg=out/f"{meta['name']}-{version}.zip"
unitypackage=out/f'LGC_LocalizationHub-{version}.unitypackage'
with zipfile.ZipFile(pkg,'w',zipfile.ZIP_DEFLATED,compresslevel=9) as z:
    for name in sorted(assets):
        info=zipfile.ZipInfo(name)
        info.create_system=3
        info.external_attr=0o100644<<16
        z.writestr(info,(p/name).read_bytes(),compress_type=zipfile.ZIP_DEFLATED,compresslevel=9)
with zipfile.ZipFile(pkg) as z:
    assert not z.testzip() and {k:sha(z.read(k)) for k in z.namelist()}==assets
prefix='Assets/LGC/LocalizationHub'
paths={}
def addfile(t,name,blob):
    item=tarfile.TarInfo(name)
    item.size=len(blob)
    item.mode=0o644
    t.addfile(item,io.BytesIO(blob))
def addasset(t,name,meta,content=None):
    key=re.search(r'(?m)^guid: ([a-f0-9]{32})$',meta.decode('utf-8-sig').replace('\r','')).group(1)
    assert key not in paths
    paths[key]=name
    d=tarfile.TarInfo(key+'/')
    d.type=tarfile.DIRTYPE
    d.mode=0o755
    t.addfile(d)
    addfile(t,key+'/pathname',name.encode('utf8'))
    addfile(t,key+'/asset.meta',meta)
    if content is not None: addfile(t,key+'/asset',content)
# The Unity 2022.3 native importer expects a bare gzip header without FNAME.
buffer=io.BytesIO()
with tarfile.open(mode='w',format=tarfile.GNU_FORMAT,fileobj=buffer) as t:
    guid=uuid.uuid5(uuid.NAMESPACE_URL,meta['name']+'/AssetsRoot').hex
    addasset(t,prefix,('fileFormatVersion: 2\nguid: '+guid+'\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n').encode())
    for f in sorted(p.rglob('*')):
        if not included(f) or f.suffix=='.meta' or f.name=='package.json':continue
        addasset(t,prefix+'/'+f.relative_to(p).as_posix(),Path(str(f)+'.meta').read_bytes(),None if f.is_dir() else f.read_bytes())
unitypackage.write_bytes(gzip.compress(buffer.getvalue(),mtime=0))
assert unitypackage.read_bytes()[3]==0
with tarfile.open(unitypackage) as t:
    for k,name in paths.items():
        assert t.extractfile(k+'/pathname').read().decode()==name
        assert k.encode() in t.extractfile(k+'/asset.meta').read()
        rel=name[len(prefix)+1:]
        if rel in assets:assert sha(t.extractfile(k+'/asset').read())==assets[rel]
    print('Importable Unity package entries:',len(paths))
    assert paths['187019cc407d5ba79fb07b7d15fbfed0']==prefix+'/Editor/LgcChina.LocalizationHub.asmdef'
    assert prefix+'/AI_LOCALIZATION.md' in paths.values()
    assert all(prefix+'/Editor/Data/'+name+'.zh-Hans.json' in paths.values() for name in local)
    assert not any(prefix+'/Editor/Data/'+name+'.zh-Hans.json' in paths.values() for name in remote)
(out/'package.json').write_bytes((p/'package.json').read_bytes())
(out/'SHA256SUMS.txt').write_text(''.join(f'{sha(f.read_bytes())}  {f.name}\n' for f in [pkg,unitypackage]),encoding='utf-8',newline='\n')
for f in [pkg,unitypackage]:print(f.name,f.stat().st_size,sha(f.read_bytes()))
