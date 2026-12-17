"""Generate the read-only JSON feed in an existing or empty patches checkout."""
import argparse, hashlib, json, re, unicodedata
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DATA = ROOT / 'Patches~'
FORBIDDEN = re.compile(r'(?:Unity|System|Microsoft|Mono\.|Harmony|0Harmony|mscorlib|netstandard|LgcChina\.LocalizationHub|VRC\.|VRCSDK|VRChat\.)',re.I|re.ASCII)

def unique_fields(pairs):
    result = {}
    for key, val in pairs:
        if key in result:
            raise ValueError(f'重复的 JSON 字段 {key}')
        result[key] = val
    return result

def check_profile(name, settings, data):
    if not re.fullmatch(r'[a-z][a-z0-9_-]{1,47}', name) or re.fullmatch(r'con|prn|aux|nul|com[1-9]|lpt[1-9]',name):
        raise ValueError(f'无效的通用模块 ID {name}')
    if set(settings) != {'version','minHub','adapter','name','description','package','kind'} or settings['adapter']!='ui-v1' or ver(settings['minHub'])<(0,5,0):
        raise ValueError(f'{name} 需要完整的 ui-v1 卡片和至少 0.5.0 的 minHub')
    for prop, limit in [('name',60),('description',180)]:
        s=settings[prop]
        if not s.strip() or len(s.encode('utf-16-le'))>limit*2 or any(unicodedata.category(c)=='Cc' or c in '<>' for c in s):
            raise ValueError(f'{name} 无效的 {prop}')
    pkg=settings['package']
    if settings['kind'] not in ('工具','着色器') or len(pkg)>128 or not re.fullmatch(r'(?:[a-z0-9_-]+\.)+[a-z0-9_-]+|assets',pkg) or pkg=='com.lgcchina.localization-hub':
        raise ValueError(f'{name} 无效的分类或原插件包名')
    if set(data)!={'id','targets','entries'} or data['id']!=name:
        raise ValueError(f'{name} 补丁标识或字段错误')
    targets=data['targets']
    if not isinstance(targets,list) or not 1<=len(targets)<=32:
        raise ValueError(f'{name} 需要 1 至 32 个目标')
    seen=set()
    for t in targets:
        if set(t)!={'assembly','type','mode'} or t['mode'] not in ('imgui','uitk','both'):
            raise ValueError(f'{name} 只支持 assembly、type 和 mode')
        asm, typ = t['assembly'], t['type']
        if (not re.fullmatch(r'[A-Za-z_][A-Za-z0-9_.-]{0,127}',asm) or len(typ)>220 or
            not re.fullmatch(r'[A-Za-z_][A-Za-z0-9_]*(?:[.+][A-Za-z_][A-Za-z0-9_]*)*',typ) or
            FORBIDDEN.match(asm) or FORBIDDEN.match(typ) or (asm,typ) in seen):
            raise ValueError(f'{name} 重复或不允许的目标 {asm}/{typ}')
        seen.add((asm,typ))

def ver(value):
    if not re.fullmatch(r'(0|[1-9][0-9]{0,5})(\.(0|[1-9][0-9]{0,5})){2}', value):
        raise ValueError(f'版本需为三个数字段 {value}')
    return tuple(map(int, value.split('.')))

