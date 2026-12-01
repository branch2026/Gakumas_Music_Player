using System.Diagnostics;
using NAudio.Wave;
namespace SCSPMusicPlayer;
public sealed class Audio : IDisposable {
    WaveOutEvent? output; AudioFileReader? reader; string? sourcePath;
    bool pausedAfterSeek, endArmed, started, ended, seekEndPending;
    sealed class Completion { public int Result; public Exception? Error; }
    Completion? completion;
    int Result=>completion==null?0:System.Threading.Volatile.Read(ref completion.Result);
    public bool Ended=>ended || (endArmed && State==PlaybackState.Stopped && (seekEndPending||Result==1));
    public TimeSpan Position=>Ended?Duration:(reader?.CurrentTime??TimeSpan.Zero);
    public TimeSpan Duration=>reader?.TotalTime??TimeSpan.Zero;
    public bool Loaded=>reader!=null;
    public PlaybackState State=>pausedAfterSeek?PlaybackState.Paused:(output?.PlaybackState??PlaybackState.Stopped);
    public Exception? LastError{get;private set;}
    public void Open(string path,float volume) {
        Close();try {
            reader=new AudioFileReader(path);output=new WaveOutEvent();
            var signal=new Completion();completion=signal;
            // Each output owns its own signal. Late events from disposed outputs cannot end a new song.
            output.PlaybackStopped+=(_,e)=>{signal.Error=e.Exception;System.Threading.Interlocked.Exchange(ref signal.Result,e.Exception==null?1:2);};
            output.Init(reader);output.Volume=volume;sourcePath=path;
        }catch{Close();throw;}
    }
    public void Play(){
        if(reader==null||output==null||sourcePath==null)return;
        if(State==PlaybackState.Playing)return;
        // Never reuse an output whose playback worker has stopped, even if its event is still queued.
        if(Ended || (started&&output.PlaybackState==PlaybackState.Stopped) || (reader.Length>0&&reader.Position>=reader.Length)){
            var path=sourcePath;var volume=output.Volume;Open(path,volume);
        }
        pausedAfterSeek=false;ended=false;seekEndPending=false;LastError=null;
        if(completion!=null)System.Threading.Interlocked.Exchange(ref completion.Result,0);
        endArmed=true;started=true;try{output!.Play();}catch{endArmed=false;throw;}
    }
    public void Pause(){
        if(output?.PlaybackState!=PlaybackState.Playing)return;
        output.Pause();
        // Pause is not a stop; keep the completion armed in case the stream already reached EOF.
    }
    public EndAction PollEnd(bool repeat){
        var action=PlaybackEndPolicy.Decide(endArmed,State==PlaybackState.Stopped,Result,seekEndPending,repeat);
        if(action==EndAction.None)return action;
        endArmed=false;seekEndPending=false;
        if(action==EndAction.Failed){LastError=completion?.Error;return action;}
        ended=true;
        if(action==EndAction.Repeat&&sourcePath!=null&&output!=null){
            var path=sourcePath;var volume=output.Volume;Open(path,volume);Play();
        }
        return action;
    }
    public void Seek(double fraction){
        if(reader==null||output==null||sourcePath==null)return;
        fraction=Math.Clamp(fraction,0,1);
        var previousState=State;
        var path=sourcePath;var volume=output.Volume;
        var target=TimeSpan.FromTicks((long)(Duration.Ticks*fraction));
        // Fresh reader/output discards old queued buffers and stale completion callbacks.
        Open(path,volume);
        try{
            if(fraction>=1){
                // Logical end: do not ask the MP3 decoder to seek to an invalid final frame.
                if(previousState==PlaybackState.Playing){seekEndPending=true;endArmed=true;}
                else {ended=true;pausedAfterSeek=previousState==PlaybackState.Paused;}
            }else{
                reader!.CurrentTime=target;
                if(reader.Length>0&&reader.Position>=reader.Length){
                    if(previousState==PlaybackState.Playing){seekEndPending=true;endArmed=true;}
                    else {ended=true;pausedAfterSeek=previousState==PlaybackState.Paused;}
                }else if(previousState==PlaybackState.Playing)Play();
                else pausedAfterSeek=previousState==PlaybackState.Paused;
            }
        }catch{Close();throw;}
    }
    public void Volume(float value){if(output!=null)output.Volume=value;}
    public void Close(){endArmed=false;completion=null;output?.Dispose();output=null;reader?.Dispose();reader=null;sourcePath=null;pausedAfterSeek=false;started=false;ended=false;seekEndPending=false;LastError=null;}
    public void Dispose()=>Close();
    public static async Task<string> Prepare(Song s,string decoder,string cache,CancellationToken ct){
        string ext=Path.GetExtension(s.Audio).ToLowerInvariant();
        // Gakumas cache filenames may be extensionless. Always verify and stage native entries first.
        if(!s.Native.HasValue && s.Kind=="WAV"&&ext!=".wav"){Directory.CreateDirectory(cache);var dest=Path.Combine(cache,Guid.NewGuid()+".wav");File.Copy(s.Audio,dest);return dest;}
        if(!s.Native.HasValue && ext is (".wav" or ".mp3" or ".m4a" or ".aac" or ".wma" or ".aiff" or ".aif"))return s.Audio;
        Directory.CreateDirectory(cache);var dir=Path.Combine(cache,Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);var input=s.Audio;
        if(s.Native.HasValue){
            var request=Path.Combine(dir,"request.json");File.WriteAllText(request,System.Text.Json.JsonSerializer.Serialize(s,Library.Json));
            input=(await IndexEngine.Run(new[]{"prepare","--request",request,"--out",dir},ct)).Trim();
            if(!File.Exists(input))throw new InvalidDataException("资源引擎未生成音频文件");
            if(Path.GetExtension(input).Equals(".mp3",StringComparison.OrdinalIgnoreCase))return input;
        }
        if(!File.Exists(decoder))throw new InvalidOperationException("此格式需要 vgmstream-cli.exe。请通过‘解码器’选择官方工具；多音轨资源默认第 1 条，不保证是完整歌曲。");
        if(!s.Native.HasValue && ext is not (".acb" or ".awb" or ".hca" or ".ogg" or ".flac")) {
            var suffix=s.Kind switch {"AWB / AFS2"=>".awb","CRI UTF（可能 ACB）"=>".acb","HCA"=>".hca","OGG（需转换）"=>".ogg","FLAC（需转换）"=>".flac",_=>throw new NotSupportedException(s.Kind)};
            input=Path.Combine(dir,"input"+suffix);File.Copy(s.Audio,input);
            if(suffix==".acb"&&File.Exists(Path.ChangeExtension(s.Audio,".awb")))File.Copy(Path.ChangeExtension(s.Audio,".awb"),Path.ChangeExtension(input,".awb"));
        }
        string wav=Path.Combine(dir,"decoded.wav");var psi=new ProcessStartInfo(decoder){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
        foreach(var arg in new[]{"-i","-s",s.Subsong.ToString(System.Globalization.CultureInfo.InvariantCulture),"-o",wav,input})psi.ArgumentList.Add(arg);
        using var p=Process.Start(psi)??throw new InvalidOperationException("无法启动解码器");var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();
        try{await p.WaitForExitAsync(ct);}catch(OperationCanceledException){try{p.Kill(true);}catch{}throw;}
        var log=(await stdout)+"\n"+(await stderr);if(p.ExitCode!=0||!File.Exists(wav)||new FileInfo(wav).Length<=44)throw new InvalidDataException("解码失败："+log);return wav;
    }
    public static void Export(string input,string target){using var source=new AudioFileReader(input);WaveFileWriter.CreateWaveFile16(target,source);}
}
