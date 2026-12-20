using System;
using System.IO;
using System.Linq;
using UnityEditor;
namespace TogetherStudio {
internal static class Files {
    static readonly string[] types={".fbx",".obj",".png",".jpg",".jpeg",".wav",".ogg",".mp3",".txt",".json",".tga"};
    internal static bool Valid(Packet p)=>!string.IsNullOrWhiteSpace(p.asset)&&p.asset.Length<128&&
        p.asset.IndexOfAny(Path.GetInvalidFileNameChars())<0&&!p.asset.Contains("/")&&!p.asset.Contains("\\")&&
        types.Contains(Path.GetExtension(p.asset).ToLowerInvariant())&&p.data!=null&&p.data.Length<23000000&&
        Guid.TryParseExact(p.meta,"N",out _);
    internal static Packet Pick(){
        string file=AssetDatabase.GetAssetPath(Selection.activeObject);
        if(!file.StartsWith("Assets/")||!File.Exists(file)||new FileInfo(file).Length>16777216)
            throw new Exception("Вибери файл до 16 МіБ у Project");
        var p=new Packet{type="file",asset=Path.GetFileName(file),meta=AssetDatabase.AssetPathToGUID(file),data=Convert.ToBase64String(File.ReadAllBytes(file))};
        if(!Valid(p))throw new Exception("Формат не підтримується");
        return p;
    }
    internal static void Accept(Packet p){
        if(!Valid(p))throw new Exception("Invalid file");
        if(AssetDatabase.GUIDToAssetPath(p.meta)!="")throw new Exception("Цей GUID уже є в проєкті");
        string dir="Assets/TogetherInbox";if(!AssetDatabase.IsValidFolder(dir))AssetDatabase.CreateFolder("Assets","TogetherInbox");
        string path=dir+"/"+p.asset;
        if(File.Exists(path)||File.Exists(path+".meta"))throw new Exception("Файл уже існує");
        var data=Convert.FromBase64String(p.data);
        using(var stream=File.Open(path,FileMode.CreateNew,FileAccess.Write))stream.Write(data,0,data.Length);
        File.WriteAllText(path+".meta","fileFormatVersion: 2\nguid: "+p.meta+"\n");
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
    }
}
}