def prepare():
    cfg = json.loads((DATA / 'versions.json').read_text(encoding='utf-8-sig'),object_pairs_hook=unique_fields)
    source = (ROOT / 'Editor/Core/LocalizationTool.cs').read_text(encoding='utf-8')
    registered = {m for m, body in re.findall(r'new\s+HubModule\(\s*"([a-z0-9_-]+)"(.*?)(?=new\s+HubModule\(|\n\s*};)',source,re.S)
                  if re.search(r'online\s*:\s*true',body)}
    files = {f.name.removesuffix('.zh-Hans.json') for f in DATA.glob('*.zh-Hans.json')}
    reserved=set(re.findall(r'new\s+HubModule\(\s*"([a-z0-9_-]+)"',source))-registered
    if not cfg or not registered.issubset(cfg) or reserved.intersection(cfg) or set(cfg)!=files or len(cfg)>256:
        raise ValueError('请保留专用在线模块，确认源文件与版本配置对应、不与内置模块重名，最多 256 项。')
    result = []
    for name, settings in sorted(cfg.items()):
        if not re.fullmatch(r'[a-z0-9_-]{1,48}', name):
            raise ValueError('无效的模块 ID')
        for key in ('version','minHub'):
            ver(settings[key])
        raw = (DATA / (name + '.zh-Hans.json')).read_bytes()
        if not 10 <= len(raw) <= 4*1024*1024:
            raise ValueError(f'{name} 词典为空或超过 4 MiB')
        data=json.loads(raw.decode('utf-8-sig'),object_pairs_hook=unique_fields)
        if name in registered:
            if set(settings)!={'version','minHub'} or set(data)!={'entries'}:
                raise ValueError(f'{name} 为已有专用模块，不能替换适配器')
        else:
            check_profile(name,settings,data)
        entries = data['entries']
        if not isinstance(entries, list) or not entries:
            raise ValueError(f'{name} 缺少词条')
        seen = set()
        for pair in entries:
            if set(pair)!={'key','value'}: raise ValueError(f'{name} 仅支持 key/value 词条')
            k, v = pair['key'], pair['value']
            if not k.strip() or not v.strip() or k in seen or sorted(re.findall(r'\{\d+\}', k)) != sorted(re.findall(r'\{\d+\}', v)):
                raise ValueError(f'{name} 词条重复、空白或占位符不一致 {k}')
            seen.add(k)
        item = dict(id=name, version=settings['version'], minHub=settings['minHub'],
                    bytes=len(raw), sha256=hashlib.sha256(raw).hexdigest())
        if name not in registered:
            for key in ('adapter','name','description','kind','package'):
                item[key]=settings[key]
        result.append((item, raw))
    return result

def emit(out):
    if out == ROOT or ROOT in out.parents:
        raise ValueError('输出目录应在项目之外。')
    target = out/'index.json'
    old = json.loads(target.read_bytes())['patches'] if target.exists() else []
    prior = {p['id']:p for p in old}
    data = prepare()
    index=json.dumps(dict(schema=1,patches=[p for p,_ in data]),indent=2,ensure_ascii=False).encode('utf-8')+b'\n'
    if len(index)>96*1024: raise ValueError('索引超过 96 KiB，请缩短卡片说明。')
    if set(prior) - {p['id'] for p, _ in data}:
        raise ValueError('本次操作会移除已有词典，请检查来源。')
    for item, raw in data:
        name = item['id']
        before = prior.get(name)
        if before and item != before and ver(item['version']) <= ver(before['version']):
            raise ValueError(f'{name} 词典已改变，请提高补丁版本。')
        path = out/name/(item['sha256']+'.json')
        if not path.resolve().is_relative_to(out) or (path.exists() and path.read_bytes()!=raw):
            raise ValueError(f'{name} 目标路径异常或历史文件校验失败')
    for item, raw in data:
        name=item['id']
        path=out/name/(item['sha256']+'.json')
        path.parent.mkdir(exist_ok=True, parents=True)
        if not path.exists() or path.read_bytes()!=raw:
            path.write_bytes(raw)
        print(name, item['version'], item['sha256'])
    attrs=out/'.gitattributes'
    if not attrs.exists():
        attrs.write_text('*.json -text\n',encoding='utf-8',newline='\n')
    target.write_bytes(index)

if __name__=='__main__':
    parser=argparse.ArgumentParser(description='校验并生成 patches 分支的词典和在线索引。不会联网或推送。')
    parser.add_argument('--out',type=Path,required=True)
    emit(parser.parse_args().out.resolve())
