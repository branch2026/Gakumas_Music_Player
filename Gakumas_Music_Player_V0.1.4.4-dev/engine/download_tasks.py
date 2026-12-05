"""Common task control and statistics, copied from SCSP Music Player V0.4.2.5.1-dev
engine/target_download.py (GPL-3.0). Game-specific records adapted by caller.
"""
import time, threading, json
from pathlib import Path
from collections import deque

class Cancelled(Exception): pass

class FileCancellation:
    def __init__(self,path):self.path=Path(path) if path else None
    def is_set(self):return self.path is not None and self.path.exists()
    def wait(self,seconds):
        end=time.monotonic()+seconds
        while not self.is_set() and time.monotonic()<end:time.sleep(min(.1,max(0,end-time.monotonic())))
        return self.is_set()

def check_cancel(cancel):
    if cancel.is_set():raise Cancelled('下载已取消')


class TaskControl:
    """Shared cooldown and stop signal. Existing requests may finish a read before stopping."""
    def __init__(self, external):
        self.external=external; self.stop=threading.Event(); self.lock=threading.Lock(); self.until=0.0
    def is_set(self):return self.stop.is_set() or self.external.is_set()
    def wait(self,seconds):
        end=time.monotonic()+seconds
        while not self.is_set() and time.monotonic()<end:self.stop.wait(min(.1,max(0,end-time.monotonic())))
        return self.is_set()
    def defer(self,seconds):
        with self.lock:self.until=max(self.until,time.monotonic()+seconds)
    def before_request(self):
        while True:
            check_cancel(self)
            with self.lock:delay=self.until-time.monotonic()
            if delay<=0:return
            if self.wait(delay):raise Cancelled('下载已停止')

class DownloadStats:
    def __init__(self,p,progress):
        self.total=p['bytes'];self.files=p['missing'];self.progress=progress;self.lock=threading.RLock()
        self.start=time.monotonic();self.last=self.start-1;self.samples=deque([(self.start,0)])
        self.network=self.complete=self.done=self.late=0;self.partial={};self.active={};self.details=[]
    def emit(self,name,partial=None,received=0,force=False,key=None):
        with self.lock:
            now=time.monotonic();self.network+=received
            if partial is not None:self.partial[key or name]=partial
            if not force and now-self.last<.2:return
            self.last=now;self.samples.append((now,self.network))
            while len(self.samples)>2 and now-self.samples[1][0]>=3:self.samples.popleft()
            then,count=self.samples[0];elapsed=max(0,now-self.start)
            speed=(self.network-count)/max(.001,now-then);average=self.network/max(.001,elapsed)
            current=min(self.total,self.complete+sum(self.partial.values()));remaining=max(0,self.total-current)
            self.progress('DOWNLOAD '+json.dumps(dict(done=self.done,late=self.late,files=self.files,bytes=current,verified=self.complete,total=self.total,network=self.network,speed=speed,average=average,elapsed=elapsed,eta=remaining/speed if speed>0 else None,name=name,active=len(self.active)),ensure_ascii=False))
    def begin(self,e):
        with self.lock:
            self.active[e['file']]=e['name'];self.emit(e['name'])
    def chunk(self,e,n,b):self.emit(e['name'],n,b,key=e['file'])
    def retry(self,e,message):
        with self.lock:
            self.partial.pop(e['file'],None);self.emit(e['name'],force=True);self.progress(message)
    def finish(self,e,status,planned_missing,error=None):
        with self.lock:
            self.active.pop(e['file'],None);self.partial.pop(e['file'],None)
            if status=='downloaded':self.done+=1;self.complete+=e['size']
            if status=='skipped' and planned_missing:self.late+=1;self.complete+=e['size']
            row=dict(name=e['name'],file=e['file'],size=e['size'],status=status)
            if error is not None:row['error']=error
            self.details.append(row);self.progress('FILE '+json.dumps(row,ensure_ascii=False));self.emit(e['name'])
    def heartbeat(self):
        with self.lock:
            name=next(iter(self.active.values()),'等待任务')
            self.emit(name,force=True)


