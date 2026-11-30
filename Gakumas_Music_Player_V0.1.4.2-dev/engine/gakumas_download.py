"""Opt-in, verified downloads using the supplied Gakumas catalog URL template.
Only the exact HTTPS origin is allowed; no redirects, credentials or access bypass.
"""
import argparse, hashlib, json, os, re, shutil, sys, time, tempfile
from pathlib import Path
from collections import Counter
from urllib.request import build_opener, HTTPRedirectHandler, Request
from urllib.error import HTTPError, URLError
from gakumas_index import parse, valid, read, write, match, digest, kind, JACKET, SAFE, LIMIT

URL='https://object.asset.game-gakuen-idolmaster.jp/{o}'
CATEGORIES=('vocal','instrumental','bgm','png','cri','bundle')
class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self,*args,**kwargs): return None
class StopDownload(Exception): pass

def select(index, categories):
    groups,jackets=parse(index)
    if index.get('urlFormat')!=URL: raise ValueError('索引 URL 模板不受支持；仅允许已知 Gakumas HTTPS 资源服务器')
    if not categories or not set(categories)<=set(CATEGORIES): raise ValueError('请选择有效资源类别')
    result=[]
    def add(e,cat,folder,ext=''):
        if not valid(e) or e['size']>LIMIT or not SAFE.fullmatch(e['name']) or not re.fullmatch(r'[A-Za-z0-9_-]{1,128}',str(e.get('objectName',''))) or e.get('state') not in ('ADD','UPDATE') or str(e.get('generation','0'))!='0':
            raise ValueError('不支持的资源记录：'+str(e.get('name')))
        # Use content address as directory to avoid collisions across manifest versions.
        rel=Path(folder)/e['md5'].lower()/(e['name']+ext)
        result.append((e,cat,rel))
    for code,g in sorted(groups.items()):
        cat='bgm' if code.startswith('bgm_') else 'instrumental' if code.endswith('-inst') else 'vocal'
        if cat in categories and 'MP3' in g:add(g['MP3'],cat,'Music')
        if 'cri' in categories:
            for ext in ('ACB','AWB'):
                if ext in g:add(g[ext],'cri','CRI')
    if 'png' in categories:
        for name,entries in sorted(jackets.items()):
            for e in entries:add(e,'png','CoverPNG')
    if 'bundle' in categories:
        for e in index['assetBundleList']:
            if isinstance(e.get('name'),str) and e['name'].startswith(JACKET):add(e,'bundle','CoverBundle','.bundle')
    return result

def overlap(a,b): return a==b or a in b.parents or b in a.parents

def roots(local,dest):
    dest=Path(dest).resolve(); local=Path(local).resolve() if local else None
    if local and (not local.is_dir() or overlap(local,dest)):raise ValueError('本地游戏目录须存在，且下载目录不能与游戏目录重叠')
    if any(p.name.lower()=='octo' for p in (dest,*dest.parents)):raise ValueError('禁止向 Octo 游戏缓存目录写入')
    if dest.exists() and not dest.is_dir():raise ValueError('下载目录不是文件夹')
    return local,dest

def plan(index,categories,local,dest,progress=lambda s:None):
    local,dest=roots(local,dest); records=select(index,categories)
    entries=[e for e,_,_ in records]; found=set(); errors=[]; scanned=0
    for root in (local,dest):
        if root is None or not root.is_dir():continue
        progress('正在校验已有文件：'+str(root))
        hashes,_,stats,_,err=match(root,entries,progress);found.update(hashes);scanned+=stats['files_scanned'];errors.extend(err)
    pending=[];counts={c:{'total':0,'bytes':0,'skip':0,'skip_bytes':0,'pending':0,'pending_bytes':0} for c in CATEGORIES if c in categories}
    for e,c,rel in records:
        row=counts[c];row['total']+=1;row['bytes']+=e['size']
        if (e['size'],e['md5'].lower()) in found:row['skip']+=1;row['skip_bytes']+=e['size']
        else:row['pending']+=1;row['pending_bytes']+=e['size'];pending.append((e,c,rel))
    summary={'categories':counts,'total':len(records),'skipped':len(records)-len(pending),'pending':len(pending),'pending_bytes':sum(e['size'] for e,_,_ in pending),'files_scanned':scanned,'read_errors':errors,'destination':str(dest),'manifestEra':index['manifestEra'],'revision':index['revision']}
    return summary,pending,dest

def safe_target(dest,rel):
    path=dest/rel
    for p in (path,*path.parents):
        if p==dest:break
        if p.is_symlink() or getattr(p,'is_junction',lambda:False)():raise ValueError('下载路径含链接或目录联接：'+str(p))
    if not path.resolve().is_relative_to(dest):raise ValueError('下载路径越界')
    return path

