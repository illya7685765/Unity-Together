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
    readonly Color mint=new Color(.26f,.93f,.78f);
    [MenuItem("Tools/Unity Together")]
    public static void Open(){
        var w=GetWindow<TogetherWindow>("Together");
        w.minSize=new Vector2(330,400);w.Show();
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
            throw new Exception("Відкрий одну сцену в Edit Mode");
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
    static void Section(string s){GUILayout.Space(12);GUILayout.Label(s,EditorStyles.boldLabel);GUILayout.Space(3);}
    bool Button(string s,bool main=false){
        var old=GUI.backgroundColor;if(main)GUI.backgroundColor=mint;
        bool pressed=GUILayout.Button(s,GUILayout.Height(main?32:25));GUI.backgroundColor=old;return pressed;
    }
    void OnGUI(){
        var header=GUILayoutUtility.GetRect(0,66,GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(header,new Color(.065f,.087f,.135f));
        EditorGUI.DrawRect(new Rect(0,header.y,5,66),mint);
        GUI.Label(new Rect(17,header.y+8,280,30),"Unity Together",new GUIStyle(EditorStyles.boldLabel){fontSize=20,normal={textColor=Color.white}});
        GUI.Label(new Rect(19,header.y+37,300,21),room==null?"SCENE COLLABORATION     /     0.2 ALPHA":room.status+"    /    "+room.people.Count+" онлайн",new GUIStyle(EditorStyles.miniBoldLabel){normal={textColor=mint}});
        scroll=EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.BeginVertical(new GUIStyle{padding=new RectOffset(13,13,8,12)});
        if(error!="")EditorGUILayout.HelpBox(error,MessageType.Warning);
        if(room==null)Lobby();
        else{
            if(room.Ready){
                int next=GUILayout.Toolbar(tab,new[]{"Сцена","Чат","Файли "+room.inbox.Count,"Код","Чернетки"},GUILayout.Height(26));
                if(next!=tab){tab=next;GUI.FocusControl(null);scroll=Vector2.zero;}
                if(tab==0)ScenePanel();else if(tab==1)Chat();else if(tab==2)AssetsPanel();else if(tab==3)Pad();else DraftPanel();
            }else if(room.CanReconnect){
                EditorGUILayout.HelpBox("Живий обмін призупинено. Локальні зміни не буде надіслано; перед поверненням плагін збереже копію, якщо сцена змінена.",MessageType.Warning);
                if(Button("Перепідключитися",true))Run(()=>room.Reconnect());
            }
            GUILayout.Space(12);
            if(Button("Вийти з кімнати"))Stop();
        }
        EditorGUILayout.EndVertical();EditorGUILayout.EndScrollView();
    }
    void Lobby(){
        Section("Твій профіль");
        nick=EditorGUILayout.TextField("Нікнейм",nick);
        Section("01    Створити кімнату");
        EditorGUILayout.LabelField("Сцена",SceneManager.GetActiveScene().name);
        ip=EditorGUILayout.Popup("Адреса LAN / VPN",ip,addresses);
        port=EditorGUILayout.IntField("TCP-порт",port);
        if(addresses[ip]=="127.0.0.1")EditorGUILayout.HelpBox("Ця адреса працює тільки на твоєму ПК.",MessageType.Info);
        if(Button("Create Room",true))Run(()=>Connect(true));
        if(GUILayout.Button("Оновити список адрес",EditorStyles.linkLabel))Addresses();
        Section("02    Приєднатися");
        invite=EditorGUILayout.TextField("Запрошення",invite);
        if(Button("Join Room"))Run(()=>Connect(false));
        GUILayout.Space(14);
        EditorGUILayout.HelpBox("Потрібні однакова версія Unity і копія проєкту з .meta. При вході відкриється копія сцени хоста. Лише для довіреної LAN або VPN. Трафік плагіна не шифрується.",MessageType.Warning);
    }
    string Name(string id)=>room.people.TryGetValue(id,out var p)?p.nick:"Учасник";
    void ScenePanel(){
        var r=room;
        Section(r.mirror.scene.name);
        if(r.host&&Button("Скопіювати запрошення",true)){
            EditorGUIUtility.systemCopyBuffer=share;ShowNotification(new GUIContent("Скопійовано"));
        }
        Section("Учасники");
        foreach(var p in r.people.Values){
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            GUILayout.Label(p.nick+(p.who==r.self?"  ·  ти":"")+(p.who=="host"?"  ·  хост":""));
            if(p.who!=r.self&&GUILayout.Button("До камери",GUILayout.Width(90))&&SceneView.lastActiveSceneView){
                var v=SceneView.lastActiveSceneView;v.LookAt(p.eye+p.look*Vector3.forward*v.cameraDistance,p.look);
            }
            EditorGUILayout.EndHorizontal();
        }
        show=EditorGUILayout.ToggleLeft("Показувати камери й курсори",show);
        Section("Захист об’єктів");
        string id=r.mirror.Id(Selection.activeGameObject);
        if(id=="")GUILayout.Label("Вибери об’єкт у Hierarchy",EditorStyles.miniLabel);
        else if(!r.locks.ContainsKey(id)&&Button("Заблокувати для інших"))r.Submit(new Packet{type="lock",selected=id});
        foreach(var pair in r.locks.ToArray()){
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(Name(pair.Value)+"  /  "+r.mirror.Get(pair.Key)?.name);
            if(pair.Value==r.self&&GUILayout.Button("Зняти",GUILayout.Width(65)))r.Submit(new Packet{type="unlock",selected=pair.Key});
            EditorGUILayout.EndHorizontal();
        }
        Section("Історія");
        r.autoSave=EditorGUILayout.ToggleLeft("Копіювати змінену сцену кожні 3 хв",r.autoSave);
        if(Button("Зберегти копію"))Run(()=>{r.Log(r.SaveCopy());ShowNotification(new GUIContent("Копію збережено"));});
        if(Button("Відкрити історію")){if(!AssetDatabase.IsValidFolder("Assets/TogetherSessions"))AssetDatabase.CreateFolder("Assets","TogetherSessions");EditorUtility.RevealInFinder(Path.GetFullPath("Assets/TogetherSessions"));}
        Section("Локальний тест");
        if(r.host&&Button("Запросити команду в Play"))r.Submit(new Packet{type="play"});
        if(r.playRequest){
            EditorGUILayout.HelpBox("Play завершує сеанс. Кожен запускає свою локальну сцену.",MessageType.Info);
            if(Button("Вийти та запустити Play")){Stop();EditorApplication.isPlaying=true;GUIUtility.ExitGUI();}
        }
    }
    void DraftPanel(){
        var r=room;
        Section("Чернетки сцени");
        if(!r.host){
            if(!r.InDraft){
                EditorGUILayout.HelpBox("Працюй у своїй копії, не змінюючи сцену хоста.",MessageType.Info);
                if(Button("Почати чернетку",true))Run(()=>r.BeginDraft());
                return;
            }
            EditorGUILayout.HelpBox("Доступні назви й трансформи наявних об’єктів, нові прості об’єкти в корені та видалення об’єктів без дітей. Зміни компонентів і переприв’язування не передаються.",MessageType.Info);
            using(new EditorGUI.DisabledScope(r.AwaitingDraft)){
                if(Button("Надіслати хосту",true))Run(()=>r.SubmitDraft());
                if(Button("Повернутися до живої сцени"))Run(()=>r.Reconnect());
            }
            return;
        }
        if(r.proposals.Count==0){GUILayout.Label("Немає чернеток на розгляд.",EditorStyles.wordWrappedLabel);return;}
        foreach(var proposal in r.proposals.ToArray()){
            Section(proposal.name+" · "+proposal.edits.Count);
            foreach(var edit in proposal.edits.ToArray()){
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                GUILayout.Label(edit.Kind+" · "+edit.Label,EditorStyles.boldLabel);
                var blocked=r.DraftBlock(edit);
                bool conflict=r.DraftConflict(edit);
                if(blocked!=null)EditorGUILayout.HelpBox(blocked,MessageType.Warning);
                else if(conflict)EditorGUILayout.HelpBox("Сцену змінено після початку чернетки.",MessageType.Warning);
                EditorGUILayout.BeginHorizontal();
                if(Button(preview==edit?"Сховати":"Показати")){
                    preview=preview==edit?null:edit;SceneView.RepaintAll();
                }
                using(new EditorGUI.DisabledScope(blocked!=null)){
                    if(Button(conflict?"Взяти версію гостя":"Прийняти",true))Run(()=>{
                        r.ApplyDraft(proposal,edit,conflict);if(preview==edit)preview=null;
                    });
                }
                if(Button(conflict?"Лишити свою":"Відхилити")){
                    r.DismissDraft(proposal,edit);if(preview==edit)preview=null;SceneView.RepaintAll();
                }
                EditorGUILayout.EndHorizontal();EditorGUILayout.EndVertical();
            }
        }
    }
    void Chat(){
        Section("Чат і події");
        chatScroll=EditorGUILayout.BeginScrollView(chatScroll,GUILayout.Height(Mathf.Max(140,position.height-270)));
        foreach(var line in room.log)GUILayout.Label(line,EditorStyles.wordWrappedLabel);
        EditorGUILayout.EndScrollView();
        GUI.SetNextControlName("compose");
        message=EditorGUILayout.TextField(message,GUILayout.Height(25));
        bool enter=Event.current.type==EventType.KeyDown&&Event.current.keyCode==KeyCode.Return&&GUI.GetNameOfFocusedControl()=="compose";
        if((Button("Надіслати",true)||enter)&&message.Trim()!=""){
            room.Submit(new Packet{type="chat",text=message});message="";GUI.FocusControl(null);
            chatScroll.y=100000;if(enter)Event.current.Use();
        }
    }
    void AssetsPanel(){
        Section("Передати ресурс");
        GUILayout.Label("Вибери файл у Project. FBX, OBJ, PNG, JPG, TGA, WAV, OGG, MP3, TXT або JSON до 16 МіБ.",EditorStyles.wordWrappedLabel);
        if(Button("Надіслати вибраний файл",true))Run(()=>{var p=Files.Pick();room.Submit(p);room.Log("Надіслано "+p.asset);});
        Section("Вхідні  /  Assets/TogetherInbox");
        foreach(var p in room.inbox.ToArray()){
            GUILayout.Label(p.nick+"   ·   "+p.asset);
            EditorGUILayout.BeginHorizontal();
            if(Button("Імпорт"))Run(()=>{Files.Accept(p);room.inbox.Remove(p);});
            if(Button("Відхилити"))room.inbox.Remove(p);
            EditorGUILayout.EndHorizontal();
        }
    }
    void Pad(){
        var r=room;bool mine=r.writer==r.self;
        Section(r.scriptName+"   /   "+(r.writer==""?"Вільно":Name(r.writer)));
        if(r.writer==""&&Button("Редагувати",true))r.Submit(new Packet{type="claim"});
        if(mine){
            if(Button("Завантажити вибраний .cs"))Run(()=>{
                var path=AssetDatabase.GetAssetPath(Selection.activeObject);
                if(!path.EndsWith(".cs")||!File.Exists(path)||new FileInfo(path).Length>250000)throw new Exception("Вибери .cs до 250 КБ");
                Edit(Path.GetFileName(path),File.ReadAllText(path));
            });
            if(Button("Передати редагування"))r.Submit(new Packet{type="release"});
        }
        padScroll=EditorGUILayout.BeginScrollView(padScroll,GUILayout.Height(230));
        using(new EditorGUI.DisabledScope(!mine)){
            var text=EditorGUILayout.TextArea(r.script,GUILayout.ExpandHeight(true));
            if(mine&&text!=r.script&&text.Length<=250000)Edit(r.scriptName,text);
        }
        EditorGUILayout.EndScrollView();
        if(Button("Копіювати код"))EditorGUIUtility.systemCopyBuffer=r.script;
        if(Button("Експортувати .cs…"))Run(()=>{
            string path=EditorUtility.SaveFilePanel("Перевір код перед компіляцією","",Path.GetFileNameWithoutExtension(r.scriptName),"cs");
            if(path!="")File.WriteAllText(path,r.script);
        });
        GUILayout.Label("При виході копія потрапить у Library/TogetherDrafts. Збереження в Assets може завершити сеанс через перекомпіляцію.",EditorStyles.wordWrappedLabel);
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
            if(preview.before!=null&&g)DrawDraftMarker(g.transform.position,new Color(.98f,.37f,.36f),"Зараз: "+preview.Label);
            if(preview.after!=null){
                var parent=room.mirror.Get(preview.after.parent);
                var proposed=parent?parent.transform.TransformPoint(preview.after.position):preview.after.position;
                DrawDraftMarker(proposed,mint,"Чернетка: "+preview.Label);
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
