"""Opt-in, verified downloads using the supplied Gakumas catalog URL template.
Only the exact HTTPS origin is allowed; no redirects, credentials or access bypass.
"""
import argparse, hashlib, json, os, re, shutil, sys, time, tempfile, http.client, threading
from concurrent.futures import ThreadPoolExecutor, wait
from download_transport import create_transport, NoRedirect
from download_tasks import Cancelled, FileCancellation, check_cancel, TaskControl, DownloadStats
from pathlib import Path
from urllib.request import build_opener, Request
from urllib.error import HTTPError, URLError
from gakumas_index import parse, valid, read, write, match, digest, kind, JACKET, SAFE, LIMIT

URL='https://object.asset.game-gakuen-idolmaster.jp/{o}'
CATEGORIES=('vocal','instrumental','bgm','png','cri','bundle')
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

# Streaming/cancellation/retry pattern adapted from SCSP target_download.stream_publish.
# Gakumas keeps its original URL, mandatory MD5, no-clobber publication and
# immediate stop for 401/403/429/redirects. The injected opener API is retained for tests.
def fetch(e,path,progress,opener=None,*,transport=None,cancel=None,on_chunk=None,on_retry=lambda s:None,guard=lambda:None):
    cancel=cancel or TaskControl(threading.Event())
    check_cancel(cancel);guard()
    if path.exists():
        if path.is_file() and path.stat().st_size==e['size'] and digest(path)==e['md5'].lower():return 'skipped'
        raise ValueError('目标已存在但校验失败，未覆盖；请手动移动该文件后重试')
    path.parent.mkdir(parents=True,exist_ok=True);guard()
    opener=opener or (None if transport is not None else build_opener(NoRedirect()))
    url=URL.replace('{o}',e['objectName'])
    for attempt in range(3):
        check_cancel(cancel);cancel.before_request() if hasattr(cancel,'before_request') else None
        fd,tmpname=tempfile.mkstemp(prefix=path.name+'.',suffix='.part',dir=path.parent);os.close(fd);tmp=Path(tmpname)
        try:
            h=hashlib.md5();n=0;last=0
            req=Request(url,headers={'Accept-Encoding':'identity','User-Agent':'GakumasMusicPlayer/0.1.4.4'})
            with (transport.open(url,timeout=20) if transport is not None else opener.open(req,timeout=20)) as response:
                if response.getcode()!=200:raise ValueError('服务器未返回完整文件 HTTP '+str(response.getcode()))
                with tmp.open('wb') as f:
                    while True:
                        check_cancel(cancel)
                        chunk=getattr(response,'read1',response.read)(128*1024)
                        if not chunk:break
                        n+=len(chunk)
                        if on_chunk is not None:on_chunk(n,len(chunk))
                        if n>e['size']:raise ValueError('下载大小超过索引记录')
                        f.write(chunk);h.update(chunk)
                        if n-last>=512*1024 or n==e['size']:progress(n,e['size']);last=n
                    if n!=e['size'] or h.hexdigest()!=e['md5'].lower():raise ValueError('下载大小或 MD5 不匹配')
            check_cancel(cancel);guard()
            if path.exists():raise ValueError('目标已存在，未覆盖')
            if os.name=='nt':os.rename(tmp,path)
            else:os.link(tmp,path)
            return 'downloaded'
        except HTTPError as ex:
            code=ex.code;delay=ex.headers.get('Retry-After','') if ex.headers else '';ex.close()
            if code in (401,403,429) or 300<=code<400:raise StopDownload(f'HTTP {code}：服务器限制或重定向，已停止，不尝试绕过') from ex
            if code not in (408,500,502,503,504) or attempt==2:raise ValueError(f'HTTP {code}') from ex
            if delay and (not delay.isdigit() or int(delay)>30):raise ValueError(f'HTTP {code}：服务器要求稍后重试') from ex
            pause=int(delay) if delay.isdigit() else 2**attempt
            if delay and hasattr(cancel,'defer'):cancel.defer(pause)
        except (OSError,http.client.HTTPException) as ex:
            if attempt==2 or isinstance(ex,FileExistsError):raise
            pause=2**attempt
        finally:tmp.unlink(missing_ok=True)
        on_retry(f'网络重试 {attempt+1}/2: {e["name"]}')
        if cancel.wait(pause):raise Cancelled('下载已取消')
    raise RuntimeError('下载失败')


