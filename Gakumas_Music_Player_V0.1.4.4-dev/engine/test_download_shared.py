"""Loopback-only tests of SCSP-derived transport and Gakumas adapter. No game CDN."""
import contextlib, hashlib, http.client, http.server, io, json, tempfile, threading, time, unittest
from pathlib import Path
from unittest.mock import patch
from urllib.error import HTTPError
from download_transport import DirectTransport, ProxyTransport, create_transport
from download_tasks import FileCancellation, TaskControl, Cancelled, DownloadStats
import gakumas_download as g
from gakumas_index import PREFIX

PAYLOAD=b'ID3'+bytes(range(256))*1024

class Server(http.server.ThreadingHTTPServer):
    daemon_threads=True
    def __init__(self):
        self.lock=threading.Lock();self.connections=0;self.active=0;self.peak=0;self.requests=[];self.codes={};self.delay=.04
        super().__init__(('127.0.0.1',0),Handler)
    def handle_error(self,request,client_address):
        import sys
        if isinstance(sys.exc_info()[1],(ConnectionResetError,BrokenPipeError)):return
        super().handle_error(request,client_address)
    def get_request(self):
        sock,addr=super().get_request()
        with self.lock:self.connections+=1
        return sock,addr
class Handler(http.server.BaseHTTPRequestHandler):
    protocol_version='HTTP/1.1'
    def log_message(self,*args):pass
    def do_GET(self):
        s=self.server
        with s.lock:
            s.requests.append(self.path);s.active+=1;s.peak=max(s.peak,s.active)
            codes=s.codes.get(self.path,[]);code=codes.pop(0) if codes else 200
        try:
            time.sleep(s.delay)
            data=PAYLOAD+ self.path.encode() if code==200 else b''
            self.send_response(code);self.send_header('Content-Length',str(len(data)))
            if code==302:self.send_header('Location','https://example.invalid/')
            self.end_headers();self.wfile.write(data);self.wfile.flush()
        except (BrokenPipeError,ConnectionResetError):pass
        finally:
            with s.lock:s.active-=1

@contextlib.contextmanager
def fixture():
    s=Server();thread=threading.Thread(target=s.serve_forever,daemon=True);thread.start()
    try:yield s
    finally:s.shutdown();s.server_close();thread.join()

def factory(server):
    return lambda base:DirectTransport(base,connection_factory=lambda host,port,timeout:http.client.HTTPConnection('127.0.0.1',server.server_port,timeout=timeout))

def index(count):
    d=dict(schemaVersion=1,platform='DMM Windows',applicationId=400,manifestEra=705100,revision=93,urlFormat=g.URL,resourceList=[],assetBundleList=[])
    for i in range(count):
        key=f'item{i}';data=PAYLOAD+('/'+key).encode();d['resourceList'].append(dict(id=i+1,name=PREFIX+f'all-{i+1:03}-hski_game.mp3',size=len(data),md5=hashlib.md5(data).hexdigest(),objectName=key,state='ADD',generation='0'))
    return d

