import unittest,tempfile,hashlib,io,json
from pathlib import Path
from urllib.error import HTTPError
from gakumas_download import select,plan,run_download,fetch,URL,StopDownload,CATEGORIES,safe_target
from gakumas_index import build,PREFIX,JACKET

class Response(io.BytesIO):
    def getcode(self):return 200
class Fake:
    def __init__(self,data=None,code=None):self.data=data;self.code=code;self.calls=0
    def open(self,req,timeout):
        self.calls+=1
        if self.code:raise HTTPError(req.full_url,self.code,'mock',{},None)
        return Response(self.data)
class Tests(unittest.TestCase):
    def setUp(self):
        self.tmp=tempfile.TemporaryDirectory();self.base=Path(self.tmp.name);self.root=self.base/'local';self.root.mkdir();self.dest=self.base/'downloads';self.index=dict(schemaVersion=1,platform='DMM Windows',applicationId=400,manifestEra=705100,revision=93,urlFormat=URL,resourceList=[],assetBundleList=[])
    def tearDown(self):self.tmp.cleanup()
    def add(self,name,data,bundle=False):
        l=self.index['assetBundleList' if bundle else 'resourceList'];e=dict(id=len(l)+1,name=name,size=len(data),md5=hashlib.md5(data).hexdigest(),objectName='abc123',state='ADD',generation='0');l.append(e);return e
    def test_select_all(self):
        for code in ('all-001-hski_game','all-001-all_game-inst','bgm_adv_001'):
            for ext in ('mp3','acb','awb'):self.add(PREFIX+code+'.'+ext,(code+ext).encode())
        self.add(JACKET+'all-hski-001.png',b'png');self.add(JACKET+'all-hski-001',b'bundle',True)
        s=select(self.index,CATEGORIES);self.assertEqual(len(s),11);self.assertEqual(len(select(self.index,['vocal'])),1);self.assertEqual(len(select(self.index,['cri'])),6)
    def test_skip_existing_and_wrong_hash(self):
        e=self.add(PREFIX+'all-001-hski_game.mp3',b'ID3test');(self.root/'hashfile').write_bytes(b'ID3test');s,p,_=plan(self.index,['vocal'],self.root,self.dest);self.assertEqual(s['skipped'],1);self.assertFalse(p)
        (self.root/'hashfile').write_bytes(b'ID3oops');s,p,_=plan(self.index,['vocal'],self.root,self.dest);self.assertEqual(s['pending'],1)
    def test_fetch_integrity(self):
        data=b'ID3test';e=self.add(PREFIX+'all-001-hski_game.mp3',data);path=self.dest/'file.mp3';self.assertEqual(fetch(e,path,lambda *x:None,Fake(data)),'downloaded');self.assertEqual(path.read_bytes(),data);self.assertEqual(fetch(e,path,lambda *x:None,Fake(data)),'skipped');path.unlink()
        with self.assertRaises(ValueError):fetch(e,path,lambda *x:None,Fake(b'ID3oops'))
        self.assertFalse(path.exists());self.assertFalse(list(self.dest.glob('*.part')))
    def test_http_stop(self):
        e=self.add(PREFIX+'all-001-hski_game.mp3',b'ID3test');f=Fake(code=403)
        with self.assertRaises(StopDownload):fetch(e,self.dest/'file',lambda *x:None,f)
        self.assertEqual(f.calls,1)
    def test_end_to_end_and_merge(self):
        a=b'ID3local';b=b'ID3download';self.add(PREFIX+'all-001-hski_game.mp3',a);self.add(PREFIX+'all-002-hski_game.mp3',b);(self.root/'a').write_bytes(a)
        def fetcher(e,path,progress):return fetch(e,path,progress,Fake(b))
        report=self.base/'report.json';r=run_download(self.index,['vocal'],self.root,self.dest,report,fetcher=fetcher);self.assertEqual((r['skipped'],r['downloaded'],r['failed']),(1,1,0));self.assertEqual(json.loads(report.read_text())['unattempted'],0)
        songs,_=build(self.root,self.index,self.base/'covers',extra_roots=[self.dest]);self.assertEqual(len(songs),2)
        r=run_download(self.index,['vocal'],self.root,self.dest,report,fetcher=fetcher);self.assertEqual((r['skipped'],r['downloaded']),(2,0))
    def test_validation(self):
        self.add(PREFIX+'all-001-hski_game.mp3',b'ID3test');self.index['urlFormat']='https://invalid.example/{o}'
        with self.assertRaises(ValueError):select(self.index,['vocal'])
        self.index['urlFormat']=URL
        with self.assertRaises(ValueError):plan(self.index,['vocal'],self.root,self.root/'nested')
        with self.assertRaises(ValueError):plan(self.index,['vocal'],None,self.base/'octo'/'v1'/'400')
        with self.assertRaises(ValueError):safe_target(self.dest.resolve(),Path('../escape'))
if __name__=='__main__':unittest.main()
