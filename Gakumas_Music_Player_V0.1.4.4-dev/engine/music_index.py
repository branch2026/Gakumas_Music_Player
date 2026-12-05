"""SCSP Music Player adapter, GPL-3.0. Local-only catalog matching.
Uses SCSP-Resource-Downloader v0.1.6 (see upstream notice).
"""
import argparse, hashlib, json, re, sys
from collections import defaultdict, Counter
from pathlib import Path, PurePosixPath
import scsp_download as core
from resource_taxonomy import classify_resource

KEY = re.compile(r'[A-Z2-7]{26}')
CODE = re.compile(r'\d{3}_[a-z0-9]+')

def read_json(path):
    return json.loads(Path(path).read_text(encoding='utf-8-sig'))

def save_json(path, obj):
    core.write_json(Path(path), obj)

def local_path(root, entry):
    key = entry['file']
    if not KEY.fullmatch(key) or core.real_name(entry) != key:
        raise ValueError('索引资源名校验失败: '+str(key))
    # Accept a directly selected resource folder as well as the original D parent.
    resource_dir = root / 'D' if (root / 'D').is_dir() else root
    p = resource_dir / key[:2] / key
    try:
        if p.is_file() and p.stat().st_size == entry['size']:
            return p
    except OSError:
        pass
    return None

def payload(path, entry):
    path = Path(path)
    if path.name != entry['file'] or core.real_name(entry) != entry['file']:
        raise ValueError('资源文件名与索引不一致')
    if not 0 < entry['size'] <= core.MAX_FILE or path.stat().st_size != entry['size']:
        raise ValueError('资源大小变化或超限: '+str(path))
    data = path.read_bytes()
    if len(data)!=entry['size'] or (entry.get('sha256') and hashlib.sha256(data).hexdigest()!=entry['sha256']):
        raise ValueError('资源大小或 SHA-256 校验失败: '+str(path))
    return core.decode_asset(entry,data)

def version(data): return (data.get('game_version'),data.get('resource_version'))

def cover_keys(entry):
    # Verified against the user-provided v2.20.0 catalog: numeric jacket IDs, no zero padding.
    if entry['type'].casefold() != 'png':
        return
    name=entry['name']
    match=re.fullmatch(r'music_jacket_([1-9][0-9]*)\.png',PurePosixPath(name).name,re.I)
    if match:
        yield int(match[1]),name

