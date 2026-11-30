using System.Text.Json;
using NAudio.Wave;
namespace SCSPMusicPlayer;
public sealed class MainForm:Form {
    readonly TextBox root=new(){Width=450}, search=new(){Width=220};
    readonly ComboBox category=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=185};
    readonly CheckBox extractCovers=new(){Text="提取封面",AutoSize=true,Checked=true};
    readonly CheckBox repeat=new(){Text="单曲循环",AutoSize=true,Checked=false,Margin=new Padding(4,8,4,0)};
    readonly SongGrid grid=new(){Dock=DockStyle.Fill};
    readonly Label status=new(){AutoSize=true,Text="尚未扫描"}, countLabel=new(){AutoSize=true}, now=new(){AutoSize=true,Text="未选择歌曲"}, time=new(){AutoSize=true,Text="00:00 / 00:00"};
    readonly PictureBox currentCover=new(){Width=66,Height=66,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.Gainsboro};
    readonly TrackBar seek=new(){Minimum=0,Maximum=1000,TickStyle=TickStyle.None,Dock=DockStyle.Top,Height=30};
    readonly TrackBar volume=new(){Minimum=0,Maximum=100,Value=70,TickStyle=TickStyle.None,Width=115};
    readonly Audio audio=new(); readonly System.Windows.Forms.Timer timer=new(){Interval=250};
    readonly CancellationTokenSource lifetime=new(); CancellationTokenSource? scanCancellation;
    readonly Button cancelScan=new(){Text="取消索引",AutoSize=true,Height=30,Enabled=false};
    readonly ProgressBar scanBar=new(){Width=120,Height=15,Style=ProgressBarStyle.Marquee,MarqueeAnimationSpeed=0,Visible=false}; readonly string cache=Path.Combine(Path.GetTempPath(),"GakumasMusicPlayer",Guid.NewGuid().ToString("N"));
    List<Song> songs=new(), filtered=new(); LibraryResult? report; string? indexReport; Song? selected; string? prepared; string decoder=""; string lastIndex="", extraRoot=""; bool busy,dragging,closing; readonly List<Control> actions=new();
    public MainForm(){
        Text="Gakumas Music Player | V0.1.4.2-dev · 定向下载路径修正版"; Width=1120;Height=800;MinimumSize=new Size(820,560);StartPosition=FormStartPosition.CenterScreen; Font=new Font("Microsoft YaHei UI",9);
        root.Text=string.Empty;
        var localDecoder=Path.Combine(AppContext.BaseDirectory,"tools","vgmstream-cli.exe"); if(File.Exists(localDecoder))decoder=localDecoder;
        var saved=PlayerSettings.Load();lastIndex=saved.IndexPath??"";extraRoot=saved.ExtraRoot??"";
        if(File.Exists(saved.Decoder))decoder=saved.Decoder;
        volume.Value=Math.Clamp(saved.Volume,0,100);repeat.Checked=saved.Repeat;
        var top=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Padding=new Padding(8),WrapContents=true,AutoScroll=false};
        top.Controls.AddRange(new Control[]{new Label{Text="资源目录",AutoSize=true,Margin=new Padding(0,8,5,0)},root,Button("浏览…",ChooseRoot),Button("导入资源索引",ImportIndex),cancelScan,scanBar,extractCovers,Button("导入歌曲清单",ImportManifest),Button("解码器…",ChooseDecoder),Button("索引报告",SaveReport),Button("保存歌曲清单",SaveManifest),Button("定向下载…",OpenDownload),Button("独立资源目录…",ChooseExtra)});
        var filter=new FlowLayoutPanel{Dock=DockStyle.Top,Height=40,Padding=new Padding(8,3,8,0),WrapContents=false};
        category.Items.AddRange(new object[]{"全部音乐 / All","偶像演唱 / Music","伴奏 / Instrumental","背景音乐 / BGM"});category.SelectedIndex=0;
        filter.Controls.AddRange(new Control[]{new Label{Text="搜索 / ID",AutoSize=true,Margin=new Padding(0,7,5,0)},search,new Label{Text="分类",AutoSize=true,Margin=new Padding(8,7,5,0)},category,countLabel});
        var bottom=new Panel{Dock=DockStyle.Bottom,Height=151,Padding=new Padding(10)};
        var controls=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true,AutoScroll=true};
        controls.Controls.AddRange(new Control[]{currentCover,now,Button("播放 / 继续",Play),Button("暂停",Pause),repeat,time,new Label{Text="音量",AutoSize=true,Margin=new Padding(6,9,0,0)},volume,Button("导出 WAV",ExportOne),Button("批量导出",ExportAll)});
        bottom.Controls.Add(controls);bottom.Controls.Add(seek);
        var footer=new Panel{Dock=DockStyle.Bottom,Height=27,Padding=new Padding(8,4,0,0)};footer.Controls.Add(status);
        Controls.Add(grid);Controls.Add(bottom);Controls.Add(footer);Controls.Add(filter);Controls.Add(top);
        grid.SongSelected+=s=>{if(!busy)SelectSong(s);};
        grid.SongClicked+=HandleSongClick;
        grid.SongActivated+=s=>{if(!busy){SelectSong(s);Play();}};
        search.TextChanged+=(_,_)=>Filter();category.SelectedIndexChanged+=(_,_)=>Filter();volume.ValueChanged+=(_,_)=>audio.Volume(volume.Value/100f);
        seek.MouseDown+=(_,e)=>{if(e.Button==MouseButtons.Left)dragging=true;};
        seek.MouseUp+=(_,e)=>{if(e.Button==MouseButtons.Left&&dragging){dragging=false;SeekToSlider();}};
        seek.Scroll+=(_,_)=>{if(!dragging&&!seek.Capture)SeekToSlider();};
        seek.ValueChanged+=(_,_)=>{if(dragging){var d=audio.Duration;time.Text=$"{Format(TimeSpan.FromTicks((long)(d.Ticks*seek.Value/1000.0)))} / {Format(d)}";}};
        timer.Tick+=(_,_)=>{
            if(dragging||closing)return;
            try{
                // Consume completion on the UI thread, irrespective of MP3 byte-position rounding.
                var result=audio.PollEnd(repeat.Checked);
                if(selected!=null&&!busy){
                    if(result==EndAction.Repeat)status.Text="单曲循环："+selected.Title;
                    else if(result==EndAction.Finished)status.Text="播放结束："+selected.Title;
                    else if(result==EndAction.Failed)status.Text="播放失败："+(audio.LastError?.Message??selected.Title);
                }
                var d=audio.Duration;var p=audio.Position;time.Text=$"{Format(p)} / {Format(d)}";
                seek.Value=d.TotalSeconds>0?Math.Clamp((int)(1000*p.TotalSeconds/d.TotalSeconds),0,1000):0;
            }catch(Exception ex){if(!audio.Loaded)prepared=null;status.Text="播放处理失败："+ex.Message;}
        };timer.Start();
        cancelScan.Click+=(_,_)=>{scanCancellation?.Cancel();cancelScan.Enabled=false;status.Text="正在取消索引…";};
        Shown+=(_,_)=>{status.Text=Directory.Exists(extraRoot)?"已恢复独立资源目录；请导入资源索引 JSON。":"请先设置资源目录，再导入资源索引 JSON。";};
        FormClosing+=(_,e)=>{if(busy){e.Cancel=true;closing=true;lifetime.Cancel();status.Text="正在取消任务…";return;}timer.Stop();SaveSettings();audio.Dispose();currentCover.Image?.Dispose();lifetime.Dispose();try{Directory.Delete(cache,true);}catch{}};
    }
    void SaveSettings(){try{new PlayerSettings{IndexPath=lastIndex,ExtraRoot=extraRoot,Decoder=decoder,Volume=volume.Value,Repeat=repeat.Checked}.Save();}catch(Exception ex){MessageBox.Show(this,"无法保存设置："+ex.Message,"Gakumas Music Player",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
    void Pause(){audio.Pause();if(selected!=null&&audio.State==PlaybackState.Paused)status.Text="暂停："+selected.Title;}
    void SeekToSlider(){if(!audio.Loaded||busy)return;try{audio.Seek(seek.Value/1000.0);var d=audio.Duration;time.Text=$"{Format(audio.Position)} / {Format(d)}";if(selected!=null){if(audio.State==PlaybackState.Paused)status.Text="暂停："+selected.Title;else if(audio.Ended&&audio.State==PlaybackState.Stopped)status.Text="播放结束："+selected.Title;else if(audio.State==PlaybackState.Stopped)status.Text="已定位："+selected.Title;}}catch(Exception ex){if(!audio.Loaded)prepared=null;Error(ex);}}
    static string Format(TimeSpan t)=>$"{(int)t.TotalMinutes:00}:{t.Seconds:00}";
    Button Button(string label,Action click){var b=new Button{Text=label,AutoSize=true,Height=30};b.Click+=(_,_)=>{if(!busy)try{click();}catch(Exception ex){Error(ex);}};actions.Add(b);return b;}
    void Error(Exception e){status.Text="操作失败："+e.Message.Split('\n')[0];MessageBox.Show(this,e.Message,"Gakumas Music Player",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    async Task Run(Func<Task> f){if(busy)return;busy=true;foreach(var c in actions)c.Enabled=false;grid.Enabled=false;root.Enabled=false;seek.Enabled=false;category.Enabled=false;search.Enabled=false;try{await f();}catch(OperationCanceledException){status.Text="已取消";}catch(Exception e){if(!closing)Error(e);}finally{busy=false;foreach(var c in actions)c.Enabled=true;grid.Enabled=true;root.Enabled=true;seek.Enabled=true;category.Enabled=true;search.Enabled=true;if(closing)Close();}}
    void ChooseRoot(){using var d=new FolderBrowserDialog{Description="选择 Gakumas 本地游戏资源目录"};if(Directory.Exists(root.Text))d.SelectedPath=root.Text;if(d.ShowDialog()==DialogResult.OK)root.Text=d.SelectedPath;}
    async void Scan(int maxFiles=int.MaxValue){
        var path=root.Text.Trim();if(!Directory.Exists(path)){Error(new DirectoryNotFoundException(path));return;}
        await Run(async()=>{
            using var cts=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);scanCancellation=cts;
            cancelScan.Enabled=true;scanBar.Visible=true;scanBar.MarqueeAnimationSpeed=30;
            var clock=System.Diagnostics.Stopwatch.StartNew();
            var progress=new Progress<ScanProgress>(p=>{
                if(scanCancellation!=cts||cts.IsCancellationRequested)return;
                status.Text=$"{p.Stage} | 已扫描 {p.Files:N0} | 候选 {p.Hits:N0} | 错误 {p.Errors:N0} | {clock.Elapsed:hh\\:mm\\:ss} | {Path.GetFileName(p.Path)}";
            });
            try{
                status.Text="开始只读扫描…";
                var result=await Task.Run(()=>Library.Scan(path,cts.Token,progress,maxFiles));
                cts.Token.ThrowIfCancellationRequested();
                report=result;songs=result.Songs;ResetSelection();Filter();
                status.Text=$"{(result.Scan.IsPartial?"快速诊断（部分结果）":"扫描完成")}：{result.Scan.Files:N0} 文件；音频候选 {songs.Count:N0}；图片 {result.Images:N0}；错误 {result.Scan.Errors}；耗时 {clock.Elapsed:hh\\:mm\\:ss}。";
            }finally{scanCancellation=null;cancelScan.Enabled=false;scanBar.MarqueeAnimationSpeed=0;scanBar.Visible=false;}
        });
    }
    void ChooseExtra(){using var d=new FolderBrowserDialog{Description="选择独立下载资源目录（与游戏目录合并扫描）"};if(Directory.Exists(extraRoot))d.SelectedPath=extraRoot;if(d.ShowDialog(this)==DialogResult.OK){extraRoot=d.SelectedPath;status.Text="独立资源目录："+extraRoot+"；请重新导入索引。";}}
    async void OpenDownload(){
        using var d=new DownloadForm();d.ShowDialog(this);
        if(!d.DownloadAttempted)return;
        if(File.Exists(d.UsedIndex))lastIndex=d.UsedIndex;
        if(Directory.Exists(d.UsedDestination))extraRoot=d.UsedDestination;
        if(Directory.Exists(d.UsedLocal))root.Text=d.UsedLocal;
        if(lastIndex.Length>0&&(Directory.Exists(root.Text.Trim())||Directory.Exists(extraRoot))&&MessageBox.Show(this,"是否立即刷新歌曲列表（合并游戏目录和独立目录）？", "下载资源",MessageBoxButtons.YesNo)==DialogResult.Yes)await LoadIndex(lastIndex);
    }
    async void ImportIndex(){
        if(!Directory.Exists(root.Text.Trim())&&!Directory.Exists(extraRoot)){Error(new DirectoryNotFoundException("请先设置游戏资源目录或独立资源目录"));return;}
        using var d=new OpenFileDialog{Filter="资源索引 JSON|*.json",FileName=lastIndex,Title="选择 Gakumas DMM 资源索引 JSON"};
        if(d.ShowDialog()!=DialogResult.OK)return;
        await LoadIndex(d.FileName);
    }
    async Task LoadIndex(string index){
        lastIndex=index;var gameRoot=Directory.Exists(root.Text.Trim())?root.Text.Trim():extraRoot;
        await Run(async()=>{
            using var cts=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);scanCancellation=cts;cancelScan.Enabled=true;scanBar.Visible=true;scanBar.MarqueeAnimationSpeed=30;
            var output=Path.Combine(AppContext.BaseDirectory,"data",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(output);
            var manifest=Path.Combine(output,"gakumas_music_library.json");var rep=Path.Combine(output,"Gakumas_index_report.json");
            var args=new List<string>{"index","--root",gameRoot,"--index",index,"--output",manifest,"--report",rep,"--covers",Path.Combine(AppContext.BaseDirectory,"cache","jackets")};
            if(Directory.Exists(extraRoot)&&!string.Equals(gameRoot,extraRoot,StringComparison.OrdinalIgnoreCase))args.AddRange(new[]{"--extra-root",extraRoot});
            if(!extractCovers.Checked)args.Add("--skip-covers");
            var progress=new Progress<string>(line=>{if(scanCancellation==cts&&!cts.IsCancellationRequested)status.Text=line;});
            try{status.Text="读取 Gakumas 索引并校验本地资源…";await IndexEngine.Run(args,cts.Token,line=>((IProgress<string>)progress).Report(line));cts.Token.ThrowIfCancellationRequested();
                var list=Library.LoadManifest(manifest);
                cts.Token.ThrowIfCancellationRequested();songs=list;indexReport=rep;ResetSelection();Filter();status.Text=$"索引完成：{songs.Count} 项；封面 {songs.Count(s=>!string.IsNullOrEmpty(s.Cover))} 张。可保存索引报告。";if(songs.Count==0)MessageBox.Show(this,"索引读取成功，但没有找到 MD5 及文件头均匹配的可播放音频。请保存【索引报告】发给开发者。","资源诊断",MessageBoxButtons.OK,MessageBoxIcon.Information);
            }finally{scanCancellation=null;cancelScan.Enabled=false;scanBar.MarqueeAnimationSpeed=0;scanBar.Visible=false;}
        });
    }
    void ImportManifest(){using var d=new OpenFileDialog{Filter="歌曲清单|*.json"};if(d.ShowDialog()!=DialogResult.OK)return;var items=Library.LoadManifest(d.FileName);songs=items;ResetSelection();Filter();status.Text=$"已导入 {songs.Count} 首清单音频。";}
    void ChooseDecoder(){using var d=new OpenFileDialog{Filter="vgmstream CLI|vgmstream-cli.exe|EXE|*.exe"};if(d.ShowDialog()==DialogResult.OK){decoder=d.FileName;status.Text="解码器："+decoder;}}
    void SaveReport(){if(indexReport!=null&&File.Exists(indexReport)){using var indexDialog=new SaveFileDialog{Filter="JSON|*.json",FileName="Gakumas_index_report_v0142.json"};if(indexDialog.ShowDialog()==DialogResult.OK){File.Copy(indexReport,indexDialog.FileName,true);status.Text="已保存索引报告";}return;}if(report==null){MessageBox.Show(this,"请先扫描。");return;}using var d=new SaveFileDialog{Filter="JSON|*.json",FileName="Gakumas_scan_v0142.json"};if(d.ShowDialog()==DialogResult.OK){File.WriteAllText(d.FileName,JsonSerializer.Serialize(report,Library.Json));status.Text="已保存扫描报告（含本地路径）。";}}
    void Filter(){var q=search.Text.Trim();filtered=songs.Where(s=>Library.Matches(s,q,Math.Max(0,category.SelectedIndex))).ToList();Render();}
    static Image? LoadImage(string? path){if(path==null)return null;try{using var im=Image.FromFile(path);return new Bitmap(im,160,160);}catch{return null;}}
    void Render(){grid.SetSongs(songs,filtered);countLabel.Text=$"共 {filtered.Count} 项";}
    void ResetSelection(){audio.Close();prepared=null;selected=null;now.Text="未选择歌曲";currentCover.Image?.Dispose();currentCover.Image=null;}
    void SelectSong(Song s){if(selected==s)return;ResetSelection();selected=s;now.Text=s.Title.Length>28?s.Title[..28]+"…":s.Title;currentCover.Image=LoadImage(s.Cover);status.Text="已选择："+s.Title;}
    void HandleSongClick(Song s){
        if(busy||closing)return;
        if(selected==s){if(audio.Ended&&audio.State==PlaybackState.Stopped)Play();return;}
        // Capture the old playback state BEFORE SelectSong closes the old audio.
        bool wasPlaying=audio.State==PlaybackState.Playing||(audio.State==PlaybackState.Stopped&&audio.Ended);
        try{SelectSong(s);if(wasPlaying)Play();}catch(Exception ex){Error(ex);}
    }
    async Task<string> Prepare(Song s)=>await Audio.Prepare(s,decoder,cache,lifetime.Token);
    async void Play(){if(selected==null){MessageBox.Show(this,"请先选择一首歌曲。");return;}var s=selected;await Run(async()=>{if(prepared==null){status.Text="正在准备音频…";var input=await Prepare(s);audio.Open(input,volume.Value/100f);prepared=input;}try{audio.Play();status.Text="播放："+s.Title;}catch{if(!audio.Loaded)prepared=null;throw;}});}
    static string SafeName(string name){foreach(char c in Path.GetInvalidFileNameChars())name=name.Replace(c,'_');name=name.Trim().TrimEnd('.');return name.Length==0?"song":name.Length>110?name[..110]:name;}
    static string Unique(string dir,string name){var path=Path.Combine(dir,SafeName(name)+".wav");int i=2;while(File.Exists(path))path=Path.Combine(dir,SafeName(name)+$"_{i++}.wav");return path;}
    async void ExportOne(){if(selected==null){MessageBox.Show(this,"请选择歌曲。");return;}var s=selected;using var d=new SaveFileDialog{Filter="WAV PCM 16-bit|*.wav",FileName=SafeName(s.Title)+".wav",OverwritePrompt=true};if(d.ShowDialog()!=DialogResult.OK)return;var dest=d.FileName;if(File.Exists(dest)){Error(new IOException("为保护已有文件，请选择新文件名。"));return;}if(string.Equals(Path.GetFullPath(dest),Path.GetFullPath(s.Audio),StringComparison.OrdinalIgnoreCase)){Error(new IOException("不能覆盖源文件"));return;}await Run(async()=>{var input=prepared??await Prepare(s);await Task.Run(()=>ExportSafe(input,dest));status.Text="导出完成："+dest;});}
    static void ExportSafe(string input,string dest){if(string.Equals(Path.GetFullPath(input),Path.GetFullPath(dest),StringComparison.OrdinalIgnoreCase))throw new IOException("不能覆盖输入音频");var temp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";try{Audio.Export(input,temp);File.Move(temp,dest,false);}finally{if(File.Exists(temp))File.Delete(temp);}}
    async void ExportAll(){var list=filtered.ToList();if(list.Count==0)return;if(MessageBox.Show(this,$"确定导出当前列表中的 {list.Count} 项音乐？", "批量导出",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;using var d=new FolderBrowserDialog();if(d.ShowDialog()!=DialogResult.OK)return;var dir=d.SelectedPath;await Run(async()=>{int ok=0;var failures=new List<string>();foreach(var s in list){lifetime.Token.ThrowIfCancellationRequested();status.Text=$"导出 {ok+failures.Count+1}/{list.Count}：{s.Title}";try{var input=await Prepare(s);await Task.Run(()=>ExportSafe(input,Unique(dir,s.Title)));ok++;}catch(Exception e)when(e is not OperationCanceledException){failures.Add(s.Audio+" | "+e.Message);}}if(failures.Count>0)File.WriteAllLines(Path.Combine(dir,"Gakumas_export_errors_"+Guid.NewGuid().ToString("N")+".txt"),failures);status.Text=$"批量导出：成功 {ok}，失败 {failures.Count}。";});}
    void SaveManifest(){using var d=new SaveFileDialog{Filter="JSON|*.json",FileName="scsp_music_manifest.json"};if(d.ShowDialog()!=DialogResult.OK)return;File.WriteAllText(d.FileName,JsonSerializer.Serialize(songs,Library.Json));status.Text="歌曲清单已保存（含本地路径）。";}
    async void ImportCovers(){using var d=new FolderBrowserDialog{Description="选择已提取的歌曲封面目录"};if(d.ShowDialog()!=DialogResult.OK)return;var dir=d.SelectedPath;await Run(async()=>{var index=await Task.Run(()=>ResourceScan.Scan(dir,lifetime.Token).Hits.Where(h=>h.Kind=="Image").GroupBy(h=>Library.Key(h.Path)).ToDictionary(g=>g.Key,g=>g.Select(h=>h.Path).ToList()));int count=0;for(int i=0;i<songs.Count;i++){var s=songs[i];if(s.Cover==null&&index.TryGetValue(s.Id.ToLowerInvariant(),out var paths)&&paths.Count==1){songs[i]=s with{Cover=paths[0],Evidence="文件名匹配（待核验）"};count++;}}ResetSelection();Filter();status.Text=$"补充封面 {count} 张（名称候选，尚未核验）。";});}
}
