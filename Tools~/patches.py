"""Generate the read-only JSON feed in an existing or empty patches checkout."""
import argparse, hashlib, json, re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DATA = ROOT / 'Patches~'

def ver(value):
    if not re.fullmatch(r'(0|[1-9][0-9]{0,5})(\.(0|[1-9][0-9]{0,5})){2}', value):
        raise ValueError(f'版本需为三个数字段 {value}')
    return tuple(map(int, value.split('.')))

def prepare():
    cfg = json.loads((DATA / 'versions.json').read_text(encoding='utf-8'))
    source = (ROOT / 'Editor/Core/LocalizationTool.cs').read_text(encoding='utf-8')
    registered = {m for m, body in re.findall(r'new\s+HubModule\(\s*"([a-z0-9_-]+)"(.*?)(?=new\s+HubModule\(|\n\s*};)',source,re.S)
                  if re.search(r'online\s*:\s*true',body)}
    files = {f.name.removesuffix('.zh-Hans.json') for f in DATA.glob('*.zh-Hans.json')}
    if not cfg or set(cfg) != registered or set(cfg) != files:
        raise ValueError('在线模块、版本配置和源词典必须一致。')
    result = []
    for name, settings in sorted(cfg.items()):
        if not re.fullmatch(r'[a-z0-9_-]{1,48}', name):
            raise ValueError('无效的模块 ID')
        for key in ('version','minHub'):
            ver(settings[key])
        raw = (DATA / (name + '.zh-Hans.json')).read_bytes()
        if not 10 <= len(raw) <= 4*1024*1024:
            raise ValueError(f'{name} 词典为空或超过 4 MiB')
        entries = json.loads(raw.decode('utf-8-sig'))['entries']
        if not isinstance(entries, list) or not entries:
            raise ValueError(f'{name} 缺少词条')
        seen = set()
        for pair in entries:
            k, v = pair['key'], pair['value']
            if not k.strip() or not v.strip() or k in seen or sorted(re.findall(r'\{\d+\}', k)) != sorted(re.findall(r'\{\d+\}', v)):
                raise ValueError(f'{name} 词条重复、空白或占位符不一致 {k}')
            seen.add(k)
        item = dict(id=name, version=settings['version'], minHub=settings['minHub'],
                    bytes=len(raw), sha256=hashlib.sha256(raw).hexdigest())
        result.append((item, raw))
    return result

def emit(out):
    if out == ROOT or ROOT in out.parents:
        raise ValueError('输出目录应在项目之外。')
    target = out/'index.json'
    old = json.loads(target.read_bytes())['patches'] if target.exists() else []
    prior = {p['id']:p for p in old}
    data = prepare()
    if set(prior) - {p['id'] for p, _ in data}:
        raise ValueError('本次操作会移除已有词典，请检查来源。')
    for item, raw in data:
        name = item['id']
        before = prior.get(name)
        if before and item != before and ver(item['version']) <= ver(before['version']):
            raise ValueError(f'{name} 词典已改变，请提高补丁版本。')
        path = out/name/(item['sha256']+'.json')
        path.parent.mkdir(exist_ok=True, parents=True)
        if not path.exists() or path.read_bytes()!=raw:
            path.write_bytes(raw)
        print(name, item['version'], item['sha256'])
    attrs=out/'.gitattributes'
    if not attrs.exists():
        attrs.write_text('*.json -text\n',encoding='utf-8',newline='\n')
    target.write_text(json.dumps(dict(schema=1, patches=[p for p,_ in data]), indent=2)+'\n',encoding='utf-8',newline='\n')

if __name__=='__main__':
    parser=argparse.ArgumentParser(description='校验并生成 patches 分支的词典和在线索引。不会联网或推送。')
    parser.add_argument('--out',type=Path,required=True)
    emit(parser.parse_args().out.resolve())
