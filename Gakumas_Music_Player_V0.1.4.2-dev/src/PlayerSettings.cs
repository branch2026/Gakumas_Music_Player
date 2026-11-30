using System.Text.Json;
namespace SCSPMusicPlayer;
internal sealed class PlayerSettings {
    public PlayerSettings(){}
    public string IndexPath {get;set;}="";
    public string ExtraRoot {get;set;}="";
    public string Decoder {get;set;}="";
    public int Volume {get;set;}=70;
    public bool Repeat {get;set;}
    public static string PathName=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GakumasMusicPlayer","settings.json");
    public static PlayerSettings Load(){
        try{return JsonSerializer.Deserialize<PlayerSettings>(File.ReadAllText(PathName))??new();}catch{return new();}
    }
    public void Save(){
        var path=PathName;Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllText(temp,JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true}));File.Move(temp,path,true);}
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