def build(root,index,names,cover_dir,progress=lambda msg:None, extract_covers=False):
    root=Path(root).resolve(); cover_dir=Path(cover_dir).resolve()
    if not root.is_dir(): raise ValueError('请选择有效的游戏资源目录')
    if index.get('schema')!=1 or not isinstance(index.get('entries'),list) or not all(version(index)):
        raise ValueError('不支持的资源索引格式或缺少版本')
    entries=index['entries']; issues=[]; counts=Counter()
    localized={}
    if names is None: issues.append('缺少 song-names.json：仅显示内部歌曲代码')
    elif version(names)!=version(index): issues.append('song-names.json 版本不匹配：拒绝使用名称表')
    else:
        localized=names.get('songs',{})
        if not isinstance(localized,dict): raise ValueError('歌曲名称表格式不正确')
    families={s['code'] for s in core.discover_songs(entries)}
    by_name=defaultdict(list); banks=defaultdict(list); covers=defaultdict(list)
    for e in entries:
        kind=e['type'].lower(); name=e['name'].casefold()
        if kind in ('acb','awb'):
            by_name[name].append(e)
            stem=PurePosixPath(name).stem
            if CODE.fullmatch(stem) and classify_resource(e)['category']=='audio_song':
                banks[stem].append(e)
        if kind in ('png','jpg','jpeg','asset'):
            for k,n in cover_keys(e): covers[k].append((e,n))
    songs=[]; details=[]; cover_dir.mkdir(parents=True,exist_ok=True)
    for i,(code,group) in enumerate(sorted(banks.items())):
        if i%10==0: progress(f'歌曲及封面处理 {i}/{len(banks)}')
        # Prefer exact main ACB; AWB-only allowed only when no ACB catalog entry exists.
        acbs=[e for e in group if e['type']=='acb']; awbs=[e for e in group if e['type']=='awb']
        primary=acbs or awbs
        if len(primary)!=1:
            counts['ambiguous']+=1; details.append(dict(code=code,status='ambiguous primary',entries=[e['name'] for e in primary])); continue
        entry=primary[0]; path=local_path(root,entry)
        if path is None:
            counts['missing_or_size_mismatch']+=1; details.append(dict(code=code,status='missing or size mismatch',file=entry['file'])); continue
        side=None; sidepath=None
        if entry['type']=='acb':
            matches=by_name[entry['name'][:-4].casefold()+'.awb']
            if len(matches)>1:
                counts['ambiguous']+=1; details.append(dict(code=code,status='ambiguous AWB')); continue
            if matches:
                side=matches[0];sidepath=local_path(root,side)
                if sidepath is None:
                    counts['missing_awb']+=1;details.append(dict(code=code,status='missing or wrong size AWB',file=side['file']));continue
        meta=localized.get(code,{})
        title=meta.get('title') if isinstance(meta,dict) and meta.get('id')==int(code[:3]) else None
        if not isinstance(title,str) or not title.strip():title=code
        evidence='主歌曲包候选（音轨待核验）'
        if title!=code: counts['localized']+=1
        if code in families or title!=code: counts['identity_supported']+=1
        else: evidence='仅命名候选（音轨待核验）'
        image=None; cover_status='无封面候选'; cover_resource=None; cover_file=None; cover_native=None; cover_path=None
        matches={(e['id'],n):(e,n) for e,n in covers[int(code[:3])]}
        if len(matches)==1:
            ce,cn=next(iter(matches.values())); cover_resource=cn;cover_file=ce['file']
            counts['cover_matched']+=1
            try:
                cp=local_path(root,ce)
                if cp is None:
                    cover_status='封面资源未下载或大小不符'
                    counts['cover_missing']+=1
                else:
                    cover_status='已定位封面，等待 C# 解码'
                    cover_native=ce; cover_path=str(cp)
                    counts['cover_located']+=1
            except Exception as e:
                cover_status='提取失败: '+str(e);counts['cover_failed']+=1
        elif len(matches)>1:
            cover_status='多个候选，拒绝自动关联';counts['cover_ambiguous']+=1
        else: counts['cover_unmatched']+=1
        songs.append(dict(Id=code,Title=title,Audio=str(path),Cover=image,Kind=entry['type'].upper(),Evidence=evidence,Subsong=1,Native=entry,Companion=side,CompanionAudio=str(sidepath) if sidepath else None))
        details.append(dict(code=code,title=title,status='local main bank candidate',resource=entry['name'],file=entry['file'],awb=side['file'] if side else None,cover=cover_status,cover_resource=cover_resource,cover_file=cover_file,cover_native=cover_native,cover_path=cover_path))
    counts['local_candidates']=len(songs);counts['catalog_main_codes']=len(banks)
    progress(f'歌曲及封面处理 {len(banks)}/{len(banks)}；已定位封面 {counts["cover_located"]}/{len(songs)}')
    return songs,dict(schema=1,game_version=index['game_version'],resource_version=index['resource_version'],name_index_complete=index.get('name_index_complete'),unmapped_files=index.get('unmapped_files'),catalog_entries=len(entries),counts=dict(counts),issues=issues,details=details,verification='按索引文件名和大小匹配；未确认真实曲名、封面或完整歌曲音轨；有 SHA-256 时在实际提取时核对。')

def prepare(request,out):
    song=read_json(request);out=Path(out).resolve();out.mkdir(parents=True,exist_ok=True)
    entry=song['Native']; side=song.get('Companion')
    # Preserve original basename and extension for CRI sidecar lookup.
    name=PurePosixPath(entry['name']).name
    if not re.fullmatch(r'[a-zA-Z0-9_.-]+\.(?:acb|awb)',name,re.I): raise ValueError('无效音频资源名称')
    if side:
        side_name=PurePosixPath(side['name']).name
        if entry['type']!='acb' or side['type']!='awb' or side_name.casefold()!=name[:-4].casefold()+'.awb':raise ValueError('ACB/AWB 配对不一致')
        (out/(name[:-4]+'.awb')).write_bytes(payload(song['CompanionAudio'],side))
    target=out/name; target.write_bytes(payload(song['Audio'],entry)); return target

def main():
    p=argparse.ArgumentParser(); sub=p.add_subparsers(dest='command',required=True)
    a=sub.add_parser('index')
    for key in ('root','index','output','report','covers'):a.add_argument('--'+key,required=True,type=Path)
    a.add_argument('--names',type=Path)
    a.add_argument('--skip-covers',action='store_true')
    a=sub.add_parser('prepare');a.add_argument('--request',required=True,type=Path);a.add_argument('--out',required=True,type=Path)
    args=p.parse_args()
    if args.command=='index':
        songs,report=build(args.root,read_json(args.index),read_json(args.names) if args.names else None,args.covers,lambda s:print(s,file=sys.stderr,flush=True),extract_covers=not args.skip_covers)
        save_json(args.output,songs);save_json(args.report,report)
        print(json.dumps(report['counts'],ensure_ascii=False))
    else: print(prepare(args.request,args.out))
if __name__=='__main__':
    try:main()
    except Exception as e: print(str(e),file=sys.stderr);sys.exit(1)