class Tests(unittest.TestCase):
    def setUp(self):self.tmp=tempfile.TemporaryDirectory();self.base=Path(self.tmp.name);self.report=self.base/'report.json';self.dest=self.base/'out'
    def tearDown(self):self.tmp.cleanup()
    def run_case(self,s,workers=4,count=8,**kw):
        lines=[]
        with patch.object(g,'create_transport',factory(s)):
            r=g.run_download(index(count),['vocal'],None,self.dest,self.report,lines.append,workers=workers,**kw)
        return r,[json.loads(x[9:]) for x in lines if x.startswith('DOWNLOAD ')]
    def test_proxy_auto_selection(self):
        with patch('urllib.request.getproxies',return_value={'https':'http://127.0.0.1:8888'}):
            t=create_transport(g.URL.split('{o}')[0]);self.assertIsInstance(t,ProxyTransport);t.close()
        with patch('urllib.request.getproxies',return_value={}):
            t=create_transport(g.URL.split('{o}')[0]);self.assertIsInstance(t,DirectTransport);t.close()
    def test_origin_guard(self):
        t=DirectTransport(g.URL.split('{o}')[0]);
        for url in ('http://object.asset.game-gakuen-idolmaster.jp/x','https://example.invalid/x','https://object.asset.game-gakuen-idolmaster.jp/x?q=1'):
            with self.assertRaises(ValueError):t.open(url)
    def test_four_workers_and_reuse(self):
        with fixture() as s:
            r,stats=self.run_case(s);self.assertEqual((r['downloaded'],r['failed'],r['unattempted']),(8,0,0));self.assertEqual(s.peak,4);self.assertEqual(s.connections,4);self.assertEqual(stats[-1]['verified'],r['task_bytes']);self.assertEqual(stats[-1]['network'],r['task_bytes']);self.assertGreater(stats[-1]['average'],0)
        self.assertFalse(list(self.dest.rglob('*.part')));self.assertEqual(json.loads(self.report.read_text())['downloaded'],8)
    def test_serial_reuse(self):
        with fixture() as s:
            r,_=self.run_case(s,workers=1,count=4);self.assertEqual(r['downloaded'],4);self.assertEqual((s.connections,s.peak),(1,1))
    def test_two_workers(self):
        with fixture() as s:
            r,_=self.run_case(s,workers=2,count=6);self.assertEqual(r['downloaded'],6);self.assertEqual((s.connections,s.peak),(2,2))
    def test_test_one(self):
        with fixture() as s:
            r,stats=self.run_case(s,workers=4,max_files=1);self.assertEqual((r['downloaded'],r['unattempted'],r['workers']),(1,7,1));self.assertEqual(stats[-1]['files'],1);self.assertEqual(len(s.requests),1)
    def test_reject_three_workers(self):
        with self.assertRaises(ValueError):g.run_download(index(1),['vocal'],None,self.dest,self.report,workers=3)
    def test_retry_and_report(self):
        with fixture() as s:
            s.codes['/item0']=[503];r,stats=self.run_case(s,workers=1,count=1);self.assertEqual(r['downloaded'],1);self.assertEqual(s.requests,['/item0','/item0']);self.assertEqual(stats[-1]['network'],r['task_bytes'])
    def test_limits_no_retry(self):
        for code in (401,403,429,302):
            with self.subTest(code=code),fixture() as s:
                s.codes['/item0']=[code];r,_=self.run_case(s,workers=1,count=3);self.assertEqual((r['failed'],r['unattempted']),(1,2));self.assertEqual(s.requests,['/item0']);self.assertFalse(list(self.dest.rglob('*.part')))
    def test_md5_no_publish(self):
        with fixture() as s:
            d=index(1);d['resourceList'][0]['md5']='0'*32
            with patch.object(g,'create_transport',factory(s)):r=g.run_download(d,['vocal'],None,self.dest,self.report,workers=1)
            self.assertEqual(r['failed'],1);self.assertFalse(list(self.dest.rglob('*.mp3')));self.assertFalse(list(self.dest.rglob('*.part')))
    def test_cancel_in_read(self):
        with fixture() as s:
            s.delay=.2;event=threading.Event();timer=threading.Timer(.1,event.set);timer.start()
            try:r,_=self.run_case(s,workers=1,count=3,cancel=event)
            finally:timer.cancel()
            self.assertEqual(r['downloaded'],0);self.assertEqual(r['cancelled'],1);self.assertEqual(len(s.requests),1);self.assertFalse(list(self.dest.rglob('*.part')))
    def test_verified_skip(self):
        with fixture() as s:
            r,_=self.run_case(s,count=3);requests=len(s.requests);r,_=self.run_case(s,count=3);self.assertEqual(r['skipped'],3);self.assertEqual(r['downloaded'],0);self.assertEqual(len(s.requests),requests)
    def test_existing_conflict_no_overwrite(self):
        d=index(1);e,_,rel=g.select(d,['vocal'])[0];path=self.dest/rel;path.parent.mkdir(parents=True);path.write_bytes(b'wrong')
        with fixture() as s:r,_=self.run_case(s,count=1);self.assertEqual(r['failed'],1);self.assertEqual(path.read_bytes(),b'wrong');self.assertEqual(s.requests,[])
    def test_file_cancel_marker(self):
        p=self.base/'cancel';c=FileCancellation(str(p));self.assertFalse(c.is_set());p.touch();self.assertTrue(c.is_set());self.assertTrue(c.wait(1))
if __name__=='__main__':unittest.main()
