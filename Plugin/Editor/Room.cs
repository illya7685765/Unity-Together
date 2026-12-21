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
    public DraftEdit[] edits;
    public Vector3 eye,point;
    public Quaternion look;
    public bool cursor;
    public int revision;
}
internal sealed class Room : IDisposable {
    internal Wire net=new Wire();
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
    string address;
    int port,retries;
    double retryAt;
    bool reconnecting,disconnected,awaitingDraft;
    Dictionary<string,string> draftBaseline;
    internal readonly List<DraftProposal> proposals=new List<DraftProposal>();
    internal bool InDraft=>draftBaseline!=null;
    internal bool AwaitingDraft=>awaitingDraft;
    internal bool CanReconnect=>!host&&mirror!=null&&!reconnecting;
    internal const string Protocol="UT2";
    internal sealed class DraftProposal {
        internal string name;
        internal List<DraftEdit> edits;
    }
    readonly Dictionary<string,string> protectedState=new Dictionary<string,string>();
    const string Folder="Assets/TogetherSessions";
    internal static double Now=>EditorApplication.timeSinceStartup;
    internal bool Ready=>mirror!=null&&!reconnecting&&!disconnected;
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
        net.Listen(address,port);SaveCopy();status="Hosting";Log("Room created.");
    }
    internal void Join(string invite){
        var a=(invite??"").Trim().Split('|');
        if(a.Length==4&&a[0]=="UT1")throw new Exception("This invite is for 0.1. Both editors need the same Unity Together version.");
        if(a.Length!=4||a[0]!=Protocol||!Guid.TryParseExact(a[3],"N",out _)||
            !IPAddress.TryParse(a[1],out var ip)||!int.TryParse(a[2],out port)||port<1||port>65535)
            throw new Exception("Invalid invite. Ask the host for a fresh copy.");
        address=ip.ToString();code=a[3];status="Connecting…";net.Connect(address,port);
    }
    internal void Reconnect(){
        if(!CanReconnect)return;
        retries=3;
        StartReconnect();
    }
    void StartReconnect(){
        if(retries>0)retries--;
        reconnecting=true;disconnected=false;awaitingDraft=false;
        status="Reconnecting…";net.Dispose();net=new Wire();server=null;
        net.Connect(address,port);changed?.Invoke();
    }
    void Lost(string message){
        reconnecting=false;disconnected=true;awaitingDraft=false;
        people.Clear();locks.Clear();pending.Clear();playRequest=false;
        if(InDraft)retries=0;
        retryAt=Now+2;
        status="Disconnected";Log(message);
    }
    internal void BeginDraft(){
        if(host||!Ready||InDraft)return;
        Scan(true);
        if(pending.Count!=0)throw new Exception("Wait for synchronization to finish, then try again.");
        draftBaseline=new Dictionary<string,string>(mirror.cache);
        status="Draft · local only";Log("Draft edits are private until you submit them.");
    }
    internal void SubmitDraft(){
        if(!Ready||!InDraft||awaitingDraft)return;
        var edits=DraftEdit.Build(mirror,draftBaseline,out var skipped);
        if(edits.Count==0)throw new Exception("No supported changes to submit.");
        if(edits.Count>200)throw new Exception("The draft is too large. Submit no more than 200 changes at once.");
        var p=new Packet{type="draft",edits=edits.ToArray()};
        var json=JsonUtility.ToJson(p);
        if(json.Length>500000||edits.Any(e=>!DraftEdit.Valid(e)))throw new Exception("The draft contains objects that are too large or unsupported.");
        Send(server,p);awaitingDraft=true;
        if(skipped>0)Log("Unsupported changes skipped: "+skipped);
        Log("Draft sent. Waiting for the host to acknowledge it.");
    }
    internal string DraftBlock(DraftEdit e){
        var current=DraftEdit.Read(mirror.cache.TryGetValue(e.Id,out var json)?json:null);
        if(locks.ContainsKey(e.Id))return "This object is locked.";
        if(e.before==null&&current!=null)return "This object already exists in the scene.";
        if(e.before!=null&&current==null)return "This object was already deleted.";
        if(e.after==null&&!DraftEdit.Leaf(mirror,e.Id))return "Remove the child objects first.";
        if(e.before!=null&&current!=null&&(current.parent??"")!=(e.before.parent??""))return "The parent object has changed.";
        return null;
    }
    internal bool DraftConflict(DraftEdit e){
        if(e.before==null||!mirror.cache.TryGetValue(e.Id,out var json))return false;
        var current=DraftEdit.Read(json);
        return e.after==null?!DraftEdit.SameObject(current,e.before):!DraftEdit.SameFields(current,e.before);
    }
    internal void ApplyDraft(DraftProposal proposal,DraftEdit edit,bool replace){
        if(!host||!proposals.Contains(proposal)||!proposal.edits.Contains(edit))return;
        Scan(true);
        var blocked=DraftBlock(edit);
        if(blocked!=null)throw new Exception(blocked);
        if(!replace&&DraftConflict(edit))throw new Exception("The host changed this object. Choose which version to keep.");
        Node n;
        if(edit.after==null)n=new Node{id=edit.Id,deleted=true};
        else if(edit.before==null){
            n=DraftEdit.Copy(edit.after);n.index=mirror.scene.GetRootGameObjects().Length;
        }else{
            n=DraftEdit.Read(mirror.cache[edit.Id]);
            n.label=edit.after.label;n.position=edit.after.position;n.rotation=edit.after.rotation;n.scale=edit.after.scale;
        }
        SaveCopy(); // Recovery point, including before any destructive approval.
        var state=new Packet{type="state",nodes=new[]{n}};
        Receive(state);Route(null,state);
        DismissDraft(proposal,edit);
        Log("Accepted: "+edit.Label);
    }
    internal void DismissDraft(DraftProposal proposal,DraftEdit edit){
        proposal.edits.Remove(edit);if(proposal.edits.Count==0)proposals.Remove(proposal);changed?.Invoke();
    }
    public void Dispose(){net.Dispose();}
    internal string SaveCopy(){
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets","TogetherSessions");
        var path=Folder+"/Snapshot_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,6)+".unity";
        if(!EditorSceneManager.SaveScene(mirror.scene,path,true))throw new IOException("Could not save a scene copy.");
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
            if(InDraft&&p.type!="presence"&&p.type!="chat")return;
            if(p.type=="state"){
                p.revision=++sent;
                foreach(var n in p.nodes)pending[n.id]=sent;
            }
            Send(server,p);
        }
    }
    void Admit(Wire.Link l,Packet hello){
        if(hello.type!="hello"||hello.key!=code){l.Close();return;}
        if(hello.text!=Application.unityVersion||hello.revision!=2){
            Send(l,new Packet{type="reject",text="Host is using Unity "+Application.unityVersion+
                " with Unity Together 0.2. Both editors need matching versions."});return;
        }
        Scan(true);
        var path=SaveCopy();
        var bytes=File.ReadAllBytes(path);
        if(bytes.Length>32*1024*1024){Log("The scene exceeds 32 MiB.");l.Close();return;}
        l.name=Clean(hello.nick,28);
        var ids=mirror.Map();
        l.ready=true;guests.Add(l);
        Send(l,new Packet{type="welcome",who=l.id,data=Convert.ToBase64String(bytes),ids=ids,text=mirror.scene.name});
        foreach(var p in people.Values)Send(l,p);
        foreach(var kv in locks)Send(l,new Packet{type="lock",selected=kv.Key,who=kv.Value});
        Send(l,new Packet{type="pad",text=script,asset=scriptName,who=writer,revision=version});
        Notice(l.name+" joined.");
        lastPresence=0;
    }
    void Welcome(Packet p){
        var current=SceneManager.GetActiveScene();
        if(SceneManager.sceneCount!=1)throw new Exception("Keep exactly one scene open.");
        if(reconnecting){
            if(mirror==null||current!=mirror.scene)throw new Exception("Open the previous scene copy to resume this session.");
            if(current.isDirty||InDraft){var saved=SaveCopy();Log("Previous local copy: "+saved);}
        }else if(current.isDirty)throw new Exception("Save the open scene before joining.");
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets","TogetherSessions");
        var path=Folder+"/Guest_"+Guid.NewGuid().ToString("N")+".unity";
        File.WriteAllBytes(path,Convert.FromBase64String(p.data));
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var s=EditorSceneManager.OpenScene(path,OpenSceneMode.Single);
        mirror=new SceneMirror(s);mirror.Map(p.ids);
        self=p.who;status=reconnecting?"Reconnected":"Connected";lastSave=Now;server.ready=true;
        reconnecting=false;disconnected=false;retries=3;draftBaseline=null;awaitingDraft=false;
        pending.Clear();people.Clear();locks.Clear();inbox.Clear();playRequest=false;writer="";sent=0;
        lastScan=lastFull=lastPresence=0;dirtyTree=true;
        Log("Opened a copy of "+p.text);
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
                    if(from!=null){Send(from,fix);Send(from,new Packet{type="notice",text="Another participant locked this object."});}
                    else {Receive(fix);Log("This object is locked.");}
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
            case "draft":
                if(from==null)return;
                if(p.edits==null||p.edits.Length==0||p.edits.Length>200||proposals.Count>=8
                    ||p.edits.Any(e=>!DraftEdit.Valid(e))||p.edits.Select(e=>e.Id).Distinct().Count()!=p.edits.Length){
                    Send(from,new Packet{type="draft-error",text="Could not queue the draft. Wait for the host to review the other submissions and try again."});return;
                }
                proposals.Add(new DraftProposal{name=from.name,edits=p.edits.ToList()});
                Send(from,new Packet{type="draft-ok"});
                Log(from.name+" submitted a draft: "+p.edits.Length+" changes");return;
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
            case "draft-ok":
                if(!host&&InDraft&&awaitingDraft){awaitingDraft=false;Log("The host received your draft.");Reconnect();}
                break;
            case "draft-error":
                if(!host&&InDraft){awaitingDraft=false;Log(p.text);}
                break;
            case "state":
                if(!host&&InDraft)break;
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
                    inbox.Add(p);Log(p.nick+" sent "+p.asset);
                }
                break;
            case "play":playRequest=true;Log("The host invited you to enter Play mode.");break;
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
            throw new Exception("The scene changed. The session has ended.");
        if(Ready&&PrefabStageUtility.GetCurrentPrefabStage()!=null)throw new Exception("Exit Prefab Mode and reconnect.");
        if(disconnected&&retries>0&&Now>=retryAt)StartReconnect();
        if(Ready&&!InDraft&&Now-lastScan>.11)Scan(Now-lastFull>Math.Max(3,mirror.objects.Count/500.0));
        for(int i=0;i<80&&net.Next(out var e);i++){
            var l=e.link;
            if(e.error!=null){
                if(!host){
                    if(mirror==null)throw new Exception("Could not reach the host. Check the room, network, or invitation. "+e.error);
                    Lost(e.error);return;
                }
                if(l==null)throw new Exception(e.error);
                if(guests.Remove(l)){
                    Drop(l.id);Broadcast(new Packet{type="leave",who=l.id});Notice(l.name+" left.");
                }
                continue;
            }
            if(e.json==null){
                if(!host){server=l;Send(l,new Packet{type="hello",key=code,nick=nick,text=Application.unityVersion,revision=2});}
                continue;
            }
            var packet=JsonUtility.FromJson<Packet>(e.json);
            if(host){
                if(!l.ready)Admit(l,packet);
                else if(guests.Contains(l))Route(l,packet);
            }
            else if(!Ready){
                if(packet.type=="reject"){
                    l.Close();
                    if(mirror==null)throw new Exception(packet.text);
                    retries=0;Lost(packet.text);return;
                }
                if(packet.type!="welcome")throw new Exception("Unexpected response from the room.");
                try{Welcome(packet);}
                catch(Exception ex) when(reconnecting){l.Close();retries=0;Lost(ex.Message);return;}
            }else if(packet.type!="presence"||packet.who!=self){
                Receive(packet);
                if(reconnecting)return; // Remaining events belong to the discarded connection.
            }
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
                Log("Snapshot  ·  "+SaveCopy());
            }
            lastSave=Now;
        }
    }
}
}
