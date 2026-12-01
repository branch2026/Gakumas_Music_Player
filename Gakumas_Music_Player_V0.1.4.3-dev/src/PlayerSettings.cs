using System.Text.Json;
namespace SCSPMusicPlayer;
internal sealed class PlayerSettings {
    public PlayerSettings(){}
    public string IndexPath {get;set;}="";
    public string ExtraRoot {get;set;}="";
    public string Decoder {get;set;}="";
    public int Volume {get;set;}=70;
    public bool Repeat {get;set;}
    public static string PathName=>PortablePaths.SettingsFile;
    public static PlayerSettings Load()=>Load(PathName);
    internal static PlayerSettings Load(string path){
        try{return JsonSerializer.Deserialize<PlayerSettings>(File.ReadAllText(path))??new();}catch{return new();}
    }
    public void Save()=>Save(PathName);
    internal void Save(string path){
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllText(temp,JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true}));File.Move(temp,path,true);}
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
