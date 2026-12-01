using System.Text.Json;
namespace SCSPMusicPlayer;
internal sealed class DownloadForm : Form {
    readonly TextBox index=new(){Dock=DockStyle.Fill}, local=new(){Dock=DockStyle.Fill}, dest=new(){Dock=DockStyle.Fill};
    readonly CheckedListBox categories=new(){Dock=DockStyle.Fill,CheckOnClick=true};
    readonly TextBox log=new(){Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical};
    readonly ProgressBar bar=new(){Dock=DockStyle.Fill,Maximum=1000};
    readonly Label progress=new(){Dock=DockStyle.Fill,AutoEllipsis=true,Text="先选择索引、目录及类别，然后检查下载计划。"};
    readonly Button preview=new(){Text="检查下载计划",AutoSize=true}, start=new(){Text="开始下载",AutoSize=true}, cancel=new(){Text="取消任务",AutoSize=true,Enabled=false}, close=new(){Text="关闭",AutoSize=true};
    readonly CheckBox testOne=new(){Text="仅测试下载 1 项",AutoSize=true,Checked=false};
    readonly List<Control> inputs=new(); CancellationTokenSource? work; bool closing;
    static readonly string[] Keys={"vocal","instrumental","bgm","png","cri","bundle"};
    static readonly string[] Names={"偶像演唱歌曲（MP3）","伴奏音乐（MP3）","背景音乐（MP3）","歌曲封面（PNG）","ACB + AWB 音频","AssetBundle 封面"};
    public string IndexPath=>index.Text.Trim(); public string LocalPath=>local.Text.Trim(); public string Destination=>dest.Text.Trim();
    public bool DownloadAttempted{get;private set;}
    public string UsedIndex{get;private set;}=""; public string UsedLocal{get;private set;}=""; public string UsedDestination{get;private set;}="";
    void RememberPaths(){DownloadAttempted=true;UsedIndex=IndexPath;UsedLocal=LocalPath;UsedDestination=Destination;}
    public DownloadForm(){
        Text="Gakumas Music Player · 定向资源下载";Width=850;Height=690;MinimumSize=new Size(650,550);StartPosition=FormStartPosition.CenterParent;
        // Each download session starts blank; main-window settings are independent.
        index.Text=local.Text=dest.Text=string.Empty;
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(12),ColumnCount=3,RowCount=10};
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,120));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,90));
        foreach(var h in new[]{36,36,36,24,144,24})layout.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,26));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,26));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
        void AddRow(int row,string title,TextBox field,Action browse){layout.Controls.Add(new Label{Text=title,AutoSize=true,Anchor=AnchorStyles.Left},0,row);layout.Controls.Add(field,1,row);var b=new Button{Text="浏览…",Dock=DockStyle.Fill};b.Click+=(_,_)=>browse();layout.Controls.Add(b,2,row);inputs.Add(field);inputs.Add(b);}
        AddRow(0,"资源索引 JSON",index,()=>{using var d=new OpenFileDialog{Filter="JSON|*.json"};if(d.ShowDialog(this)==DialogResult.OK)index.Text=d.FileName;});
        void Folder(TextBox field){using var d=new FolderBrowserDialog();if(Directory.Exists(field.Text))d.SelectedPath=field.Text;if(d.ShowDialog(this)==DialogResult.OK)field.Text=d.SelectedPath;}
        AddRow(1,"游戏目录（可空）",local,()=>Folder(local));AddRow(2,"独立下载目录",dest,()=>Folder(dest));
        void Full(Control c,int row){layout.Controls.Add(c,0,row);layout.SetColumnSpan(c,3);}
        Full(new Label{Text="选择下载类型（默认演唱、伴奏、PNG；其他按需勾选）",AutoSize=true},3);
        for(int i=0;i<Names.Length;i++)categories.Items.Add(Names[i],i is 0 or 1 or 3);Full(categories,4);inputs.Add(categories);
        Full(new Label{Text="任务记录 / 容量预估（只下载校验缺失项，不写游戏缓存）",AutoSize=true},5);Full(log,6);Full(bar,7);Full(progress,8);
        var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight};buttons.Controls.AddRange(new Control[]{preview,start,cancel,close,testOne});inputs.Add(testOne);Full(buttons,9);Controls.Add(layout);
        preview.Click+=async(_,_)=>await Execute(false);start.Click+=async(_,_)=>await Execute(true);cancel.Click+=(_,_)=>{work?.Cancel();cancel.Enabled=false;};close.Click+=(_,_)=>Close();
        FormClosing+=(_,e)=>{if(work!=null){e.Cancel=true;closing=true;work.Cancel();}};
    }
    void AddLog(string s){if(log.TextLength>40000)log.Clear();log.AppendText(s+Environment.NewLine);}
    List<string> Args(string command){
        if(!File.Exists(IndexPath))throw new InvalidOperationException("请选择有效索引 JSON");if(Destination.Length==0)throw new InvalidOperationException("请选择独立下载目录");
        if(LocalPath.Length>0&&!Directory.Exists(LocalPath))throw new InvalidOperationException("游戏目录不存在；可清空后仅下载到独立目录");
        if(categories.CheckedIndices.Count==0)throw new InvalidOperationException("至少选择一个类别");
        var a=new List<string>{command,"--index",IndexPath,"--dest",Destination};if(LocalPath.Length>0)a.AddRange(new[]{"--local",LocalPath});a.Add("--categories");foreach(int i in categories.CheckedIndices)a.Add(Keys[i]);return a;
    }
    void OnProgress(string line){
        if(work==null||work.IsCancellationRequested)return;
        if(line.StartsWith("PROGRESS ")){var parts=line.Split(' ',6);if(parts.Length==6&&int.TryParse(parts[1],out var i)&&int.TryParse(parts[2],out var total)&&long.TryParse(parts[3],out var bytes)&&long.TryParse(parts[4],out var max)){
            bar.Style=ProgressBarStyle.Blocks;bar.Value=max>0?(int)Math.Clamp(1000.0*bytes/max,0,1000):1000;progress.Text=$"已处理 {i}/{total} | 校验进度 {bytes/1000000.0:F2}/{max/1000000.0:F2} MB {parts[5]}";return;}}
        progress.Text=line;
    }
    string Summary(JsonElement e){var lines=new List<string>();var c=e.GetProperty("categories");for(int i=0;i<Keys.Length;i++)if(c.TryGetProperty(Keys[i],out var r))lines.Add($"{Names[i]}：共 {r.GetProperty("total").GetInt32()}，跳过 {r.GetProperty("skip").GetInt32()}，待下载 {r.GetProperty("pending").GetInt32()}（{r.GetProperty("pending_bytes").GetInt64()/1000000.0:F2} MB）");lines.Add($"合计待下载 {e.GetProperty("pending").GetInt32()} 项，{e.GetProperty("pending_bytes").GetInt64()/1000000.0:F2} MB");return string.Join(Environment.NewLine,lines);}
    async Task Execute(bool download){
        if(work!=null)return;try{
            var args=Args("plan");work=new CancellationTokenSource();foreach(var c in inputs)c.Enabled=false;preview.Enabled=start.Enabled=false;cancel.Enabled=true;bar.Style=ProgressBarStyle.Marquee;bar.MarqueeAnimationSpeed=30;
            var p=new Progress<string>(OnProgress);Action<string> reportProgress=s=>((IProgress<string>)p).Report(s);
            var raw=await IndexEngine.Run(args,work.Token,reportProgress,"gakumas_download.py");using var doc=JsonDocument.Parse(raw);var summary=Summary(doc.RootElement);AddLog(summary);bar.Style=ProgressBarStyle.Blocks;bar.Value=0;
            if(!download){progress.Text="计划检查完成（未联网下载）";return;}
            if(doc.RootElement.GetProperty("pending").GetInt32()==0){progress.Text="所选资源已存在，无需下载。";RememberPaths();return;}
            if(MessageBox.Show(this,summary+(testOne.Checked?"\n\n本次仅尝试第一项缺失资源。":"")+"\n\n确认从索引指定的官方资源服务器下载？仅在你有访问权限时使用。", "确认下载",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
            var dir=Path.Combine(AppContext.BaseDirectory,"data","downloads");Directory.CreateDirectory(dir);var report=Path.Combine(dir,"Gakumas_download_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+"_"+Guid.NewGuid().ToString("N")+".json");
            args[0]="download";if(testOne.Checked)args.Add("--test-one");args.AddRange(new[]{"--report",report});RememberPaths();AddLog("报告："+report);
            raw=await IndexEngine.Run(args,work.Token,reportProgress,"gakumas_download.py");using var result=JsonDocument.Parse(raw);var r=result.RootElement;
            var stopped=r.GetProperty("stopped");var text=$"下载成功 {r.GetProperty("downloaded").GetInt32()}，失败 {r.GetProperty("failed").GetInt32()}，未尝试 {r.GetProperty("unattempted").GetInt32()}，原有文件跳过 {r.GetProperty("skipped").GetInt32()}";
            if(stopped.ValueKind==JsonValueKind.String)text+="\n"+stopped.GetString();AddLog(text);progress.Text=text.Replace('\n',' ');
        }catch(OperationCanceledException){AddLog("已取消；已验证完成的文件保留，再次执行会跳过。");progress.Text="已取消";}catch(Exception ex){AddLog(ex.Message);progress.Text="任务失败";}finally{work?.Dispose();work=null;foreach(var c in inputs)c.Enabled=true;preview.Enabled=start.Enabled=true;cancel.Enabled=false;bar.Style=ProgressBarStyle.Blocks;if(closing)Close();}
    }
}
