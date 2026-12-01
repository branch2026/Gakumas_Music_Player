import unittest, tempfile, hashlib, json
from pathlib import Path
from gakumas_index import build, prepare, cover_name, parse, PREFIX, JACKET

class Tests(unittest.TestCase):
    def setUp(self):
        self.tmp=tempfile.TemporaryDirectory();self.base=Path(self.tmp.name);self.root=self.base/'root';self.root.mkdir();self.cover=self.base/'cover';self.entries=[]
    def tearDown(self):self.tmp.cleanup()
    def entry(self,name,data,local=True):
        e=dict(id=len(self.entries)+1,name=name,size=len(data),md5=hashlib.md5(data).hexdigest(),objectName='test');self.entries.append(e)
        p=self.root/('opaque_'+str(e['id']));
        if local:p.write_bytes(data)
        return p,e
    def index(self):return dict(schemaVersion=1,platform='DMM Windows',applicationId=400,manifestEra=705100,revision=93,resourceList=self.entries,assetBundleList=[])
    def build(self,extract=True):return build(self.root,self.index(),self.cover,extract=extract)
    def test_mp3_preferred_and_cover(self):
        code='all-005-hski_game';p,e=self.entry(PREFIX+code+'.mp3',b'ID3'+b'example');self.entry(PREFIX+code+'.acb',b'@UTFtest');self.entry(PREFIX+code+'.awb',b'AFS2test');self.entry(JACKET+'all-hski-005.png',b'\x89PNG\r\n\x1a\nmock')
        songs,r=self.build();self.assertEqual(len(songs),1);s=songs[0];self.assertEqual(s['Kind'],'MP3');self.assertEqual(s['Audio'],str(p));self.assertTrue(Path(s['Cover']).exists());self.assertEqual(r['counts']['selected_MP3'],1)
        req=self.base/'request.json';req.write_text(json.dumps(s));target=prepare(req,self.base/'prepared');self.assertEqual(target.suffix,'.mp3');self.assertEqual(target.read_bytes(),p.read_bytes())
        p.write_bytes(b'ID3'+b'changed');self.assertRaises(ValueError,prepare,req,self.base/'prepared')
        self.assertIsNone(self.build(False)[0][0]['Cover'])
    def test_pair_fallback(self):
        code='hski-002-hski_game';self.entry(PREFIX+code+'.mp3',b'ID3missing',False);a,_=self.entry(PREFIX+code+'.acb',b'@UTFtest');b,_=self.entry(PREFIX+code+'.awb',b'AFS2test');s=self.build()[0][0];self.assertEqual(s['Kind'],'ACB');req=self.base/'req.json';req.write_text(json.dumps(s));p=prepare(req,self.base/'prep');self.assertEqual(p.read_bytes(),a.read_bytes());self.assertEqual(p.with_suffix('.awb').read_bytes(),b.read_bytes());a.unlink();self.assertEqual(self.build()[0][0]['Kind'],'AWB');b.unlink();self.assertEqual(self.build()[0],[])
    def test_reject_wrong_content_and_unknown(self):
        p,e=self.entry(PREFIX+'all-001-hski_game.mp3',b'ID3aaaa');p.write_bytes(b'ID3bbbb');self.entry(PREFIX+'all-002-hski_game.mp3',b'notmp3');s,r=self.build();self.assertFalse(s);self.assertEqual(r['counts']['MP3_no_md5_match'],1);self.assertEqual(r['counts']['MP3_unsupported_payload'],1);self.assertEqual(r['details'][0]['audio']['MP3']['same_size_count'],1)
    def test_cover_names(self):
        self.assertEqual(cover_name('all-005-hski_game'),JACKET+'all-hski-005.png');self.assertEqual(cover_name('hski-002-hski_game-inst'),JACKET+'char-hski-002.png');self.assertEqual(cover_name('unit-003-kcnashro_game'),JACKET+'unit-kcnashro-003.png');self.assertEqual(cover_name('all-014-all_game-inst'),JACKET+'all-014-inst.png');self.assertEqual(cover_name('bgm_adv_daily-001'),JACKET+'bgm-01.png')
    def test_shared_cover_fallback(self):
        for artist in ('amao','fktn','hume','ssmk'):
            self.entry(PREFIX+'all-016-'+artist+'_game.mp3',b'ID3'+artist.encode())
        self.entry(JACKET+'all-016-inst.png',b'\x89PNG\r\n\x1a\ninst')
        common,_=self.entry(JACKET+'all-cmmn-016-before.png',b'\x89PNG\r\n\x1a\ncommon')
        self.entry(JACKET+'all-hrnm-016.png',b'\x89PNG\r\n\x1a\nother')
        songs,r=self.build();self.assertEqual(len(songs),4);self.assertEqual(r['counts']['cover_common_before'],4)
        self.assertTrue(all(Path(s['Cover']).read_bytes()==common.read_bytes() for s in songs))
        common.unlink();songs,r=self.build();self.assertEqual(r['counts']['cover_shared_instrumental'],4)
        self.assertTrue(all(Path(s['Cover']).read_bytes().endswith(b'inst') for s in songs))
    def test_exact_precedence_no_wrong_performer(self):
        self.entry(PREFIX+'all-016-amao_game.mp3',b'ID3amao')
        exact,_=self.entry(JACKET+'all-amao-016.png',b'\x89PNG\r\n\x1a\nexact')
        common,_=self.entry(JACKET+'all-cmmn-016-before.png',b'\x89PNG\r\n\x1a\ncommon')
        self.entry(JACKET+'all-hrnm-016.png',b'\x89PNG\r\n\x1a\nwrong')
        songs,r=self.build();self.assertEqual(r['counts']['cover_exact'],1)
        self.assertEqual(Path(songs[0]['Cover']).read_bytes(),exact.read_bytes())
        exact.unlink();common.unlink();songs,r=self.build();self.assertIsNone(songs[0]['Cover'])
    def test_bgm_common_cover(self):
        from unittest.mock import patch
        from gakumas_index import checked_copy
        for code in ('bgm_adv_daily-001','bgm_produce_lesson-01','bgm_general_tower-01','bgm_contest-01'):
            self.entry(PREFIX+code+'.mp3',b'ID3'+code.encode())
        png,_=self.entry(JACKET+'bgm-01.png',b'\x89PNG\r\n\x1a\ncommon')
        with patch('gakumas_index.checked_copy', wraps=checked_copy) as copy:
            songs,r=self.build()
            self.assertEqual(copy.call_count,1)
        self.assertEqual(len(songs),4);self.assertEqual(r['counts']['cover_bgm_common'],4)
        self.assertEqual(len({s['Cover'] for s in songs}),1)
        self.assertTrue(all(Path(s['Cover']).read_bytes()==png.read_bytes() for s in songs))
        self.assertTrue(all(d['cover']['association']=='bgm_common' for d in r['details']))
        self.assertTrue(all(s['Cover'] is None for s in self.build(False)[0]))
    def test_bgm_missing_or_wrong_cover(self):
        self.entry(PREFIX+'bgm_adv_daily-001.mp3',b'ID3bgm')
        self.entry(JACKET+'all-hski-001.png',b'\x89PNG\r\n\x1a\nother')
        self.assertIsNone(self.build()[0][0]['Cover'])
        p,_=self.entry(JACKET+'bgm-01.png',b'\x89PNG\r\n\x1a\ncommon')
        p.write_bytes(b'\x89PNG\r\n\x1a\nwrong!')
        self.assertIsNone(self.build()[0][0]['Cover'])
    def test_bad_schema(self):
        with self.assertRaises(ValueError):parse({'schema':1,'entries':[]})
    def test_empty(self):
        s,r=self.build();self.assertEqual(s,[]);self.assertEqual(r['counts']['local_candidates'],0)
if __name__=='__main__':unittest.main()
