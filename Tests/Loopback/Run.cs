using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Globalization;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;

namespace TogetherStudio {
internal static class Run {
    static Room host,guest;
    static Scene local,remote;
    static int passed;
    static readonly List<string> frames=new List<string>();
    static void Assert(bool ok,string name){
        if(!ok)throw new Exception("FAIL "+name);
        Console.WriteLine("PASS "+name);passed++;
    }
    static void Tick(Room r,ref Scene s){
        SceneManager.active=s;r.Update();s=SceneManager.active;
    }
    static void Until(Func<bool> check,string label){
        var timer=Stopwatch.StartNew();
        do{
            Tick(host,ref local);
            if(guest!=null)Tick(guest,ref remote);
            if(check())return;
            Thread.Sleep(2);
        }while(timer.ElapsedMilliseconds<4500);
        throw new TimeoutException(label);
    }
    static void Step(){
        EditorApplication.timeSinceStartup+=.125;
        Until(()=>true,"tick");
    }
    static GameObject Cube(string name,float x){
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name=name;g.transform.localPosition=new Vector3(x,.5f,0);return g;
    }
    static string P(Vector3 v)=>FormattableString.Invariant($"{v.x:F4},{v.y:F4},{v.z:F4}");
    static Vector3 At(Room r,string id)=>r.mirror.Get(id).transform.localPosition;
    static string blue,orange;
    static void Frame(int actor,Vector3 pos){
        var r=actor==1?host:guest;
        string id=actor==1?blue:orange;
        r.mirror.Get(id).transform.localPosition=pos;
        Step();
        Until(()=>At(host,id).Equals(pos)&&At(guest,id).Equals(pos),"peer lag in frame "+frames.Count);
        var left=P(At(host,blue))+","+P(At(host,orange));
        var right=P(At(guest,blue))+","+P(At(guest,orange));
        if(left!=right)throw new Exception("State diverged at frame "+frames.Count);
        frames.Add($"{frames.Count},{actor},{left},{right}");
    }
    static void Drag(int actor,bool reverse){
        var r=actor==1?host:guest;
        string id=actor==1?blue:orange;
        r.Submit(new Packet{type="lock",selected=id});
        Until(()=>host.locks.ContainsKey(id)&&guest.locks.ContainsKey(id),"lock");
        for(int i=0;i<22;i++){
            double t=Math.Clamp((i-2)/16.0,0,1);if(reverse)t=1-t;
            double ease=t*t*(3-2*t);
            float x=(float)((actor==1?-2.5:2.5)*(1-ease));
            float y=actor==1?.5f:(float)(.5+Math.Min(t*3,1)+.5*Math.Sin(Math.PI*t));
            // Lift vertically before moving the second block over the first.
            if(actor==2){
                double m=Math.Clamp((t-.22)/.63,0,1);
                x=(float)(2.5*(1-m*m*(3-2*m)));
            }
            Frame(actor,new Vector3(x,y,0));
        }
        r.Submit(new Packet{type="unlock",selected=id});
        Until(()=>!host.locks.ContainsKey(id)&&!guest.locks.ContainsKey(id),"unlock");
    }
    static void Test(){
        Check.Run();Assert(true,"SceneMirror spawn, parent, scale, delete on doubles");
        local=SceneManager.active=new Scene();
        remote=new Scene();
        var b=Cube("Cobalt",-2.5f);var o=Cube("Amber",2.5f);
        using var probe=new TcpListener(IPAddress.Loopback,0);
        probe.Start();int port=((IPEndPoint)probe.LocalEndpoint).Port;probe.Stop();
        using var h=new Room("A");host=h;h.Start(IPAddress.Loopback,port);
        blue=h.mirror.Id(b);orange=h.mirror.Id(o);
        string prefix=Room.Protocol+"|127.0.0.1|"+port+"|";
        using(var bad=new Room("Invalid")){
            guest=bad;bad.Join(prefix+new string('f',32));bool rejected=false;
            try{Until(()=>bad.Ready,"bad invite");}
            catch(Exception e)when(e.Message.Contains("Connection closed")||e.Message.Contains("reset")||e.Message.Contains("примусово")){rejected=true;}
            Assert(rejected&&!bad.Ready&&h.guests.Count==0,"wrong invite rejected");
        }
        using var g=new Room("B");guest=g;g.Join(prefix+h.code);
        Until(()=>g.Ready&&g.mirror.objects.Count==2,"join");
        Assert(g.mirror.Get(blue)!=b&&At(g,blue).Equals(At(h,blue)),"snapshot opened as separate scene with shared IDs");
        Step();Step();Until(()=>h.people.Count==2&&g.people.Count==2,"presence");
        Assert(true,"presence in both rooms");
        g.Submit(new Packet{type="chat",text="Привіт ✦"});
        Until(()=>h.log.Any(s=>s.Contains("Привіт"))&&g.log.Any(s=>s.Contains("Привіт")),"chat");
        Assert(true,"Unicode chat echoed");
        h.Submit(new Packet{type="lock",selected=blue});
        Until(()=>g.locks.ContainsKey(blue),"lock propagation");
        g.mirror.Get(blue).transform.localPosition=Vector3.one*99;
        Step();Until(()=>At(g,blue).Equals(At(h,blue)),"rollback");
        Assert(At(h,blue).x==-2.5f,"locked edit rolled back on guest");
        h.Submit(new Packet{type="unlock",selected=blue});
        Until(()=>!g.locks.ContainsKey(blue),"unlock");
        Drag(1,false);Drag(2,false);Drag(2,true);Drag(1,true);
        Assert(frames.Count==88&&At(g,blue).x==-2.5f&&At(h,orange).x==2.5f,"88 paired cube samples, host and guest drags, stack and return");
        SceneManager.active=remote;
        var extra=Cube("Extra",4);guest.dirtyTree=true;
        Step();var extraId=g.mirror.Id(extra);
        Until(()=>h.mirror.Get(extraId)!=null,"create from guest");
        Assert(h.mirror.Get(extraId).GetComponent<MeshFilter>().sharedMesh!=null,"guest created cube with mesh");
        extra.name="Перевірка";extra.SetActive(false);extra.layer=3;
        extra.GetComponent<BoxCollider>().size=Vector3.one*4;
        extra.transform.localRotation=new Quaternion{y=1};extra.transform.localScale=Vector3.one*2;
        Step();Until(()=>h.mirror.Get(extraId).name==extra.name,"edit");
        var copy=h.mirror.Get(extraId);
        Assert(copy.layer==3&&!copy.activeSelf&&copy.GetComponent<BoxCollider>().size.x==4&&copy.transform.localRotation.y==1&&copy.transform.localScale.x==2,"Inspector fields, rotation, scale, name, active state");
        extra.transform.SetParent(g.mirror.Get(orange).transform);g.dirtyTree=true;
        Step();Until(()=>copy.transform.parent==o.transform,"reparent");
        Assert(true,"hierarchy reparent");
        UnityEngine.Object.DestroyImmediate(extra);g.dirtyTree=true;
        Step();Until(()=>h.mirror.Get(extraId)==null,"delete");
        Assert(true,"guest delete");
        g.Submit(new Packet{type="claim"});Until(()=>g.writer==g.self,"pad claim");
        h.Submit(new Packet{type="claim"});
        Assert(h.writer==g.self,"single code writer");
        g.Submit(new Packet{type="pad",text="class Example {}",asset="Example.cs"});
        Until(()=>h.script=="class Example {}"&&g.script==h.script,"draft sync");
        g.Submit(new Packet{type="release"});Until(()=>h.writer==""&&g.writer=="","release");
        Assert(true,"draft sync and release");
        var file=new Packet{type="file",asset="demo.txt",meta=Guid.NewGuid().ToString("N"),data=Convert.ToBase64String(new byte[]{5,7,9})};
        g.Submit(file);Until(()=>h.inbox.Count==1,"file inbox");
        const string path="Assets/TogetherInbox/demo.txt";
        Assert(!File.Exists(path),"file waits for approval");
        Files.Accept(h.inbox[0]);
        Assert(File.ReadAllBytes(path).SequenceEqual(new byte[]{5,7,9})&&File.ReadAllText(path+".meta").Contains(file.meta),"file and meta saved");
        bool refused=false;try{Files.Accept(file);}catch{refused=true;}
        Assert(refused,"no overwrite");
        file.asset="../demo.txt";Assert(!Files.Valid(file),"path outside inbox rejected");
        file.asset="demo.cs";Assert(!Files.Valid(file),"script file rejected");
        h.Submit(new Packet{type="play"});Until(()=>g.playRequest,"play");
        Assert(g.playRequest,"play invitation");
        var count=Directory.GetFiles("Assets/TogetherSessions","Snapshot*").Length;
        EditorApplication.timeSinceStartup+=181;Step();
        Assert(Directory.GetFiles("Assets/TogetherSessions","Snapshot*").Length>count,"checkpoint timer");
        SceneManager.active=remote;g.BeginDraft();
        Assert(g.InDraft,"guest starts a local-only draft");
        var oldBlue=At(h,blue);
        g.mirror.Get(blue).transform.localPosition=new Vector3(10,2,3);
        UnityEngine.Object.DestroyImmediate(g.mirror.Get(orange));
        var draftCube=Cube("Draft Wall",8);
        Step();Step();
        Assert(At(h,blue).Equals(oldBlue)&&h.mirror.Get(orange)!=null&&
            h.mirror.objects.Values.All(x=>x.name!="Draft Wall"),"draft edits, creation and deletion stay local");
        SceneManager.active=local;b.transform.localPosition=new Vector3(12,0,0);Step();
        Assert(At(g,blue).x==10,"remote state does not overwrite draft");
        SceneManager.active=remote;g.SubmitDraft();
        Until(()=>h.proposals.Count==1&&g.Ready&&!g.InDraft,"submit and return to host snapshot");
        var proposal=h.proposals.Single();
        Assert(proposal.edits.Count==3&&At(g,blue).x==12&&g.mirror.Get(orange)!=null,
            "three proposed edits; guest received a fresh scene");
        var move=proposal.edits.Single(x=>x.Id==blue);
        var deletion=proposal.edits.Single(x=>x.Id==orange);
        var addition=proposal.edits.Single(x=>x.before==null);
        Assert(h.DraftConflict(move),"host edit is detected as conflict");
        SceneManager.active=local;
        bool needsChoice=false;
        try{h.ApplyDraft(proposal,move,false);}catch(Exception){needsChoice=true;}
        Assert(needsChoice&&At(h,blue).x==12,"conflict cannot overwrite silently");
        h.ApplyDraft(proposal,addition,false);
        Until(()=>g.mirror.Get(addition.Id)!=null,"approved cube replicated");
        Assert(g.mirror.Get(addition.Id).GetComponent<MeshFilter>().sharedMesh!=null&&h.mirror.Get(orange)!=null,
            "selective acceptance imports draft cube but not deletion");
        SceneManager.active=local;h.ApplyDraft(proposal,move,true);
        Until(()=>At(g,blue).x==10,"explicit conflict decision replicated");
        SceneManager.active=local;h.ApplyDraft(proposal,deletion,false);
        Until(()=>g.mirror.Get(orange)==null&&h.proposals.Count==0,"explicit deletion");
        Assert(h.mirror.Get(orange)==null,"approved deletion resolves proposal");
        var firstGuestId=g.self;
        g.net.Dispose();
        Until(()=>!g.Ready&&h.guests.Count==0,"transport closed");
        SceneManager.active=local;b.transform.localPosition=new Vector3(15,0,0);
        Step();EditorApplication.timeSinceStartup+=2.1;Step();
        Until(()=>g.Ready&&g.self!=firstGuestId&&At(g,blue).x==15,"automatic rejoin from host snapshot");
        Assert(g.mirror.Get(addition.Id)!=null&&g.mirror.Get(orange)==null&&h.guests.Count==1,
            "reconnect keeps approved objects, misses no host edit and creates no duplicate peers");
        g.Submit(new Packet{type="lock",selected=blue});
        Until(()=>h.locks.ContainsKey(blue),"guest lock");
        guest=null;g.Dispose();Until(()=>h.guests.Count==0,"disconnect");
        Assert(!h.locks.ContainsKey(blue)&&h.people.Count==1,"disconnect releases lock and presence");
    }
    static void Main(string[] args){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        var start=Directory.GetCurrentDirectory();
        var temp=Directory.CreateTempSubdirectory("TogetherFixture-");
        try{Directory.SetCurrentDirectory(temp.FullName);Test();}
        finally{Directory.SetCurrentDirectory(start);temp.Delete(true);}
        if(args.Length==1)File.WriteAllLines(args[0],new[]{"frame,actor,hostBlueX,hostBlueY,hostBlueZ,hostAmberX,hostAmberY,hostAmberZ,guestBlueX,guestBlueY,guestBlueZ,guestAmberX,guestAmberY,guestAmberZ"}.Concat(frames));
        Console.WriteLine(passed+" checks passed with editor doubles.");
    }
}
}
