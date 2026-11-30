namespace SCSPMusicPlayer;
// Pure decision logic; called only from the UI thread after a stopped notification.
public enum EndAction { None, Finished, Repeat, Failed }
public static class PlaybackEndPolicy {
    public static EndAction Decide(bool armed,bool stopped,int result,bool seekToEnd,bool repeat) {
        if(!stopped||!armed)return EndAction.None;
        if(result==2)return EndAction.Failed;
        if(result!=1&&!seekToEnd)return EndAction.None;
        return repeat?EndAction.Repeat:EndAction.Finished;
    }
}
