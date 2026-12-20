using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace TogetherStudio {
[Serializable] internal class AssetRef {
    public string guid,builtin; public long file;
    public static AssetRef From(Object o){
        var a=new AssetRef();
        if(o&&AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o,out string g,out long f)){
            a.guid=g;a.file=f;
            if(o is Mesh && (AssetDatabase.GetAssetPath(o).StartsWith("Library/")||AssetDatabase.GetAssetPath(o).StartsWith("Resources/")))a.builtin=o.name;
        }
        return a;
    }
    public Object Resolve(Type type){
        if(!string.IsNullOrEmpty(builtin)&&type==typeof(Mesh)&&Enum.TryParse(builtin,out PrimitiveType pt)){
            var tmp=GameObject.CreatePrimitive(pt);var mesh=tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmp);return mesh;
        }
        if(string.IsNullOrEmpty(guid))return null;
        var path=AssetDatabase.GUIDToAssetPath(guid);
        if(string.IsNullOrEmpty(path)||path.StartsWith("Resources/")||path.StartsWith("Library/"))return null;
        foreach(var o in AssetDatabase.LoadAllAssetsAtPath(path))
            if(o&&type.IsInstanceOfType(o)&&AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o,out string _,out long f)&&f==file)return o;
        return null;
    }
}
[Serializable] internal class Part {
    public string kind;
    public bool enabled,trigger,gravity,kinematic;
    public Vector3 center,size;
    public float radius,height,mass,intensity,range,angle,fov,orthoSize;
    public Color color;
    public int mode;
    public AssetRef mesh;
    public AssetRef[] materials;
    internal static readonly Type[] Types={typeof(MeshFilter),typeof(MeshRenderer),typeof(BoxCollider),
        typeof(SphereCollider),typeof(CapsuleCollider),typeof(Rigidbody),typeof(Light),typeof(Camera)};
    internal static Part Capture(Component c){
        var p=new Part{kind=c.GetType().Name};
        if(c is MeshFilter mf)p.mesh=AssetRef.From(mf.sharedMesh);
        if(c is MeshRenderer r){p.enabled=r.enabled;p.materials=r.sharedMaterials.Select(AssetRef.From).ToArray();}
        if(c is Collider col){p.enabled=col.enabled;p.trigger=col.isTrigger;}
        if(c is BoxCollider b){p.center=b.center;p.size=b.size;}
        if(c is SphereCollider s){p.center=s.center;p.radius=s.radius;}
        if(c is CapsuleCollider cap){p.center=cap.center;p.radius=cap.radius;p.height=cap.height;p.mode=cap.direction;}
        if(c is Rigidbody rb){p.mass=rb.mass;p.gravity=rb.useGravity;p.kinematic=rb.isKinematic;}
        if(c is Light l){p.enabled=l.enabled;p.mode=(int)l.type;p.color=l.color;p.intensity=l.intensity;p.range=l.range;p.angle=l.spotAngle;}
        if(c is Camera cam){p.enabled=cam.enabled;p.fov=cam.fieldOfView;p.orthoSize=cam.orthographicSize;p.mode=cam.orthographic?1:0;}
        return p;
    }
    internal void Apply(Component c,bool fresh){
        if(c is MeshFilter mf){
            var m=mesh?.Resolve(typeof(Mesh)) as Mesh;
            if(m||string.IsNullOrEmpty(mesh?.guid))mf.sharedMesh=m;
        }
        if(c is MeshRenderer r){
            r.enabled=enabled;
            var old=r.sharedMaterials;
            r.sharedMaterials=(materials??Array.Empty<AssetRef>()).Select((a,i)=>
                a.Resolve(typeof(Material)) as Material ?? (string.IsNullOrEmpty(a.guid)?null:
                i<old.Length&&old[i]?old[i]:AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat"))).ToArray();
        }
        if(c is Collider col){col.enabled=enabled;col.isTrigger=trigger;}
        if(c is BoxCollider b){b.center=center;b.size=size;}
        if(c is SphereCollider s){s.center=center;s.radius=radius;}
        if(c is CapsuleCollider cap){cap.center=center;cap.radius=radius;cap.height=height;cap.direction=mode;}
        if(c is Rigidbody rb){rb.mass=mass;rb.useGravity=gravity;rb.isKinematic=kinematic;}
        if(c is Light l){l.enabled=enabled;l.type=(LightType)mode;l.color=color;l.intensity=intensity;l.range=range;if(l.type==LightType.Spot)l.spotAngle=angle;}
        if(c is Camera cam){cam.enabled=enabled;cam.fieldOfView=fov;cam.orthographicSize=orthoSize;cam.orthographic=mode==1;}
        EditorUtility.SetDirty(c);
        if(PrefabUtility.IsPartOfPrefabInstance(c))PrefabUtility.RecordPrefabInstancePropertyModifications(c);
    }
}
[Serializable] internal class Node {
    public string id,parent,label,prefab;
    public int layer,index;
    public bool active,deleted,rect;
    public Vector3 position,scale;
    public Quaternion rotation;
    public Vector2 anchorMin,anchorMax,pivot,sizeDelta;
    public Part[] parts;
}
internal class SceneMirror {
    internal readonly Scene scene;
    internal readonly Dictionary<string,GameObject> objects=new Dictionary<string,GameObject>();
    readonly Dictionary<GameObject,string> ids=new Dictionary<GameObject,string>();
    internal readonly Dictionary<string,string> cache=new Dictionary<string,string>();
    readonly HashSet<string> born=new HashSet<string>();
    internal SceneMirror(Scene s){scene=s;}
    internal string Id(GameObject go)=>go&&ids.TryGetValue(go,out var id)?id:"";
    internal GameObject Get(string id)=>id!=null&&objects.TryGetValue(id,out var go)?go:null;
    void Register(GameObject go,string id){ids[go]=id;objects[id]=go;}
    static IEnumerable<GameObject> Walk(GameObject go){
        if((go.hideFlags&HideFlags.DontSaveInEditor)!=0)yield break;
        yield return go;
        foreach(Transform child in go.transform)foreach(var g in Walk(child.gameObject))yield return g;
    }
    GameObject[] All()=>scene.GetRootGameObjects().SelectMany(Walk).ToArray();
    internal string[] Map(string[] keys=null){
        var all=All();
        if(keys!=null&&keys.Length!=all.Length)throw new Exception("Hierarchy mismatch. Check project assets.");
        for(int i=0;i<all.Length;i++){
            var go=all[i];
            if(Id(go)=="")Register(go,keys==null?Guid.NewGuid().ToString("N"):keys[i]);
        }
        foreach(var go in all)cache[Id(go)]=JsonUtility.ToJson(Capture(go));
        return all.Select(Id).ToArray();
    }
    Node Capture(GameObject go){
        var t=go.transform;
        var n=new Node{id=Id(go),parent=t.parent?Id(t.parent.gameObject):"",label=go.name,index=t.GetSiblingIndex(),
            active=go.activeSelf,layer=go.layer,position=t.localPosition,rotation=t.localRotation,scale=t.localScale,
            parts=go.GetComponents<Component>().Where(c=>c&&Part.Types.Contains(c.GetType())).Select(Part.Capture).ToArray()};
        if(t is RectTransform rt){n.rect=true;n.anchorMin=rt.anchorMin;n.anchorMax=rt.anchorMax;n.pivot=rt.pivot;n.sizeDelta=rt.sizeDelta;}
        if(PrefabUtility.IsAnyPrefabInstanceRoot(go))n.prefab=AssetDatabase.AssetPathToGUID(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go));
        return n;
    }
    internal List<Node> Diff(bool hierarchy,bool full){
        var list=new List<Node>();
        var scan=hierarchy||full?All():Selection.gameObjects.Where(g=>Id(g)!="").ToArray();
        if(hierarchy||full)foreach(var go in scan)if(Id(go)=="")Register(go,Guid.NewGuid().ToString("N"));
        foreach(var go in scan){
            var n=Capture(go);var json=JsonUtility.ToJson(n);
            if(cache.TryGetValue(n.id,out var before)){
                if(json==before)continue;
                if(!Selection.Contains(go)&&!full&&!hierarchy)continue;
            }
            list.Add(n);cache[n.id]=json;
        }
        if(hierarchy||full)foreach(var kv in objects.ToArray())if(!kv.Value||kv.Value.scene!=scene){
            list.Add(new Node{id=kv.Key,deleted=true});Forget(kv.Key);
        }
        return list;
    }
    void Forget(string id){
        if(objects.TryGetValue(id,out var go))ids.Remove(go);
        objects.Remove(id);cache.Remove(id);
    }
    internal void Apply(Node[] batch){
        born.Clear();
        foreach(var n in batch){
            if(n.deleted)continue;
            var parent=Get(n.parent);
            if(!string.IsNullOrEmpty(n.parent)&&!parent)throw new Exception("Missing parent. Rejoin the room.");
            var go=Get(n.id);
            bool fresh=!go;
            if(fresh){
                if(parent&&born.Contains(n.parent)&&n.index>=0&&n.index<parent.transform.childCount){
                    var child=parent.transform.GetChild(n.index).gameObject;
                    if(Id(child)=="")go=child;
                }
                if(!go&&!string.IsNullOrEmpty(n.prefab)){
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(n.prefab));
                    if(prefab)go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
                }
                if(!go)go=n.rect?new GameObject(n.label,typeof(RectTransform)):new GameObject(n.label);
                Register(go,n.id);born.Add(n.id);
            }
            var t=go.transform;
            if(t.parent!=(parent?parent.transform:null))t.SetParent(parent?parent.transform:null,false);
            if(t.GetSiblingIndex()!=n.index)t.SetSiblingIndex(n.index);
            go.name=n.label;go.layer=n.layer;
            if(t is RectTransform rt&&n.rect){rt.anchorMin=n.anchorMin;rt.anchorMax=n.anchorMax;rt.pivot=n.pivot;rt.sizeDelta=n.sizeDelta;}
            t.localPosition=n.position;t.localRotation=n.rotation;t.localScale=n.scale;
            var parts=n.parts??Array.Empty<Part>();
            var old=cache.TryGetValue(n.id,out var prior)?JsonUtility.FromJson<Node>(prior).parts:null;
            if(fresh||old==null||JsonUtility.ToJson(new Parts{data=old})!=JsonUtility.ToJson(new Parts{data=parts})){
                foreach(var type in Part.Types){
                    var current=go.GetComponents(type);
                    var incoming=parts.Where(p=>p.kind==type.Name).ToArray();
                    for(int i=0;i<incoming.Length;i++){
                        var c=i<current.Length?current[i]:go.AddComponent(type);
                        if(c)incoming[i].Apply(c,fresh);
                    }
                    if(!fresh)for(int j=current.Length-1;j>=incoming.Length;j--)Object.DestroyImmediate(current[j]);
                }
            }
            if(go.activeSelf!=n.active)go.SetActive(n.active);
            if(PrefabUtility.IsPartOfPrefabInstance(go)){
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);PrefabUtility.RecordPrefabInstancePropertyModifications(go);
            }
        }
        foreach(var n in batch)if(n.deleted){
            var go=Get(n.id);if(go)Object.DestroyImmediate(go);Forget(n.id);
        }
        foreach(var n in batch)if(Get(n.id))cache[n.id]=JsonUtility.ToJson(Capture(Get(n.id)));
        EditorSceneManager.MarkSceneDirty(scene);
        SceneView.RepaintAll();
    }
    [Serializable] class Parts {public Part[] data;}
}
}
