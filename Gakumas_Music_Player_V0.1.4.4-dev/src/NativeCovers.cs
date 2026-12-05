using AssetsTools.NET;
using AssetsTools.NET.Extra;
using AssetsTools.NET.Texture;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace SCSPMusicPlayer;

// Independent implementation based on the public AssetsTools.NET API. No Python image libraries.
internal static class NativeCovers
{
    const long MaxInput=64L*1024*1024;
    const long MaxPixels=16_000_000;
    static void CheckDimensions(int width,int height){if(width<=0||height<=0||(long)width*height>MaxPixels)throw new InvalidDataException("封面尺寸异常或超限");}
    static bool CacheValid(string path){try{using var im=Image.FromFile(path);CheckDimensions(im.Width,im.Height);return im.RawFormat.Guid==ImageFormat.Png.Guid;}catch{return false;}}
    static Bitmap FromBgra(byte[] pixels,int w,int h){
        CheckDimensions(w,h);int row=checked(w*4);if(pixels==null||pixels.Length!=checked(row*h))throw new InvalidDataException("纹理解码失败或像素长度不符");
        var bm=new Bitmap(w,h,PixelFormat.Format32bppArgb);
        try{
            var data=bm.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
            try{for(int y=0;y<h;y++)Marshal.Copy(pixels,(h-1-y)*row,IntPtr.Add(data.Scan0,y*data.Stride),row);}
            finally{bm.UnlockBits(data);}
            return bm;
        }catch{bm.Dispose();throw;}
    }
    static Bitmap Decode(byte[] data,string name,string work){
        // Raw PNG/JPEG is supported too, without installing an image package.
        if(data.AsSpan().StartsWith(new byte[]{137,80,78,71,13,10,26,10})||data.AsSpan().StartsWith(new byte[]{255,216,255})){
            using var stream=new MemoryStream(data);using var image=Image.FromStream(stream,true,true);CheckDimensions(image.Width,image.Height);return new Bitmap(image);
        }
        if(!data.AsSpan().StartsWith("UnityFS\0"u8))throw new InvalidDataException("移除资源前缀后不是 UnityFS / PNG / JPEG");
        var bundlePath=Path.Combine(work,Guid.NewGuid().ToString("N")+".bundle");
        File.WriteAllBytes(bundlePath,data);
        var manager=new AssetsManager();
        try{
            // Optional class package for bundles with stripped type trees. Never download it automatically.
            var tpk=Path.Combine(AppContext.BaseDirectory,"classdata.tpk");
            if(File.Exists(tpk))manager.LoadClassPackage(tpk);
            var bundle=manager.LoadBundleFile(bundlePath,true);
            var matches=new List<(AssetsFileInstance file,AssetTypeValueField field)>();
            var seen=new List<string>();
            foreach(var assetName in bundle.file.GetAllFileNames()){
                if(assetName.EndsWith(".resS",StringComparison.OrdinalIgnoreCase)||assetName.EndsWith(".resource",StringComparison.OrdinalIgnoreCase))continue;
                var file=manager.LoadAssetsFileFromBundle(bundle,assetName,false);
                if(file==null)continue;
                if(File.Exists(tpk))manager.LoadClassDatabaseFromPackage(file.file.Metadata.UnityVersion);
                foreach(var info in file.file.GetAssetsOfType(AssetClassID.Texture2D)){
                    var field=manager.GetBaseField(file,info);var n=field["m_Name"].AsString;
                    seen.Add(n);
                    if(n.Equals(name,StringComparison.OrdinalIgnoreCase)||n.Equals(Path.GetFileNameWithoutExtension(name),StringComparison.OrdinalIgnoreCase))matches.Add((file,field));
                }
            }
            if(matches.Count!=1)throw new InvalidDataException($"预期唯一同名 Texture2D，实际 {matches.Count}；纹理："+string.Join(", ",seen.Take(12)));
            var match=matches[0];var texture=TextureFile.ReadTextureFile(match.field);CheckDimensions(texture.m_Width,texture.m_Height);
            var raw=texture.DecodeTextureRaw(texture.FillPictureData(match.file));
            return FromBgra(raw,texture.m_Width,texture.m_Height);
        }finally{try{manager.UnloadAll(true);}finally{File.Delete(bundlePath);}}
    }
    static string Extract(JsonObject detail,string dir){
        var entry=detail["cover_native"]?.AsObject()??throw new InvalidDataException("没有封面索引元数据");
        string key=entry["file"]!.GetValue<string>(), name=detail["cover_resource"]!.GetValue<string>(),path=detail["cover_path"]!.GetValue<string>();
        if(!Regex.IsMatch(key,"^[A-Z2-7]{26}$")||Path.GetFileName(path)!=key||!Regex.IsMatch(Path.GetFileName(name),@"^music_jacket_[1-9][0-9]*\.png$",RegexOptions.IgnoreCase))throw new InvalidDataException("封面索引无效");
        long size=entry["size"]!.GetValue<long>();int kind=entry["resource_type"]!.GetValue<int>();
        if(size<=0||size>MaxInput||new FileInfo(path).Length!=size)throw new InvalidDataException("封面资源大小不符或超限");
        // The Python index stage has already verified the SCSP-derived filename.
        string dest=Path.Combine(dir,"v030_"+key+".png");
        if(CacheValid(dest))return dest;
        var bytes=File.ReadAllBytes(path);if(bytes.LongLength!=size)throw new InvalidDataException("封面资源读取大小变化");
        if(entry["sha256"] is JsonValue sha&&sha.TryGetValue<string>(out var expected)&&!string.IsNullOrEmpty(expected)&&!Convert.ToHexString(SHA256.HashData(bytes)).Equals(expected,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("封面 SHA-256 不一致");
        byte[] data=kind switch{1 when bytes.Length>4=>bytes[4..],0 or 64=>bytes,_=>throw new InvalidDataException("暂不支持封面资源类型 "+kind)};
        using var bitmap=Decode(data,Path.GetFileName(name),dir);
        var temp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{bitmap.Save(temp,ImageFormat.Png);File.Move(temp,dest,true);}finally{File.Delete(temp);}
        return dest;
    }
    public static List<Song> Apply(List<Song> songs,string reportPath,string cache,CancellationToken ct,Action<string> progress){
        var report=JsonNode.Parse(File.ReadAllText(reportPath))!.AsObject();var counts=report["counts"]!.AsObject();
        var details=report["details"]!.AsArray().OfType<JsonObject>().ToDictionary(d=>d["code"]!.GetValue<string>(),StringComparer.OrdinalIgnoreCase);
        Directory.CreateDirectory(cache);var output=new List<Song>(songs.Count);int ok=0,failed=0,skipped=0;
        foreach(var song in songs){
            ct.ThrowIfCancellationRequested();progress($"C# 原生封面 {output.Count+1}/{songs.Count}；成功 {ok}");
            var item=song;
            if(details.TryGetValue(song.Id,out var detail)&&detail["cover_native"]!=null){
                try{var cover=Extract(detail,cache);item=song with{Cover=cover};detail["cover"]="C# 解码成功（待视觉确认）";detail["cover_output"]=cover;ok++;}
                catch(Exception ex) when(ex is not OperationCanceledException){detail["cover"]="C# 提取失败: "+ex.GetType().Name+": "+ex.Message;failed++;}
            }else skipped++;
            output.Add(item);
        }
        counts["cover_candidates_extracted"]=ok;counts["cover_failed"]=failed;counts["cover_skipped"]=skipped;report["cover_engine"]="AssetsTools.NET 3.0.5 / Texture 3.0.2";
        ct.ThrowIfCancellationRequested();var tmp=reportPath+".native.tmp";
        try{File.WriteAllText(tmp,report.ToJsonString(Library.Json));File.Move(tmp,reportPath,true);}finally{File.Delete(tmp);}
        return output;
    }
}
