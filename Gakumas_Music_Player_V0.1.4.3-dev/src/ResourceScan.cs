namespace SCSPMusicPlayer;
public sealed record ResourceHit(string Path,long Bytes,string Kind,bool Playable);
public sealed record ScanResult(List<ResourceHit> Hits,int Files,int Errors,List<string> Warnings, bool IsPartial=false);
public sealed record ScanProgress(int Files,int Hits,int Errors,string Stage,string Path);
public static class ResourceScan {
    public static ScanResult Scan(string root,CancellationToken ct, IProgress<ScanProgress>? progress=null, int maxFiles=int.MaxValue) {
        var hits=new List<ResourceHit>(); var warns=new List<string>(); int files=0,errors=0;
        var dirs=new Stack<string>(); dirs.Push(root); byte[] b=new byte[16];
        var watch=System.Diagnostics.Stopwatch.StartNew(); long last=-1000;
        void Notify(string path,bool force=false) { if(force||watch.ElapsedMilliseconds-last>=300){last=watch.ElapsedMilliseconds;progress?.Report(new(files,hits.Count,errors,"读取文件头",path));} }
        Notify(root,true);
        while(dirs.Count>0) {
            ct.ThrowIfCancellationRequested(); var dir=dirs.Pop();
            try {
                foreach(var sub in Directory.EnumerateDirectories(dir)) { ct.ThrowIfCancellationRequested(); try { if((File.GetAttributes(sub)&FileAttributes.ReparsePoint)==0)dirs.Push(sub); } catch(Exception e) { errors++; if(warns.Count<100)warns.Add(e.Message); } }
                foreach(var path in Directory.EnumerateFiles(dir)) {
                    ct.ThrowIfCancellationRequested();
                    if(files>=maxFiles || (maxFiles<int.MaxValue && watch.Elapsed.TotalSeconds>=15)){Notify(path,true);return new(hits,files,errors,warns,true);}
                    files++; Notify(path);
                    try {
                        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)continue;
                        using var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete, bufferSize: 1, options: FileOptions.None);
                        Array.Clear(b); int n=fs.Read(b); string head=System.Text.Encoding.ASCII.GetString(b,0,n); string ext=Path.GetExtension(path).ToLowerInvariant();
                        string? kind=null; bool playable=false;
                        if(n>=12&&head.StartsWith("RIFF")&&head.Substring(8,4)=="WAVE") {kind="WAV";playable=ext==".wav";}
                        else if((ext is ".png" or ".jpg" or ".jpeg" or ".bmp") && (n>=8&&b[0]==137&&head.Substring(1,3)=="PNG" || n>=3&&b[0]==255&&b[1]==216 || head.StartsWith("BM")))kind="Image";
                        else if(head.StartsWith("AFS2"))kind="AWB / AFS2";
                        else if(head.StartsWith("@UTF"))kind="CRI UTF（可能 ACB）";
                        else if(n>=4&&(b[0]&127)=='H'&&(b[1]&127)=='C'&&(b[2]&127)=='A'&&(b[3]&127)==0)kind="HCA";
                        else if(head.StartsWith("UnityFS")||head.StartsWith("UnityRaw")||head.StartsWith("UnityWeb"))kind="Unity Bundle";
                        else if(head.StartsWith("SQLite format 3"))kind="SQLite";
                        else if(head.StartsWith("OggS"))kind="OGG（需转换）";
                        else if(head.StartsWith("fLaC"))kind="FLAC（需转换）";
                        else if(ext is ".mp3" or ".m4a" or ".aac" or ".wma" or ".aiff" or ".aif") {kind="音频候选 "+ext;playable=true;}
                        else if(ext is ".acb" or ".awb" or ".hca" or ".db" or ".sqlite" or ".json" or ".csv" or ".bundle")kind="扩展名候选 "+ext;
                        if(kind!=null)hits.Add(new(path,fs.Length,kind,playable));
                    } catch(Exception e) when(e is not OperationCanceledException) {errors++;if(warns.Count<100)warns.Add(path+": "+e.Message);}
                }
            } catch(Exception e) when(e is not OperationCanceledException) {errors++;if(warns.Count<100)warns.Add(dir+": "+e.Message);}
        }
        Notify(root,true); return new(hits,files,errors,warns);
    }
}
