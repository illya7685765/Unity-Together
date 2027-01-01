using System;
using System.Linq;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TogetherStudio {
public sealed class TogetherWindow:EditorWindow {
    Room room;
    DraftEdit preview;
    string nick,invite="",error="",message="",share="";
    int port=47831,ip,tab;
    string[] addresses;
    Vector2 scroll,chatScroll,padScroll;
    bool show=true;
    static readonly Color shell=Rgb(0x141519),surface=Rgb(0x202228),rule=Rgb(0x333640),
        textColor=Rgb(0xf0f2f7),subtle=Rgb(0xa8adbb),accent=Rgb(0x5269dd),mark=Rgb(0x9baaff),online=Rgb(0x79d6aa);
    static readonly Color[] avatarColors={Rgb(0x86a0ff),Rgb(0x79d6aa),Rgb(0xe6a97a),Rgb(0xc49bef),Rgb(0xf0a7c8)};
    const string Release="0.3.0";
    static Color Rgb(int hex)=>new Color32((byte)(hex>>16),(byte)(hex>>8),(byte)hex,255);
    readonly System.Collections.Generic.List<Texture2D> surfaces=new System.Collections.Generic.List<Texture2D>();
    GUIStyle primary,secondary,tabStyle,field,popup,codeField,notice,warning,section,label,detail,row,title,avatarLetter;
    Texture2D Fill(Color fill,Color border){
        var t=new Texture2D(3,3,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        for(int y=0;y<3;y++)for(int x=0;x<3;x++)t.SetPixel(x,y,x==1&&y==1?fill:border);
        t.Apply(false,true);surfaces.Add(t);return t;
    }
    void Paint(GUIStyleState state,Color fill,Color border,Color ink){
        state.background=Fill(fill,border);state.textColor=ink;
    }
    GUIStyle Control(GUIStyle template,Color fill,Color hover,Color pressed,Color edge){
        var style=new GUIStyle(template){
            border=new RectOffset(1,1,1,1),padding=new RectOffset(10,10,0,0),
            margin=new RectOffset(0,0,2,2),fontSize=12,alignment=TextAnchor.MiddleCenter
        };
        Paint(style.normal,fill,edge,textColor);
        Paint(style.hover,hover,edge,textColor);
        Paint(style.active,pressed,edge,textColor);
        Paint(style.focused,fill,mark,textColor);
        Paint(style.onNormal,pressed,mark,textColor);
        Paint(style.onHover,hover,mark,textColor);
        Paint(style.onActive,pressed,mark,textColor);
        Paint(style.onFocused,pressed,mark,textColor);
        return style;
    }
    GUIStyle Ink(GUIStyle basis,int size,Color ink){
        var result=new GUIStyle(basis){fontSize=size,normal={textColor=ink}};
        return result;
    }
    void Styles(){
        if(primary!=null)return;
        primary=Control(GUI.skin.button,accent,Rgb(0x647cf0),Rgb(0x4053b8),accent);
        secondary=Control(GUI.skin.button,surface,Rgb(0x292c35),Rgb(0x141519),rule);
        tabStyle=Control(GUI.skin.button,shell,surface,accent,rule);
        tabStyle.padding=new RectOffset(4,4,0,0);
        tabStyle.margin=new RectOffset(0,0,0,0);
        field=Control(EditorStyles.textField,Rgb(0x191b20),Rgb(0x292c35),shell,rule);
        field.alignment=TextAnchor.MiddleLeft;field.padding=new RectOffset(7,7,2,2);
        field.margin=new RectOffset(0,0,3,3);
        popup=new GUIStyle(field){padding=new RectOffset(7,24,2,2)};
        codeField=new GUIStyle(field){alignment=TextAnchor.UpperLeft,padding=new RectOffset(9,9,7,7),wordWrap=true};
        title=Ink(EditorStyles.boldLabel,25,textColor);
        section=Ink(EditorStyles.boldLabel,14,textColor);
        label=Ink(EditorStyles.label,12,textColor);
        avatarLetter=new GUIStyle(label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,normal={textColor=shell}};
        detail=Ink(EditorStyles.miniLabel,11,subtle);
        row=new GUIStyle{padding=new RectOffset(0,0,5,5),margin=new RectOffset(0,0,2,2)};
        notice=Ink(EditorStyles.wordWrappedLabel,12,subtle);notice.padding=new RectOffset(10,10,7,7);
        notice.border=new RectOffset(1,1,1,1);Paint(notice.normal,surface,rule,subtle);
        warning=new GUIStyle(notice);Paint(warning.normal,Rgb(0x352b22),Rgb(0x9a724a),textColor);
    }
    [MenuItem("Tools/Unity Together")]
    public static void Open(){
        var w=GetWindow<TogetherWindow>("Together");
        w.minSize=new Vector2(400,460);w.Show();
    }
    void OnEnable(){
        nick=EditorPrefs.GetString("Together.Nick","Builder");
        Addresses();
        EditorApplication.update+=Tick;
        EditorApplication.hierarchyChanged+=Tree;
        EditorApplication.playModeStateChanged+=Play;
        SceneView.duringSceneGui+=Overlay;
        wantsMouseMove=true;
    }
    void Addresses(){
        addresses=NetworkInterface.GetAllNetworkInterfaces().Where(a=>a.OperationalStatus==OperationalStatus.Up)
            .SelectMany(a=>a.GetIPProperties().UnicastAddresses).Select(a=>a.Address)
            .Where(a=>a.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork)
            .Select(a=>a.ToString()).Where(a=>a.StartsWith("10.")||a.StartsWith("192.168.")||
                (a.StartsWith("172.")&&int.Parse(a.Split('.')[1])>=16&&int.Parse(a.Split('.')[1])<=31)||
                (a.StartsWith("100.")&&int.Parse(a.Split('.')[1])>=64&&int.Parse(a.Split('.')[1])<=127)||
                a.StartsWith("26.")).Append("127.0.0.1").Distinct().ToArray();
        ip=0;
    }
    void OnDisable(){
        EditorApplication.update-=Tick;EditorApplication.hierarchyChanged-=Tree;
        EditorApplication.playModeStateChanged-=Play;SceneView.duringSceneGui-=Overlay;Stop();
        foreach(var t in surfaces)if(t)DestroyImmediate(t);surfaces.Clear();primary=null;
    }
    void Play(PlayModeStateChange s){if(s==PlayModeStateChange.ExitingEditMode)Stop();}
    void Tree(){if(room!=null)room.dirtyTree=true;}
    void Stop(){
        if(room!=null&&!string.IsNullOrEmpty(room.script)){
            try{
                Directory.CreateDirectory("Library/TogetherDrafts");
                File.WriteAllText("Library/TogetherDrafts/"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".cs.txt",room.script);
            }catch(IOException ex){Debug.LogWarning(ex.Message);}
        }
        room?.Dispose();room=null;preview=null;share="";tab=0;SceneView.RepaintAll();Repaint();
    }
    void Tick(){
        if(room==null)return;
        try{room.Update();}
        catch(Exception e){error=e.Message;Debug.LogWarning("Together: "+e);Stop();}
    }
    void Connect(bool host){
        if(EditorApplication.isPlayingOrWillChangePlaymode||SceneManager.sceneCount!=1||PrefabStageUtility.GetCurrentPrefabStage()!=null)
            throw new Exception("Open one scene in Edit mode.");
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()||SceneManager.GetActiveScene().isDirty)return;
        error="";EditorPrefs.SetString("Together.Nick",nick);
        try{
            room=new Room(nick){changed=Repaint};
            if(host){
                if(port<1||port>65535)throw new Exception("TCP 1–65535");
                room.Start(IPAddress.Parse(addresses[ip]),port);
                share=Room.Protocol+"|"+addresses[ip]+"|"+port+"|"+room.code;
            } else room.Join(invite);
        }catch{Stop();throw;}
    }
    void Run(Action op){try{error="";op();}catch(Exception e){error=e.Message;}}
    void Section(string s){
        GUILayout.Space(14);
        EditorGUI.DrawRect(GUILayoutUtility.GetRect(0,1,GUILayout.ExpandWidth(true)),rule);
        GUILayout.Space(7);GUILayout.Label(s,section);GUILayout.Space(5);
    }
    void Notice(string message,MessageType tone){
        GUILayout.Label(message,tone==MessageType.Warning?warning:notice,GUILayout.ExpandWidth(true));
    }
    bool Button(string s,bool main=false){
        return GUILayout.Button(s,main?primary:secondary,GUILayout.Height(main?34:29));
    }
    string Field(string caption,string value){
        EditorGUILayout.BeginHorizontal();GUILayout.Label(caption,label,GUILayout.Width(112));
        var next=EditorGUILayout.TextField(value,field,GUILayout.Height(25));
        EditorGUILayout.EndHorizontal();return next;
    }
    void OnGUI(){
        Styles();
        EditorGUI.DrawRect(new Rect(0,0,position.width,position.height),shell);
        var header=GUILayoutUtility.GetRect(0,89,GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(header,Rgb(0x191b20));
        EditorGUI.DrawRect(new Rect(18,header.y+16,17,2),mark);
        GUI.Label(new Rect(42,header.y+8,position.width-71,20),"UNITY TOGETHER  /  WORKSPACE",detail);
        GUI.Label(new Rect(17,header.y+25,position.width-34,35),"Unity Together",title);
        GUI.Label(new Rect(18,header.y+62,position.width-36,21),room==null?"Scene collaboration  /  "+Release:
            room.status+"   /   "+PresentPeople().Length+" online",detail);
        EditorGUI.DrawRect(new Rect(0,header.yMax-1,position.width,1),rule);
        scroll=EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.BeginVertical(new GUIStyle{padding=new RectOffset(18,18,4,18)});
        if(error!="")Notice(error,MessageType.Warning);
        if(room==null)Lobby();
        else{
            if(room.Ready){
                GUILayout.Space(10);
                int next=GUILayout.Toolbar(tab,new[]{"Scene","Chat","Files "+room.inbox.Count,"Code","Drafts"},tabStyle,GUILayout.Height(30));
                if(next!=tab){tab=next;GUI.FocusControl(null);scroll=Vector2.zero;}
                if(tab==0)ScenePanel();else if(tab==1)Chat();else if(tab==2)AssetsPanel();else if(tab==3)Pad();else DraftPanel();
            }else if(room.CanReconnect){
                Notice("Live sync is paused. Local edits won’t be sent. If the scene changed, Together saves a copy before rejoining.",MessageType.Warning);
                if(Button("Reconnect",true))Run(()=>room.Reconnect());
            }
            GUILayout.Space(12);
            if(Button("Leave room"))Stop();
        }
        GUILayout.Space(12);
        EditorGUI.DrawRect(GUILayoutUtility.GetRect(0,1,GUILayout.ExpandWidth(true)),rule);
        GUILayout.Space(5);GUILayout.Label("v"+Release+"  ·  AI-assisted development: ChatGPT",detail);
        EditorGUILayout.EndVertical();EditorGUILayout.EndScrollView();
    }
    Packet[] PresentPeople(){
        if(room==null||!room.Ready)return new Packet[0];
        var persons=room.people.Values.Where(p=>p!=null&&!string.IsNullOrEmpty(p.who)).ToList();
        if(!persons.Any(p=>p.who==room.self))persons.Add(new Packet{who=room.self,nick=nick});
        return persons.OrderBy(p=>p.who==room.self?0:p.who=="host"?1:2).ThenBy(p=>p.nick).ToArray();
    }
    void TeamRoom(){
        Section("Team room");
        var people=PresentPeople();
        if(people.Length==0){
            Notice("No active room. Create or join a room to see your team here.",MessageType.Info);return;
        }
        int columns=position.width>=580?3:2;
        int count=people.Length,rows=(count+columns-1)/columns;
        var rect=GUILayoutUtility.GetRect(0,rows*64+16,GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(rect,rule);
        EditorGUI.DrawRect(new Rect(rect.x+1,rect.y+1,rect.width-2,rect.height-2),Rgb(0x191b20));
        float w=(rect.width-20-(columns-1)*6)/columns;
        for(int i=0;i<count;i++){
            var p=people[i];float x=rect.x+10+(i%columns)*(w+6),y=rect.y+8+(i/columns)*64;
            var card=new Rect(x,y,w,58);
            EditorGUI.DrawRect(card,rule);EditorGUI.DrawRect(new Rect(x+1,y+1,w-2,56),surface);
            Color c=avatarColors[(int)((uint)p.who.GetHashCode()%(uint)avatarColors.Length)];
            EditorGUI.DrawRect(new Rect(x+8,y+11,29,29),c);
            var n=string.IsNullOrEmpty(p.nick)?"?":p.nick;
            GUI.Label(new Rect(x+8,y+11,29,29),n.Substring(0,1).ToUpperInvariant(),avatarLetter);
            GUI.Label(new Rect(x+44,y+8,w-49,22),n,label);
            GUI.Label(new Rect(x+44,y+29,w-49,19),p.who==room.self?"You":p.who=="host"?"Host":"Online",detail);
            EditorGUI.DrawRect(new Rect(x+11,y+43,5,5),online);
        }
        GUILayout.Space(3);
        GUILayout.Label("Connected participants only · no simulated users",detail);
    }
    void Lobby(){
        TeamRoom();
        Section("Profile");
        nick=Field("Display name",nick);
        Section("01 / Host a room");
        EditorGUILayout.LabelField("Scene",SceneManager.GetActiveScene().name);
        EditorGUILayout.BeginHorizontal();GUILayout.Label("LAN / VPN address",label,GUILayout.Width(112));
        var addrRect=GUILayoutUtility.GetRect(0,25,GUILayout.ExpandWidth(true));
        ip=EditorGUI.Popup(addrRect,ip,addresses,popup);
        GUI.Label(new Rect(addrRect.xMax-17,addrRect.y+2,15,20),"▾",detail);
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.BeginHorizontal();GUILayout.Label("TCP port",label,GUILayout.Width(112));
        port=EditorGUILayout.IntField(port,field,GUILayout.Height(25));EditorGUILayout.EndHorizontal();
        if(addresses[ip]=="127.0.0.1")Notice("This address works only on this PC.",MessageType.Info);
        if(Button("Create Room",true))Run(()=>Connect(true));
        if(GUILayout.Button("Refresh network addresses",EditorStyles.linkLabel))Addresses();
        Section("02 / Join a room");
        invite=Field("Invitation",invite);
        if(Button("Join Room"))Run(()=>Connect(false));
        GUILayout.Space(14);
        Notice("Use the same Unity version and project assets, including .meta files. Joining opens a copy of the host scene. Use a trusted LAN or encrypted VPN; the plugin’s TCP traffic is not encrypted.",MessageType.Warning);
    }
    string Name(string id)=>room.people.TryGetValue(id,out var p)?p.nick:"Participant";
    void ScenePanel(){
        var r=room;
        Section(r.mirror.scene.name);
        if(r.host&&Button("Copy invitation",true)){
            EditorGUIUtility.systemCopyBuffer=share;ShowNotification(new GUIContent("Copied"));
        }
        TeamRoom();
        Section("Participant controls");
        foreach(var p in PresentPeople()){
            EditorGUILayout.BeginHorizontal(row);
            GUILayout.Label(p.nick+(p.who==r.self?"  ·  you":"")+(p.who=="host"?"  ·  host":""));
            if(p.who!=r.self&&GUILayout.Button("Go to view",secondary,GUILayout.Width(100),GUILayout.Height(24))&&SceneView.lastActiveSceneView){
                var v=SceneView.lastActiveSceneView;v.LookAt(p.eye+p.look*Vector3.forward*v.cameraDistance,p.look);
            }
            EditorGUILayout.EndHorizontal();
        }
        show=EditorGUILayout.ToggleLeft("Show cameras and cursors",show);
        Section("Object locks");
        string id=r.mirror.Id(Selection.activeGameObject);
        if(id=="")GUILayout.Label("Select an object in the Hierarchy.",detail);
        else if(!r.locks.ContainsKey(id)&&Button("Lock for others"))r.Submit(new Packet{type="lock",selected=id});
        foreach(var pair in r.locks.ToArray()){
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(Name(pair.Value)+"  /  "+r.mirror.Get(pair.Key)?.name);
            if(pair.Value==r.self&&GUILayout.Button("Unlock",secondary,GUILayout.Width(80),GUILayout.Height(24)))r.Submit(new Packet{type="unlock",selected=pair.Key});
            EditorGUILayout.EndHorizontal();
        }
        Section("Checkpoints");
        r.autoSave=EditorGUILayout.ToggleLeft("Save a checkpoint every 3 minutes",r.autoSave);
        if(Button("Save checkpoint"))Run(()=>{r.Log(r.SaveCopy());ShowNotification(new GUIContent("Checkpoint saved"));});
        if(Button("Open checkpoints")){if(!AssetDatabase.IsValidFolder("Assets/TogetherSessions"))AssetDatabase.CreateFolder("Assets","TogetherSessions");EditorUtility.RevealInFinder(Path.GetFullPath("Assets/TogetherSessions"));}
        Section("Local play test");
        if(r.host&&Button("Invite team to Play mode"))r.Submit(new Packet{type="play"});
        if(r.playRequest){
            Notice("Play mode ends the session. Everyone runs their own local scene.",MessageType.Info);
            if(Button("Leave and enter Play mode")){Stop();EditorApplication.isPlaying=true;GUIUtility.ExitGUI();}
        }
    }
    void DraftPanel(){
        var r=room;
        Section("Scene drafts");
        if(!r.host){
            if(!r.InDraft){
                Notice("Work in your copy without changing the host scene.",MessageType.Info);
                if(Button("Start draft",true))Run(()=>r.BeginDraft());
                return;
            }
            Notice("Drafts include names, transforms, simple root objects and leaf deletions. Component changes and reparenting aren’t shared.",MessageType.Info);
            using(new EditorGUI.DisabledScope(r.AwaitingDraft)){
                if(Button("Submit to host",true))Run(()=>r.SubmitDraft());
                if(Button("Return to live scene"))Run(()=>r.Reconnect());
            }
            return;
        }
        if(r.proposals.Count==0){GUILayout.Label("No drafts to review.",notice);return;}
        foreach(var proposal in r.proposals.ToArray()){
            Section(proposal.name+" · "+proposal.edits.Count);
            foreach(var edit in proposal.edits.ToArray()){
                EditorGUILayout.BeginVertical(row);
                GUILayout.Label(edit.Kind+" · "+edit.Label,EditorStyles.boldLabel);
                var blocked=r.DraftBlock(edit);
                bool conflict=r.DraftConflict(edit);
                if(blocked!=null)Notice(blocked,MessageType.Warning);
                else if(conflict)Notice("The scene changed after the draft began.",MessageType.Warning);
                EditorGUILayout.BeginHorizontal();
                if(Button(preview==edit?"Hide preview":"Preview")){
                    preview=preview==edit?null:edit;SceneView.RepaintAll();
                }
                using(new EditorGUI.DisabledScope(blocked!=null)){
                    if(Button(conflict?"Use guest edit":"Accept",true))Run(()=>{
                        r.ApplyDraft(proposal,edit,conflict);if(preview==edit)preview=null;
                    });
                }
                if(Button(conflict?"Keep mine":"Dismiss")){
                    r.DismissDraft(proposal,edit);if(preview==edit)preview=null;SceneView.RepaintAll();
                }
                EditorGUILayout.EndHorizontal();EditorGUILayout.EndVertical();
            }
        }
    }
    void Chat(){
        Section("Chat and activity");
        chatScroll=EditorGUILayout.BeginScrollView(chatScroll,GUILayout.Height(Mathf.Max(140,position.height-270)));
        foreach(var line in room.log)GUILayout.Label(line,notice);
        EditorGUILayout.EndScrollView();
        GUI.SetNextControlName("compose");
        message=EditorGUILayout.TextField(message,field,GUILayout.Height(28));
        bool enter=Event.current.type==EventType.KeyDown&&Event.current.keyCode==KeyCode.Return&&GUI.GetNameOfFocusedControl()=="compose";
        if((Button("Send",true)||enter)&&message.Trim()!=""){
            room.Submit(new Packet{type="chat",text=message});message="";GUI.FocusControl(null);
            chatScroll.y=100000;if(enter)Event.current.Use();
        }
    }
    void AssetsPanel(){
        Section("Share an asset");
        GUILayout.Label("Select an FBX, OBJ, PNG, JPG, TGA, WAV, OGG, MP3, TXT or JSON file up to 16 MiB in the Project window.",notice);
        if(Button("Send selected file",true))Run(()=>{var p=Files.Pick();room.Submit(p);room.Log("Sent "+p.asset);});
        Section("Inbox / Assets/TogetherInbox");
        foreach(var p in room.inbox.ToArray()){
            GUILayout.Label(p.nick+"   ·   "+p.asset);
            EditorGUILayout.BeginHorizontal();
            if(Button("Import"))Run(()=>{Files.Accept(p);room.inbox.Remove(p);});
            if(Button("Dismiss"))room.inbox.Remove(p);
            EditorGUILayout.EndHorizontal();
        }
    }
    void Pad(){
        var r=room;bool mine=r.writer==r.self;
        Section(r.scriptName+"   /   "+(r.writer==""?"Available":Name(r.writer)));
        if(r.writer==""&&Button("Edit",true))r.Submit(new Packet{type="claim"});
        if(mine){
            if(Button("Load selected .cs"))Run(()=>{
                var path=AssetDatabase.GetAssetPath(Selection.activeObject);
                if(!path.EndsWith(".cs")||!File.Exists(path)||new FileInfo(path).Length>250000)throw new Exception("Select a .cs file up to 250 KB.");
                Edit(Path.GetFileName(path),File.ReadAllText(path));
            });
            if(Button("Release editor"))r.Submit(new Packet{type="release"});
        }
        padScroll=EditorGUILayout.BeginScrollView(padScroll,GUILayout.Height(230));
        using(new EditorGUI.DisabledScope(!mine)){
            var text=EditorGUILayout.TextArea(r.script,codeField,GUILayout.ExpandHeight(true));
            if(mine&&text!=r.script&&text.Length<=250000)Edit(r.scriptName,text);
        }
        EditorGUILayout.EndScrollView();
        if(Button("Copy code"))EditorGUIUtility.systemCopyBuffer=r.script;
        if(Button("Export .cs…"))Run(()=>{
            string path=EditorUtility.SaveFilePanel("Review code before compiling","",Path.GetFileNameWithoutExtension(r.scriptName),"cs");
            if(path!="")File.WriteAllText(path,r.script);
        });
        GUILayout.Label("A copy is saved in Library/TogetherDrafts on exit. Saving in Assets may end the session when Unity recompiles.",notice);
    }
    void Edit(string name,string text){
        room.script=text;room.scriptName=name;room.Submit(new Packet{type="pad",key="edit",asset=name,text=text});
    }
    void Overlay(SceneView v){
        if(room==null||!room.Ready)return;
        if(Event.current.type==EventType.MouseMove){
            var ray=HandleUtility.GUIPointToWorldRay(Event.current.mousePosition);
            room.point=Physics.Raycast(ray,out var hit)?hit.point:ray.GetPoint(v.cameraDistance);
            room.cursorAt=Room.Now;
        }
        if(Event.current.type!=EventType.Repaint)return;
        if(preview!=null&&room.host&&tab==4){
            var g=room.mirror.Get(preview.Id);
            if(preview.before!=null&&g)DrawDraftMarker(g.transform.position,new Color(.98f,.37f,.36f),"Current: "+preview.Label);
            if(preview.after!=null){
                var parent=room.mirror.Get(preview.after.parent);
                var proposed=parent?parent.transform.TransformPoint(preview.after.position):preview.after.position;
                DrawDraftMarker(proposed,mark,"Draft: "+preview.Label);
            }
        }
        if(!show)return;
        foreach(var p in room.people.Values){
            if(p.who==room.self)continue;
            var color=Color.HSVToRGB((p.who.GetHashCode()&255)/256f,.6f,1);
            using(new Handles.DrawingScope(color)){
                Handles.ArrowHandleCap(0,p.eye,p.look,HandleUtility.GetHandleSize(p.eye)*.7f,EventType.Repaint);
                Handles.Label(p.eye,p.nick);
                if(p.cursor){Handles.SphereHandleCap(0,p.point,Quaternion.identity,HandleUtility.GetHandleSize(p.point)*.1f,EventType.Repaint);Handles.Label(p.point,p.nick);}
                var g=room.mirror.Get(p.selected);
                if(g){var renderer=g.GetComponent<Renderer>();if(renderer)Handles.DrawWireCube(renderer.bounds.center,renderer.bounds.size);Handles.Label(g.transform.position,p.nick);}
            }
        }
    }
    static void DrawDraftMarker(Vector3 at,Color color,string label){
        using(new Handles.DrawingScope(color)){
            float size=HandleUtility.GetHandleSize(at)*.24f;
            Handles.DrawWireCube(at,Vector3.one*size);
            Handles.Label(at+Vector3.up*size,label);
        }
    }
}
}