def fetch(e,path,progress,opener=None):
    if path.exists():
        if path.is_file() and path.stat().st_size==e['size'] and digest(path)==e['md5'].lower():return 'skipped'
        raise ValueError('目标已存在但校验失败，未覆盖；请手动移动该文件后重试')
    path.parent.mkdir(parents=True,exist_ok=True)
    opener=opener or build_opener(NoRedirect())
    # Named temporary file; only a fully verified file becomes a final resource.
    for attempt in range(2):
        fd,tmpname=tempfile.mkstemp(prefix=path.name+'.',suffix='.part',dir=path.parent);os.close(fd);tmp=Path(tmpname)
        try:
            h=hashlib.md5();n=0;last=0
            req=Request(URL.replace('{o}',e['objectName']),headers={'Accept-Encoding':'identity','User-Agent':'GakumasMusicPlayer/0.1.2'})
            with opener.open(req,timeout=25) as response:
                if response.getcode()!=200:raise ValueError('服务器未返回完整文件 HTTP '+str(response.getcode()))
                with tmp.open('wb') as f:
                    while True:
                        chunk=response.read(128*1024)
                        if not chunk:break
                        n+=len(chunk)
                        if n>e['size']:raise ValueError('下载大小超过索引记录')
                        f.write(chunk);h.update(chunk)
                        if n-last>=512*1024 or n==e['size']:progress(n,e['size']);last=n
            if n!=e['size'] or h.hexdigest()!=e['md5'].lower():raise ValueError('下载大小或 MD5 不匹配')
            if path.exists():raise ValueError('目标已存在，未覆盖')
            # Atomic no-overwrite publication on the same volume.
            if os.name=='nt':os.rename(tmp,path)
            else:os.link(tmp,path)
            return 'downloaded'
        except HTTPError as ex:
            if ex.code in (401,403,429) or 300<=ex.code<400:raise StopDownload(f'HTTP {ex.code}：服务器限制或重定向，已停止，不尝试绕过') from ex
            if ex.code<500 or attempt:raise ValueError(f'HTTP {ex.code}') from ex
        except (URLError,TimeoutError,ConnectionError) as ex:
            if attempt:raise ValueError('网络错误：'+str(ex)) from ex
        finally:tmp.unlink(missing_ok=True)
        time.sleep(1)
    raise RuntimeError('下载失败')

def run_download(index,categories,local,dest,report,progress=lambda s:None,fetcher=fetch,max_files=None):
    summary,pending,dest=plan(index,categories,local,dest,progress);dest.mkdir(parents=True,exist_ok=True)
    if shutil.disk_usage(dest).free<sum(e['size'] for e,_,_ in pending[:max_files]):raise ValueError('下载目录剩余空间不足')
    summary.update(downloaded=0,failed=0,late_skipped=0,completed_bytes=0,results=[],stopped=None)
    total=len(pending);summary['unattempted']=total;write(report,summary)
    for i,(e,cat,rel) in enumerate(pending[:max_files]):
        progress(f'PROGRESS {i} {total} {summary["completed_bytes"]} {summary["pending_bytes"]} | {e["name"]}')
        result={'name':e['name'],'category':cat,'size':e['size'],'md5':e['md5'],'path':str(rel)}
        try:
            path=safe_target(dest,rel)
            def chunk(n,size):progress(f'PROGRESS {i} {total} {summary["completed_bytes"]+n} {summary["pending_bytes"]} | {e["name"]} ({n}/{size} B)')
            state=fetcher(e,path,chunk);result['status']=state
            summary['downloaded' if state=='downloaded' else 'late_skipped']+=1;summary['completed_bytes']+=e['size']
            result['signature']=kind(path)
        except StopDownload as ex:
            result.update(status='failed',error=str(ex));summary['failed']+=1;summary['stopped']=str(ex)
        except Exception as ex:
            result.update(status='failed',error=str(ex));summary['failed']+=1
        summary['results'].append(result);summary['unattempted']=total-len(summary['results']);write(report,summary)
        if summary['stopped']:break
        # Stop repeated failures to avoid hammering an unavailable server.
        if len(summary['results'])>=3 and all(x['status']=='failed' for x in summary['results'][-3:]):
            summary['stopped']='连续 3 项下载失败，已停止；请检查报告后重试';break
        time.sleep(.15)
    summary['unattempted']=total-len(summary['results']);write(report,summary)
    progress(f'PROGRESS {len(summary["results"])} {total} {summary["completed_bytes"]} {summary["pending_bytes"]} | 任务结束')
    return summary

def main():
    p=argparse.ArgumentParser();p.add_argument('command',choices=('plan','download'));p.add_argument('--index',required=True);p.add_argument('--dest',required=True);p.add_argument('--local');p.add_argument('--categories',nargs='+',choices=CATEGORIES,required=True);p.add_argument('--report');p.add_argument('--test-one',action='store_true');a=p.parse_args()
    progress=lambda s:print(s,file=sys.stderr,flush=True)
    index=read(a.index)
    if a.command=='plan':result,_,_=plan(index,a.categories,a.local,a.dest,progress)
    else:
        if not a.report:p.error('download requires --report')
        result=run_download(index,a.categories,a.local,a.dest,a.report,progress,max_files=1 if a.test_one else None)
    print(json.dumps({k:v for k,v in result.items() if k!='results'},ensure_ascii=False))
if __name__=='__main__':
    try:main()
    except Exception as e:print(str(e),file=sys.stderr);sys.exit(1)
