"""Local-only Gakumas catalog adapter. No downloads or guessed decryption."""
import argparse, hashlib, json, os, re, sys, shutil, tempfile
from pathlib import Path
from collections import Counter, defaultdict

PREFIX='sud_music_general_'
JACKET='img_general_music_jacket_'
MD5=re.compile(r'[0-9a-f]{32}',re.I)
SAFE=re.compile(r'[a-zA-Z0-9_.-]+')
LIMIT=256*1024*1024

def read(path): return json.loads(Path(path).read_text(encoding='utf-8-sig'))
def write(path,data):
    path=Path(path); path.parent.mkdir(parents=True,exist_ok=True)
    with tempfile.NamedTemporaryFile(dir=path.parent,mode='w',encoding='utf-8',delete=False) as f:
        tmp=Path(f.name);json.dump(data,f,ensure_ascii=False,indent=2)
    try: os.replace(tmp,path)
    finally: tmp.unlink(missing_ok=True)

def valid(e):
    return (isinstance(e,dict) and isinstance(e.get('id'),int) and isinstance(e.get('name'),str)
        and type(e.get('size')) is int and e['size']>0 and isinstance(e.get('md5'),str) and MD5.fullmatch(e['md5']))

def digest(path):
    with path.open('rb') as f: return hashlib.file_digest(f,'md5').hexdigest()

def kind(path):
    with path.open('rb') as f: h=f.read(16)
    if h.startswith(b'ID3') or (len(h)>3 and h[0]==255 and h[1]&0xe0==0xe0 and h[1]&0x18!=8 and h[1]&6!=0 and h[2]&0xf0 not in (0,0xf0) and h[2]&12!=12):return 'MP3'
    if h.startswith(b'@UTF'):return 'ACB'
    if h.startswith(b'AFS2'):return 'AWB'
    if h.startswith(b'\x89PNG\r\n\x1a\n'):return 'PNG'
    if h.startswith(b'UnityFS\0'):return 'UnityFS'
    return 'unknown:'+h[:8].hex()

def cover_name(code):
    if code.startswith('bgm_'):return JACKET+'bgm-01.png'
    m=re.fullmatch(r'([a-z0-9]+)-(\d+)-([a-z0-9]+)_game(-inst)?',code)
    if not m:return None
    family,num,artist,inst=m.groups()
    if family=='all': suffix=f'all-{num}-inst' if inst and artist=='all' else f'all-{artist}-{num}'
    elif family=='unit':suffix=f'unit-{artist}-{num}'
    elif family==artist:suffix=f'char-{artist}-{num}'
    else:return None
    return JACKET+suffix+'.png'

def cover_candidates(code):
    """Prefer exact performer art, then explicit same-song common art, then instrumental art.
    Never borrow a different performer's jacket. BGM uses the explicit catalog common jacket.
    """
    exact=cover_name(code)
    if not exact:return []
    candidates=[(exact,'bgm_common' if code.startswith('bgm_') else 'exact')]
    m=re.fullmatch(r'all-(\d+)-([a-z0-9]+)_game(-inst)?',code)
    if m:
        num=m.group(1)
        for suffix,mode in [(f'all-cmmn-{num}-before','common_before'),(f'all-{num}-inst','shared_instrumental')]:
            name=JACKET+suffix+'.png'
            if name!=exact:candidates.append((name,mode))
    return candidates

def parse(index):
    if not isinstance(index,dict) or index.get('schemaVersion')!=1 or index.get('platform')!='DMM Windows' or index.get('applicationId')!=400 or type(index.get('manifestEra')) is not int or type(index.get('revision')) is not int:
        raise ValueError('不是支持的 Gakumas DMM schemaVersion=1 索引')
    for key in ('resourceList','assetBundleList'):
        if not isinstance(index.get(key),list):raise ValueError('缺少 '+key)
    resources=index['resourceList']; bundles=index['assetBundleList']
    groups=defaultdict(dict); jackets=defaultdict(list)
    for e in resources:
        if not isinstance(e,dict):raise ValueError('无效资源记录')
        name=e.get('name','')
        if not isinstance(name,str):raise ValueError('无效资源名称')
        if name.startswith(PREFIX) and SAFE.fullmatch(name) and Path(name).suffix.lower() in ('.mp3','.acb','.awb'):
            if not valid(e):raise ValueError('无效音乐索引：'+name)
            code,ext=name[len(PREFIX):].rsplit('.',1);ext=ext.upper()
            if ext in groups[code]:raise ValueError('重复音乐索引：'+name)
            groups[code][ext]=e
        elif name.startswith(JACKET) and name.endswith('.png') and SAFE.fullmatch(name):
            if not valid(e):raise ValueError('无效封面索引：'+name)
            jackets[name].append(e)
    return groups,jackets

