using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Net;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TogetherStudio {
[Serializable] internal class Packet {
    public string type,who,nick,text,key,data,meta,asset,selected;
    public string[] ids;
    public Node[] nodes;
    public Vector3 eye,point;
    public Quaternion look;
    public bool cursor;
    public int revision;
}
internal sealed class Room : IDisposable {
    internal readonly Wire net=new Wire();
    internal readonly List<Wire.Link> guests=new List<Wire.Link>();
    internal readonly Dictionary<string,Packet> people=new Dictionary<string,Packet>();
    internal readonly Dictionary<string,string> locks=new Dictionary<string,string>();
    internal readonly List<string> log=new List<string>();
    internal readonly List<Packet> inbox=new List<Packet>();
    internal SceneMirror mirror;
    internal string self,nick,code,status,script="",scriptName="Shared.cs",writer="";
    internal int version;
    int sent;
    bool changedSinceSave;
    readonly Dictionary<string,int> pending=new Dictionary<string,int>();
    internal bool host,dirtyTree=true,autoSave=true,playRequest;
    internal Vector3 point;
    internal double cursorAt,lastScan,lastFull,lastPresence,lastSave;
    internal Action changed;
    Wire.Link server;
    readonly Dictionary<string,string> protectedState=new Dictionary<string,string>();
    const string Folder="Assets/TogetherSessions";
    internal static double Now=>EditorApplication.timeSinceStartup;
    internal bool Ready=>mirror!=null;
    internal static string Clean(string s,int n){
        s=(s??"").Replace("\r"," ").Replace("\n"," ").Trim();
        return s.Substring(0,Math.Min(n,s.Length));
    }
    internal void Log(string s){
        log.Add(DateTime.Now.ToString("HH:mm")+"  "+s);
        if(log.Count>100)log.RemoveAt(0);
        changed?.Invoke();
    }
    internal Room(string nickname){
        nick=Clean(nickname,28);if(nick=="")nick="Builder";
        lastSave=Now;
    }
    internal void Start(IPAddress address,int port){
        host=true;self="host";code=Guid.NewGuid().ToString("N");
        mirror=new SceneMirror(SceneManager.GetActiveScene());mirror.Map();
        net.Listen(address,port);SaveCopy();status="Хост";Log("Кімната відкрита");
    }
    internal void Join(string invite){
        var a=invite.Trim().Split('|');
        if(a.Length!=4||a[0]!="UT1"||a[3].Length!=32)throw new Exception("Перевір запрошення");
        code=a[3];status="Підключення…";net.Connect(IPAddress.Parse(a[1]).ToString(),int.Parse(a[2]));
    }
    public void Dispose(){net.Dispose();}
    internal string SaveCopy(){
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets","TogetherSessions");
        var path=Folder+"/Snapshot_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,6)+".unity";
        if(!EditorSceneManager.SaveScene(mirror.scene,path,true))throw new IOException("Не вдалося зберегти копію");
        lastSave=Now;changedSinceSave=false;return path;
    }
    static void Send(Wire.Link link,Packet p){link.Send(JsonUtility.ToJson(p));}
    void Broadcast(Packet p,Wire.Link except=null){
        var json=JsonUtility.ToJson(p);
        foreach(var l in guests)if(l!=except)l.Send(json);
    }
    internal void Submit(Packet p){
        if(!Ready)return;
        if(host)Route(null,p);
        else{
            if(p.type=="state"){
                p.revision=++sent;
                foreach(var n in p.nodes)pending[n.id]=sent;
            }
            Send(server,p);
        }
    }
    void Admit(Wire.Link l,Packet hello){
        if(hello.type!="hello"||hello.key!=code||hello.text!=Application.unityVersion){Log("Відмовлено у вході. Перевір запрошення й версію Unity.");l.Close();return;}
        Scan(true);
        var path=SaveCopy();
        var bytes=File.ReadAllBytes(path);
        if(bytes.Length>32*1024*1024){Log("Сцена більша за 32 МіБ");l.Close();return;}
        l.name=Clean(hello.nick,28);
        var ids=mirror.Map();
        l.ready=true;guests.Add(l);
        Send(l,new Packet{type="welcome",who=l.id,data=Convert.ToBase64String(bytes),ids=ids,text=mirror.scene.name});
        foreach(var p in people.Values)Send(l,p);
        foreach(var kv in locks)Send(l,new Packet{type="lock",selected=kv.Key,who=kv.Value});
        Send(l,new Packet{type="pad",text=script,asset=scriptName,who=writer,revision=version});
        Notice(l.name+" приєднався");
        lastPresence=0;
    }
    void Welcome(Packet p){
        var current=SceneManager.GetActiveScene();
        if(current.isDirty||SceneManager.sceneCount!=1)throw new Exception("Збережи відкриту сцену перед входом");
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets","TogetherSessions");
        var path=Folder+"/Guest_"+Guid.NewGuid().ToString("N")+".unity";
        File.WriteAllBytes(path,Convert.FromBase64String(p.data));
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var s=EditorSceneManager.OpenScene(path,OpenSceneMode.Single);
        mirror=new SceneMirror(s);mirror.Map(p.ids);
        self=p.who;status="У кімнаті";lastSave=Now;server.ready=true;
        Log("Відкрито копію сцени "+p.text);
    }
    void Notice(string text){
        var p=new Packet{type="notice",text=text};Receive(p);Broadcast(p);
    }
    void Drop(string who){
        people.Remove(who);
        foreach(var k in locks.Where(k=>k.Value==who).Select(k=>k.Key).ToArray()){
            locks.Remove(k);protectedState.Remove(k);
        }
        if(writer==who)writer="";
    }
    void Route(Wire.Link from,Packet p){
        p.who=from==null?self:from.id;p.nick=from==null?nick:from.name;
        switch(p.type){
            case "state":
                if(p.nodes==null)return;
                p.key=null;
                var blocked=p.nodes.Where(n=>locks.TryGetValue(n.id,out var holder)&&holder!=p.who).ToArray();
                if(blocked.Length>0){
                    var restore=blocked.Where(n=>protectedState.ContainsKey(n.id)).Select(n=>JsonUtility.FromJson<Node>(protectedState[n.id])).ToArray();
                    var fix=new Packet{type="state",nodes=restore,who=p.who,revision=p.revision,key="restore"};
                    if(from!=null){Send(from,fix);Send(from,new Packet{type="notice",text="Об’єкт заблоковано іншим учасником"});}
                    else {Receive(fix);Log("Об’єкт заблоковано");}
                    p.nodes=p.nodes.Except(blocked).ToArray();
                }
                if(p.nodes.Length==0)return;
                if(from!=null)Receive(p);
                foreach(var n in p.nodes)if(locks.ContainsKey(n.id)){
                    if(n.deleted){locks.Remove(n.id);protectedState.Remove(n.id);Broadcast(new Packet{type="unlock",selected=n.id});}
                    else protectedState[n.id]=JsonUtility.ToJson(n);
                }
                Broadcast(p);return;
            case "lock":
                if(!mirror.cache.TryGetValue(p.selected,out var state)||locks.ContainsKey(p.selected))return;
                protectedState[p.selected]=state;break;
            case "unlock":
                if(!locks.TryGetValue(p.selected,out var owner)||owner!=p.who)return;
                protectedState.Remove(p.selected);break;
            case "presence":break;
            case "chat":p.text=Clean(p.text,500);break;
            case "file":if(!Files.Valid(p))return;break;
            case "play":if(from!=null)return;break;
            case "claim":
                p.key=null;
                if(writer!=""&&writer!=p.who)return;
                p.type="pad";p.text=script;p.asset=scriptName;p.revision=++version;break;
            case "release":
                p.key=null;
                if(writer!=p.who)return;
                p.type="pad";p.who="";p.text=script;p.asset=scriptName;p.revision=++version;break;
            case "pad":
                if(writer!=p.who||p.text==null||p.text.Length>250000)return;
                p.asset=Path.GetFileName(p.asset);p.revision=++version;break;
            default:return;
        }
        if(p.type!="file"||from!=null)Receive(p);
        Broadcast(p,p.type=="file"||p.type=="presence"||p.type=="pad"&&p.who!=""&&writer==p.who&&from!=null&&p.key=="edit"?from:null);
    }
    void Receive(Packet p){
        switch(p.type){
            case "state":
                changedSinceSave=true;
                if(!host){
                    var apply=new List<Node>();
                    foreach(var n in p.nodes){
                        if(pending.TryGetValue(n.id,out int seq)){
                            if(p.who!=self||p.revision<seq)continue;
                            pending.Remove(n.id);
                            if(p.key!="restore")continue;
                        }
                        apply.Add(n);
                    }
                    if(apply.Count>0)mirror.Apply(apply.ToArray());
                }else mirror.Apply(p.nodes);
                break;
            case "notice":Log(p.text);break;
            case "chat":Log(p.nick+"  ›  "+p.text);break;
            case "presence":people[p.who]=p;SceneView.RepaintAll();return;
            case "lock":locks[p.selected]=p.who;break;
            case "unlock":locks.Remove(p.selected);break;
            case "leave":Drop(p.who);break;
            case "file":
                if(Files.Valid(p)&&inbox.Count<12&&inbox.Sum(x=>x.data.Length)+p.data.Length<64000000){
                    inbox.Add(p);Log(p.nick+" надіслав "+p.asset);
                }
                break;
            case "play":playRequest=true;Log("Хост запрошує почати Play");break;
            case "pad":script=p.text;scriptName=p.asset;version=p.revision;writer=p.who??"";break;
        }
        changed?.Invoke();
    }
    void Scan(bool full){
        var changes=mirror.Diff(dirtyTree,full);dirtyTree=false;
        if(changes.Count>0)changedSinceSave=true;
        if(changes.Count>0)Submit(new Packet{type="state",nodes=changes.ToArray()});
        if(full)lastFull=Now;
        lastScan=Now;
    }
    internal void Update(){
        if(Ready&&(!mirror.scene.IsValid()||!mirror.scene.isLoaded||SceneManager.GetActiveScene()!=mirror.scene||SceneManager.sceneCount!=1))
            throw new Exception("Сцену змінено. Сеанс завершено.");
        if(Ready&&PrefabStageUtility.GetCurrentPrefabStage()!=null)throw new Exception("Закрий Prefab Mode і підключись знову.");
        if(Ready&&Now-lastScan>.11)Scan(Now-lastFull>Math.Max(3,mirror.objects.Count/500.0));
        for(int i=0;i<80&&net.Next(out var e);i++){
            var l=e.link;
            if(e.error!=null){
                if(!host||l==null)throw new Exception(e.error);
                if(guests.Remove(l)){
                    Drop(l.id);Broadcast(new Packet{type="leave",who=l.id});Notice(l.name+" вийшов");
                }
                continue;
            }
            if(e.json==null){
                if(!host){server=l;Send(l,new Packet{type="hello",key=code,nick=nick,text=Application.unityVersion});}
                continue;
            }
            var packet=JsonUtility.FromJson<Packet>(e.json);
            if(host){
                if(!l.ready)Admit(l,packet);
                else if(guests.Contains(l))Route(l,packet);
            }
            else if(!Ready){if(packet.type!="welcome")throw new Exception("Invalid room");Welcome(packet);}
            else if(packet.type!="presence"||packet.who!=self)Receive(packet);
        }
        if(!Ready)return;
        if(Now-lastPresence>.24){
            var view=SceneView.lastActiveSceneView;
            var cam=view&&view.camera?view.camera.transform:null;
            var p=new Packet{type="presence",selected=mirror.Id(Selection.activeGameObject),eye=cam?cam.position:Vector3.zero,
                look=cam?cam.rotation:Quaternion.identity,point=point,cursor=Now-cursorAt<2,who=self,nick=nick};
            people[self]=p;Submit(p);lastPresence=Now;
        }
        if(autoSave&&Now-lastSave>180){
            if(mirror.scene.isDirty&&changedSinceSave){
                Log("Копія  ·  "+SaveCopy());
            }
            lastSave=Now;
        }
    }
}
}
