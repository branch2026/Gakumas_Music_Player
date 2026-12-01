using SCSPMusicPlayer;
using System.Text.Json;
var fixture=args.Length>0?Path.GetFullPath(args[0]):throw new ArgumentException("Library fixture folder required");
void Check(bool condition,string title){if(!condition)throw new Exception("FAIL: "+title);Console.WriteLine("PASS: "+title);}
var r=Library.Scan(fixture,CancellationToken.None);
Check(r.Songs.Count==3,"3 manifest songs, no duplicates");
Check(r.Songs.All(s=>s.Evidence=="清单指定"&&File.Exists(s.Audio)&&File.Exists(s.Cover)),"manifest and jackets");
Check(r.Scan.Hits.Count(h=>h.Kind=="WAV")==3,"WAV signatures");
Check(r.Images==3,"image signatures");
Check(Library.Key("jacket_demo_01.png")==Library.Key("music_demo_01.wav"),"exact normalized match");
var testRoot=Path.GetFullPath(Path.Combine(fixture,"..","..",".."));
var tmp=Path.Combine(testRoot,"cache","temp","selftest-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(tmp);
try {File.Copy(r.Songs[0].Audio,Path.Combine(tmp,"music_test.wav"));File.Copy(r.Songs[0].Cover!,Path.Combine(tmp,"jacket_test.png"));File.WriteAllBytes(Path.Combine(tmp,"unknown_bank"),"AFS2"u8.ToArray());var t=Library.Scan(tmp,CancellationToken.None);Check(t.Songs.Count==2,"native signature candidate");Check(t.Songs.Any(s=>s.Id=="test"&&s.Cover!=null),"cover association");Check(t.Songs.Any(s=>s.Kind=="AWB / AFS2"&&s.Evidence=="未分类音频"),"unclassified bank not confirmed song");}finally{Directory.Delete(tmp,true);}

var limited=Library.Scan(fixture,CancellationToken.None,null,2);
Check(limited.Scan.Files==2&&limited.Scan.IsPartial,"bounded quick diagnostic");
using(var cancelled=new CancellationTokenSource()){cancelled.Cancel();try{Library.Scan(fixture,cancelled.Token);throw new Exception("FAIL: cancellation");}catch(OperationCanceledException){Console.WriteLine("PASS: cancellation");}}

// Scroll geometry: no Windows UI dependency.
var g=SongGridLayout.Create(1080,425,192);
Check(g.Columns==6&&g.Rows==32&&g.MaxOffset>0,"192-song grid geometry");
Check(g.Visible(0,0,425).First==0,"top row visible");
Check(g.Visible(g.MaxOffset,0,425).End==192,"last song reachable");
Check(g.Hit(13,13,0)==0&&g.Hit(185,13,0)==1&&g.Hit(10,13,0)==-1,"click hit and gap");
Check(g.Hit(13,13,193)==6,"scrolled hit test");
Check(g.OffsetFor(191,0)==g.MaxOffset-13,"reveal final tile");
var small=SongGridLayout.Create(820,425,192);
Check(small.Columns==4&&small.Visible(small.MaxOffset,0,425).End==192,"resize and last row");
Check(SongGridLayout.Create(1000,425,0).MaxOffset==0,"empty grid");

// Smooth wheel math: these run without Windows UI dependencies.
Check(SmoothScroll.WheelDistance(120,3,800)==144,"normal wheel distance");
Check(SmoothScroll.WheelDistance(30,3,800)==36,"high-resolution wheel fraction");
Check(SmoothScroll.WheelDistance(-120,-1,800)==-800,"page wheel setting");
Check(SmoothScroll.WheelDistance(120,0,800)==0,"disabled wheel setting");
Check(SmoothScroll.WheelTarget(500,700,144,1000)==356,"immediate reversal");
Check(SmoothScroll.WheelTarget(100,200,-144,1000)==344,"accumulate same direction");
Check(SmoothScroll.WheelTarget(0,0,144,1000)==0&&SmoothScroll.WheelTarget(900,950,-144,1000)==1000,"clamped wheel target");
foreach(var (start,end) in new[]{(0.0,144.0),(500.0,0.0),(10.0,10000.0)}) {
    double pos=start;
    for(int i=0;i<120;i++) {double next=SmoothScroll.Advance(pos,end,15);if(next<Math.Min(pos,end)||next>Math.Max(pos,end))throw new Exception("FAIL: smooth overshoot");pos=next;}
    Check(pos==end,"smooth scroll settles without overshoot");
}

// Completion policy: no byte-length comparison, natural end and seek-to-end share the decision path.
Check(PlaybackEndPolicy.Decide(true,true,1,false,true)==EndAction.Repeat,"natural EOF repeat");
Check(PlaybackEndPolicy.Decide(true,true,1,false,false)==EndAction.Finished,"natural EOF without repeat");
Check(PlaybackEndPolicy.Decide(true,true,0,true,true)==EndAction.Repeat,"seek-to-end repeat");
Check(PlaybackEndPolicy.Decide(true,true,0,true,false)==EndAction.Finished,"seek-to-end without repeat");
Check(PlaybackEndPolicy.Decide(false,true,1,false,true)==EndAction.None,"disarmed stop never repeats");
Check(PlaybackEndPolicy.Decide(true,false,1,false,true)==EndAction.None,"paused or playing not repeated");
Check(PlaybackEndPolicy.Decide(true,true,0,false,true)==EndAction.None,"wait for completion notification");
Check(PlaybackEndPolicy.Decide(true,true,2,false,true)==EndAction.Failed,"decoder error never repeats");
var settings=new PlayerSettings{IndexPath="test.json",ExtraRoot="resources",Decoder="vgmstream-cli.exe",Volume=42,Repeat=true};
var restored=JsonSerializer.Deserialize<PlayerSettings>(JsonSerializer.Serialize(settings));
Check(restored!=null&&restored.IndexPath==settings.IndexPath&&restored.ExtraRoot==settings.ExtraRoot&&restored.Decoder==settings.Decoder&&restored.Volume==42&&restored.Repeat,"settings JSON round trip");

// Classification follows native Gakumas music names; legacy/test fixture entries remain visible in All.
Song GakSong(string id,string ext)=>new(id,id,"test."+ext,null,ext.ToUpperInvariant(),"test",Native:JsonSerializer.SerializeToElement(new { name="sud_music_general_"+id+"."+ext }));
var vocal=GakSong("all-001-hski_game","mp3");var inst=GakSong("all-001-all_game-inst","awb");var bgm=GakSong("bgm_adv_daily-001","acb");
Check(Library.MusicCategory(vocal)==1&&Library.MusicCategory(inst)==2&&Library.MusicCategory(bgm)==3,"three Gakumas categories including CRI");
Check(Library.Matches(vocal,"HSKI",1)&&!Library.Matches(vocal,"HSKI",2)&&!Library.Matches(vocal,"not-found",1),"category and search intersect");
Check(Library.Matches(r.Songs[0],"",0)&&!Library.Matches(r.Songs[0],"",1),"legacy/test fixture all-only");
Check(Library.MusicCategory(vocal with {Id="wrong"})==0,"inconsistent native id not classified");

// Portable path and settings disk tests. No real user settings are accessed.
var portableTest=Path.Combine(testRoot,"cache","temp","portable-test-"+Guid.NewGuid().ToString("N"));
var oldCwd=Environment.CurrentDirectory;
try {
    var package=Path.Combine(portableTest,"package 中文");
    var app=Path.Combine(package,"app"); Directory.CreateDirectory(app);
    File.WriteAllText(Path.Combine(package,"Start.bat"),"");
    File.WriteAllText(Path.Combine(package,"Build_and_Start.bat"),"");
    Check(PortablePaths.ResolveRoot(app+Path.DirectorySeparatorChar)==package,"source package root from app");
    var standalone=Path.Combine(portableTest,"standalone","app");Directory.CreateDirectory(standalone);
    Check(PortablePaths.ResolveRoot(standalone)==standalone,"standalone app does not use parent");
    Environment.CurrentDirectory=standalone;
    Check(PortablePaths.ResolveRoot(app)==package,"root independent of working directory");
    var settingsFile=PortablePaths.SettingsFileFor(package);
    Check(settingsFile==Path.Combine(package,"config","settings.json"),"portable settings path");
    Check(PlayerSettings.Load(settingsFile).Volume==70,"missing portable config defaults");
    settings.Save(settingsFile);
    var disk=PlayerSettings.Load(settingsFile);
    Check(disk.IndexPath==settings.IndexPath&&disk.ExtraRoot==settings.ExtraRoot&&disk.Decoder==settings.Decoder&&disk.Volume==42&&disk.Repeat,"portable disk settings round trip");
    settings.Volume=33;settings.Save(settingsFile);
    Check(PlayerSettings.Load(settingsFile).Volume==33&&!Directory.EnumerateFiles(Path.GetDirectoryName(settingsFile)!,"*.tmp").Any(),"atomic replacement without temp residue");
    File.WriteAllText(settingsFile,"invalid json");
    Check(PlayerSettings.Load(settingsFile).Volume==70,"corrupt settings default");
    Check(!File.Exists(PortablePaths.SettingsFileFor(standalone)),"standalone settings isolated");
} finally {Environment.CurrentDirectory=oldCwd;Directory.Delete(portableTest,true);}