def match(root, entries, progress):
    sizes={e['size'] for e in entries if e['size']<=LIMIT}; by_hash=defaultdict(list); by_size=defaultdict(list)
    stats=Counter(); samples=[]; errors=[]
    def err(e):
        stats['read_errors']+=1
        if len(errors)<30:errors.append(str(e))
    for base,dirs,files in os.walk(root,followlinks=False,onerror=err):
        dirs[:]=[d for d in dirs if not (Path(base)/d).is_symlink() and not (getattr(Path(base)/d,'is_junction',lambda:False)())]
        for name in files:
            p=Path(base)/name
            try:
                if p.is_symlink() or not p.is_file() or p.name.endswith('.part'):continue
                n=p.stat().st_size;stats['files_scanned']+=1
                if len(samples)<30:samples.append({'path':str(p.relative_to(root)),'size':n})
                if n not in sizes:continue
                stats['size_candidates']+=1; h=digest(p); stats['hashed_files']+=1
                by_hash[n,h].append(p);by_size[n].append((p,h))
                if stats['hashed_files']%50==0:progress(f'本地 MD5 校验 {stats["hashed_files"]} 文件')
            except OSError as ex:err(ex)
    return by_hash,by_size,stats,samples,errors

def checked_copy(path,e,target,expected):
    path=Path(path);target=Path(target)
    if not valid(e) or e['size']>LIMIT or path.stat().st_size!=e['size']:raise ValueError('资源大小不符或超限')
    target.parent.mkdir(parents=True,exist_ok=True)
    with tempfile.NamedTemporaryFile(dir=target.parent,delete=False) as f:
        tmp=Path(f.name)
        try:
            with path.open('rb') as source:shutil.copyfileobj(source,f)
        except BaseException:
            f.close();tmp.unlink(missing_ok=True);raise
    try:
        if tmp.stat().st_size!=e['size'] or digest(tmp)!=e['md5'].lower():raise ValueError('资源 MD5 不符：'+e['name'])
        if kind(tmp)!=expected:raise ValueError('资源不是可识别的 '+expected+'：'+e['name'])
        os.replace(tmp,target)
    finally:tmp.unlink(missing_ok=True)
    return target