def run_download(index,categories,local,dest,report,progress=lambda s:None,fetcher=None,max_files=None,workers=1,cancel=None):
    if workers not in (1,2,4):raise ValueError('并发数仅支持 1、2、4')
    external=cancel or threading.Event();control=TaskControl(external);check_cancel(control)
    summary,pending,dest=plan(index,categories,local,dest,progress);check_cancel(control)
    dest.mkdir(parents=True,exist_ok=True)
    selected=pending[:max_files];target_bytes=sum(e['size'] for e,_,_ in selected)
    if shutil.disk_usage(dest).free<target_bytes:raise ValueError('下载目录剩余空间不足')
    total=len(pending);count=min(workers,len(selected)) if fetcher is None else min(1,len(selected))
    summary.update(downloaded=0,failed=0,late_skipped=0,completed_bytes=0,results=[],stopped=None,unattempted=total,
                   workers=count,network_bytes=0,cancelled=0,task_files=len(selected),task_bytes=target_bytes)
    write(report,summary)
    if not count:return summary
    # Same SCSP task controller, stats protocol, queue/pool and heartbeat pattern.
    stats=DownloadStats(dict(bytes=target_bytes,missing=len(selected)),progress);stats.emit('准备下载',force=True)
    queue=iter(selected);queue_lock=threading.Lock();last_report=time.monotonic()
    def save(force=False):
        nonlocal last_report
        with stats.lock:
            now=time.monotonic()
            if not force and now-last_report<1:return
            summary.update(downloaded=stats.done,late_skipped=stats.late,completed_bytes=stats.complete,network_bytes=stats.network,
                           unattempted=total-len(summary['results']),elapsed_seconds=now-stats.start)
            write(report,summary);last_report=now
    def worker():
        transport=None
        try:
            if fetcher is None:transport=create_transport(URL.split('{o}',1)[0])
            while not control.is_set():
                control.before_request()
                with queue_lock:
                    if control.is_set():return
                    item=next(queue,None)
                if item is None:return
                e,cat,rel=item;entry=dict(e,file=str(rel));result={'name':e['name'],'category':cat,'size':e['size'],'md5':e['md5'],'path':str(rel)}
                status='failed';error=None
                try:
                    check_cancel(control);path=safe_target(dest,rel);stats.begin(entry)
                    if fetcher is None:
                        status=fetch(e,path,lambda *args:None,transport=transport,cancel=control,on_chunk=lambda n,b:stats.chunk(entry,n,b),on_retry=lambda msg:stats.retry(entry,msg),guard=lambda:safe_target(dest,rel))
                    else:
                        status=fetcher(e,path,lambda n,size:None);check_cancel(control)
                        if status=='downloaded':stats.chunk(entry,e['size'],e['size'])
                    result['signature']=kind(path)
                except Cancelled as ex:status='cancelled';error=str(ex)
                except Exception as ex:
                    status='failed';error=str(ex);control.stop.set()
                with stats.lock:
                    result['status']=status
                    if error is not None:result['error']=error
                    summary['results'].append(result)
                    if status=='failed':
                        summary['failed']+=1;summary['stopped']=summary['stopped'] or error
                        progress('失败，停止后续下载: '+e['name']+' | '+error)
                    if status=='cancelled':summary['cancelled']+=1
                    stats.finish(entry,status,True,error);save()
                if status in ('failed','cancelled'):return
        except Cancelled:return
        except Exception as ex:
            control.stop.set()
            with stats.lock:
                summary['stopped']=summary['stopped'] or str(ex);progress('下载工作线程失败: '+str(ex))
        finally:
            if transport is not None:transport.close()
    with ThreadPoolExecutor(max_workers=count,thread_name_prefix='gakumas-download') as pool:
        futures=[pool.submit(worker) for _ in range(count)]
        while True:
            _,remaining=wait(futures,timeout=.25)
            if not remaining:break
            stats.heartbeat();save()
        for future in futures:future.result()
    if external.is_set():summary['stopped']=summary['stopped'] or '下载已取消'
    stats.emit('任务结束',force=True);save(force=True)
    return summary


def main():
    p=argparse.ArgumentParser();p.add_argument('command',choices=('plan','download'));p.add_argument('--index',required=True);p.add_argument('--dest',required=True);p.add_argument('--local');p.add_argument('--categories',nargs='+',choices=CATEGORIES,required=True);p.add_argument('--report');p.add_argument('--test-one',action='store_true');p.add_argument('--workers',type=int,choices=(1,2,4),default=4);p.add_argument('--cancel-file',default='');a=p.parse_args()
    progress=lambda s:print(s,file=sys.stderr,flush=True)
    index=read(a.index)
    if a.command=='plan':result,_,_=plan(index,a.categories,a.local,a.dest,progress)
    else:
        if not a.report:p.error('download requires --report')
        result=run_download(index,a.categories,a.local,a.dest,a.report,progress,max_files=1 if a.test_one else None,workers=1 if a.test_one else a.workers,cancel=FileCancellation(a.cancel_file))
    print(json.dumps({k:v for k,v in result.items() if k!='results'},ensure_ascii=False))
if __name__=='__main__':
    try:main()
    except Exception as e:print(str(e),file=sys.stderr,flush=True);sys.exit(1)
