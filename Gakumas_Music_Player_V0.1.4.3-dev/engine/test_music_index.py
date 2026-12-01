import unittest, tempfile, json, io
from pathlib import Path
from music_index import build, prepare, cover_keys
import scsp_download as core
class IndexTests(unittest.TestCase):
    def test_pipeline(self):
        with tempfile.TemporaryDirectory() as d:
            root=Path(d); (root/'D').mkdir(); cache=root/'cache'
            def entry(name,content,typ,rt=0):
                e=dict(id='root/'+name,name=name,type=typ,size=len(content),checksum=123,seed=0,label_crc=core.crc64(name.encode()),resource_type=rt,contents=[])
                key=core.real_name(e);e['file']=key;p=root/'D'/key[:2]/key;p.parent.mkdir(exist_ok=True);p.write_bytes(content);return e
            b=io.BytesIO(b"mock cover bytes")
            acb=entry('002_demo.acb',b'@UTFexample','acb');awb=entry('002_demo.awb',b'AFS2example','awb');cover=entry('music_jacket_2.png',b'1234'+b.getvalue(),'png',1);voice=entry('002_demo_01idol.acb',b'voice','acb');missing=entry('003_demo.acb',b'missing','acb');(root/'D'/missing['file'][:2]/missing['file']).unlink()
            idx=dict(schema=1,game_version='test',resource_version='test',entries=[acb,awb,cover,voice,missing]);names=dict(game_version='test',resource_version='test',songs={'002_demo':{'id':2,'title':'テスト曲'}})
            songs,r=build(root,idx,names,cache);self.assertEqual(len(songs),1);self.assertEqual(songs[0]['Title'],'テスト曲');self.assertIsNone(songs[0]['Cover']);self.assertEqual(r['details'][0]['cover_native'],cover);self.assertTrue(Path(r['details'][0]['cover_path']).is_file());self.assertEqual(r['counts']['missing_or_size_mismatch'],1)
            
            original=songs[0].copy(); songs,r=build(root,idx,names,cache);self.assertEqual(r['counts']['cover_located'],1);self.assertEqual(songs[0],original)
            songs,r=build(root,idx,names,cache,extract_covers=False);self.assertIsNone(songs[0]['Cover']);self.assertEqual(r['counts']['cover_located'],1);self.assertEqual({k:v for k,v in songs[0].items() if k!='Cover'},{k:v for k,v in original.items() if k!='Cover'})
            req=root/'request.json';req.write_text(json.dumps(songs[0]));target=prepare(req,root/'prepared');self.assertEqual(target.read_bytes(),b'@UTFexample');self.assertEqual(target.with_suffix('.awb').read_bytes(),b'AFS2example')
            names['game_version']='wrong';songs,r=build(root,idx,names,cache);self.assertEqual(songs[0]['Title'],'002_demo');self.assertTrue(r['issues'])
            (root/'D'/awb['file'][:2]/awb['file']).unlink();songs,r=build(root,idx,names,cache);self.assertEqual(songs,[]);self.assertEqual(r['counts']['missing_awb'],1)
    def test_real_jacket_names(self):
        for i in (1, 5, 51, 100, 192, 250):
            self.assertEqual(list(cover_keys({'type':'png','name':f'music_jacket_{i}.png'})),[(i,f'music_jacket_{i}.png')])
        for name in ('music_jacket_shinyrunway.png','music_jacket_001.png','other_jacket_1.png','music_jacket_1_thumb.png'):
            self.assertEqual(list(cover_keys({'type':'png','name':name})),[])
    def test_reject_wrong_hash(self):
        with tempfile.TemporaryDirectory() as d:
            root=Path(d);(root/'D').mkdir();e=dict(id='root/001_x.acb',name='001_x.acb',type='acb',size=2,checksum=0,seed=0,label_crc=0,resource_type=0,file='A'*26)
            with self.assertRaises(ValueError):build(root,dict(schema=1,game_version='x',resource_version='x',entries=[e]),None,root/'cache')
if __name__=='__main__':unittest.main()