def build(root,index,covers,progress=lambda x:None,extract=True,extra_roots=()):
    root=Path(root).resolve();covers=Path(covers).resolve()
    if not root.is_dir():raise ValueError('请选择有效的 Gakumas 游戏资源目录')
    groups,jackets=parse(index)
    all_entries=[e for g in groups.values() for e in g.values()]+[e for g in jackets.values() for e in g]
    progress(f'索引识别 {len(groups)} 组音乐；正在只读扫描本地缓存…')
    by_hash,by_size,stats,samples,errors=match(root,all_entries,progress)
    roots=[root]
    for extra in extra_roots:
        extra=Path(extra).resolve()
        if not extra.is_dir():raise ValueError('独立资源目录不存在：'+str(extra))
        if any(extra==r or extra in r.parents or r in extra.parents for r in roots):continue
        roots.append(extra)
        h,z,st,ss,er=match(extra,all_entries,progress)
        for k,v in h.items():by_hash[k].extend(v)
        for k,v in z.items():by_size[k].extend(v)
        stats.update(st);errors.extend(er)
    counts=Counter({'catalog_groups':len(groups),'catalog_mp3':sum('MP3' in g for g in groups.values()),'catalog_acb':sum('ACB' in g for g in groups.values()),'catalog_awb':sum('AWB' in g for g in groups.values()),'catalog_png':sum(map(len,jackets.values()))})
    counts.update(stats); songs=[];details=[];copied_covers={}
    def locate(e,expected):
        if not e:return None,{'status':'not_in_catalog'}
        info={'name':e['name'],'id':e['id'],'size':e['size'],'md5':e['md5']}
        paths=by_hash.get((e['size'],e['md5'].lower()),[])
        if not paths:
            info['status']='no_md5_match';info['same_size_count']=len(by_size.get(e['size'],[]));info['same_size_examples']=[{'path':str(p),'md5':h} for p,h in by_size.get(e['size'],[])[:3]];return None,info
        p=sorted(paths,key=str)[0];info.update(path=str(p),signature=kind(p),copies=len(paths))
        if info['signature']!=expected:info['status']='unsupported_payload';return None,info
        info['status']='verified';return p,info
    for i,(code,g) in enumerate(sorted(groups.items())):
        if i%25==0:progress(f'匹配音乐 {i}/{len(groups)}，可播放候选 {len(songs)}')
        category='BGM' if code.startswith('bgm_') else '伴奏' if code.endswith('-inst') else '演唱'
        counts['catalog_'+category]+=1
        detail={'code':code,'category':category,'audio':{}};details.append(detail)
        paths={}
        for ext in ('MP3','ACB','AWB'):
            p,info=locate(g.get(ext),ext);detail['audio'][ext]=info;paths[ext]=p
            counts[ext+'_'+info['status']]+=1
        primary='MP3' if paths['MP3'] else 'ACB' if paths['ACB'] and paths['AWB'] else 'AWB' if paths['AWB'] else None
        if not primary:detail['status']='no_supported_local_audio';counts['missing_or_unsupported']+=1;continue
        detail['status']='local_candidate';detail['selected']=primary;counts['selected_'+primary]+=1
        cover=None; candidates=cover_candidates(code);detail['cover_resource']=cover_name(code)
        detail['cover_attempts']=[];detail['cover']={'status':'no_unique_named_cover'}
        for cn,mode in candidates:
            if len(jackets.get(cn,[]))!=1:continue
            ce=jackets[cn][0];cp,ci=locate(ce,'PNG');ci['association']=mode
            detail['cover_attempts'].append(ci);detail['cover']=ci
            if not cp:continue
            if not extract:break
            try:
                key=(ce['size'],ce['md5'].lower())
                if key not in copied_covers:
                    copied_covers[key]=str(checked_copy(cp,ce,covers/('gakumas_'+key[1]+'.png'),'PNG'))
                cover=copied_covers[key]
                detail['cover_resource']=cn;counts['cover_extracted']+=1;counts['cover_'+mode]+=1
                break
            except (ValueError,OSError) as ex:ci['status']='copy_failed';ci['error']=str(ex)
        title=code
        songs.append(dict(Id=code,Title=title,Audio=str(paths[primary]),Cover=cover,Kind=primary,Evidence=category+'；MD5 已核对，音轨/封面待确认',Subsong=1,Native=g[primary],Companion=g['AWB'] if primary=='ACB' else None,CompanionAudio=str(paths['AWB']) if primary=='ACB' else None))
    counts['local_candidates']=len(songs)
    report=dict(schemaVersion=1,manifestEra=index['manifestEra'],revision=index['revision'],root=str(root),roots=[str(r) for r in roots],catalog_entries=len(index['resourceList'])+len(index['assetBundleList']),counts=dict(counts),cache_path_samples=samples,read_errors=errors,details=details,notes=['按文件大小和实际 MD5 匹配，不假设 Octo 文件名规则。','仅支持已识别明文 MP3/ACB/AWB/PNG；不支持的文件头记录在报告中。','ACB/AWB 默认第 1 子音轨，未核验内容；封面优先专属 PNG，其次同曲公共或伴奏 PNG，报告注明 association；BGM 使用索引中唯一 bgm-01 公共 PNG；公共封面实际视觉内容待确认。','索引扫描只读，不修改游戏文件。'])
    return songs,report

def prepare(request,out):
    song=read(request);e=song['Native'];side=song.get('Companion');ext=song['Kind']
    name=e['name']
    if ext not in ('MP3','ACB','AWB') or not SAFE.fullmatch(name) or not name.startswith(PREFIX) or not name.endswith('.'+ext.lower()):raise ValueError('无效音频资源名称')
    out=Path(out).resolve()
    if ext=='ACB':
        if not side or side['name']!=name[:-4]+'.awb':raise ValueError('ACB/AWB 配对不一致')
        checked_copy(song['CompanionAudio'],side,out/side['name'],'AWB')
    return checked_copy(song['Audio'],e,out/name,ext)

def main():
    p=argparse.ArgumentParser();sub=p.add_subparsers(dest='command',required=True);a=sub.add_parser('index')
    for key in ('root','index','output','report','covers'):a.add_argument('--'+key,required=True,type=Path)
    a.add_argument('--extra-root',action='append',default=[],type=Path);a.add_argument('--skip-covers',action='store_true');a=sub.add_parser('prepare');a.add_argument('--request',required=True,type=Path);a.add_argument('--out',required=True,type=Path);args=p.parse_args()
    if args.command=='index':
        songs,report=build(args.root,read(args.index),args.covers,lambda s:print(s,file=sys.stderr,flush=True),not args.skip_covers,args.extra_root)
        write(args.output,songs);write(args.report,report);print(json.dumps(report['counts'],ensure_ascii=False))
    else:print(prepare(args.request,args.out))
if __name__=='__main__':
    try:main()
    except Exception as e:print(str(e),file=sys.stderr);sys.exit(1)
