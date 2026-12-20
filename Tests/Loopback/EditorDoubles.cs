// Test-only stand-ins. No Unity runtime or licensed editor is required for this harness.
// Production Room, SceneMirror, Wire and Files are linked directly from the editor package.
// A snapshot fixture contains root cubes only. This does not implement Unity serialization.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace UnityEngine {
    public class Object {
        public string name;
        internal bool destroyed;
        public static implicit operator bool(Object o)=>o!=null&&!o.destroyed;
        public static void DestroyImmediate(Object o){
            if(o is GameObject g){
                foreach(var t in g.transform.children.ToArray())DestroyImmediate(t.gameObject);
                g.transform.Group.Remove(g.transform);
            }else if(o is Component c)c.gameObject.parts.Remove(c);
            o.destroyed=true;
        }
    }
    public struct Vector2 {public float x,y;}
    public struct Vector3 {
        public float x,y,z;
        public Vector3(float x,float y,float z){this.x=x;this.y=y;this.z=z;}
        public static Vector3 zero=>default;
        public static Vector3 one=>new Vector3(1,1,1);
        public static Vector3 operator *(Vector3 a,float b)=>new Vector3(a.x*b,a.y*b,a.z*b);
    }
    public struct Quaternion {public float x,y,z,w;public static Quaternion identity=>new Quaternion{w=1};}
    public struct Color {public float r,g,b,a;}
    public class Component:Object {public GameObject gameObject;public Transform transform=>gameObject.transform;}
    public class Transform:Component {
        public Vector3 localPosition,localScale=Vector3.one,position;
        public Quaternion localRotation=Quaternion.identity,rotation;
        public Transform parent;
        public List<Transform> children=new List<Transform>();
        public List<Transform> Group=>parent?parent.children:gameObject.scene.roots;
        public int GetSiblingIndex()=>Group.IndexOf(this);
        public void SetSiblingIndex(int n){Group.Remove(this);Group.Insert(Math.Clamp(n,0,Group.Count),this);}
        public void SetParent(Transform p,bool world=true){Group.Remove(this);parent=p;Group.Add(this);}
        public int childCount=>children.Count;
        public Transform GetChild(int n)=>children[n];
        public List<Transform>.Enumerator GetEnumerator()=>children.GetEnumerator();
    }
    public class RectTransform:Transform {public Vector2 anchorMin,anchorMax,pivot,sizeDelta;}
    public enum HideFlags {DontSaveInEditor=4}
    public enum PrimitiveType { Cube }
    public enum LightType {Spot}
    public class GameObject:Object {
        public Scene scene=SceneManager.active;
        public HideFlags hideFlags;
        public bool activeSelf=true;
        public int layer;
        public Transform transform;
        public List<Component> parts=new List<Component>();
        public GameObject(string label,Type t=null){
            name=label;transform=(Transform)AddComponent(t??typeof(Transform));scene.roots.Add(transform);
        }
        public T GetComponent<T>() where T:Component=>parts.OfType<T>().FirstOrDefault();
        public T[] GetComponents<T>()=>parts.OfType<T>().ToArray();
        public Component[] GetComponents(Type t)=>parts.Where(t.IsInstanceOfType).ToArray();
        public Component AddComponent(Type t){var c=(Component)Activator.CreateInstance(t);c.gameObject=this;parts.Add(c);return c;}
        public void SetActive(bool state){activeSelf=state;}
        public static GameObject CreatePrimitive(PrimitiveType t){
            var g=new GameObject(t.ToString());
            ((MeshFilter)g.AddComponent(typeof(MeshFilter))).sharedMesh=new Mesh{name=t.ToString()};
            g.AddComponent(typeof(MeshRenderer));g.AddComponent(typeof(BoxCollider));return g;
        }
    }
    public class Mesh:Object{}
    public class Material:Object{}
    public class MeshFilter:Component {public Mesh sharedMesh;}
    public class MeshRenderer:Component {public bool enabled=true;public Material[] sharedMaterials=Array.Empty<Material>();}
    public class Collider:Component {public bool enabled=true,isTrigger;public Vector3 center;}
    public class BoxCollider:Collider {public Vector3 size=Vector3.one;}
    public class SphereCollider:Collider {public float radius;}
    public class CapsuleCollider:SphereCollider {public float height;public int direction;}
    public class Rigidbody:Component {public float mass;public bool useGravity,isKinematic;}
    public class Light:Component {public bool enabled;public LightType type;public Color color;public float intensity,range,spotAngle;}
    public class Camera:Component {public bool enabled,orthographic;public float fieldOfView,orthographicSize;}
    public static class JsonUtility {
        static readonly JsonSerializerOptions opts=new JsonSerializerOptions{IncludeFields=true};
        public static string ToJson(object obj)=>JsonSerializer.Serialize(obj,opts);
        public static T FromJson<T>(string s)=>JsonSerializer.Deserialize<T>(s,opts);
    }
    public static class Application {public static string unityVersion="fixture-1";}
    public static class Debug {public static void Log(object value)=>Console.WriteLine("Fixture: "+value);}
}
namespace UnityEngine.SceneManagement {
    public class Scene {
        public bool isLoaded=true,isDirty;
        public string name="Blocks";
        public List<Transform> roots=new List<Transform>();
        public int rootCount=>roots.Count;
        public GameObject[] GetRootGameObjects()=>roots.Select(x=>x.gameObject).ToArray();
        public bool IsValid()=>true;
    }
    public static class SceneManager {
        public static Scene active=new Scene();
        public static int sceneCount=1;
        public static Scene GetActiveScene()=>active;
    }
}
namespace UnityEditor {
    public static class EditorApplication {public static double timeSinceStartup;}
    public static class Selection {
        public static Object activeObject;
        public static GameObject activeGameObject=>activeObject as GameObject;
        public static GameObject[] gameObjects=>SceneManager.active.GetRootGameObjects();
        public static bool Contains(Object o)=>true;
    }
    public class SceneView:Object {public static SceneView lastActiveSceneView;public Camera camera;public static void RepaintAll(){}}
    public static class PrefabUtility {
        public static bool IsAnyPrefabInstanceRoot(Object o)=>false;
        public static string GetPrefabAssetPathOfNearestInstanceRoot(Object o)=>"";
        public static bool IsPartOfPrefabInstance(Object o)=>false;
        public static void RecordPrefabInstancePropertyModifications(Object o){}
        public static Object InstantiatePrefab(Object o,Scene s)=>throw new NotSupportedException();
    }
    public static class EditorUtility {public static void SetDirty(Object o){}}
    public enum ImportAssetOptions {ForceSynchronousImport}
    public static class AssetDatabase {
        public static string GetAssetPath(Object o)=>o is Mesh?"Library/builtin":o.name;
        public static bool TryGetGUIDAndLocalFileIdentifier(Object o,out string guid,out long id){guid="mesh";id=1;return o is Mesh;}
        public static string AssetPathToGUID(string path)=>"11111111111111111111111111111111";
        public static string GUIDToAssetPath(string id)=>"";
        public static bool IsValidFolder(string path)=>Directory.Exists(path);
        public static void CreateFolder(string parent,string name)=>Directory.CreateDirectory(Path.Combine(parent,name));
        public static void ImportAsset(string path,ImportAssetOptions opt){}
        public static T LoadAssetAtPath<T>(string path) where T:class=>null;
        public static T GetBuiltinExtraResource<T>(string path) where T:new()=>new T();
        public static Object[] LoadAllAssetsAtPath(string path)=>Array.Empty<Object>();
    }
}
namespace UnityEditor.SceneManagement {
    public enum NewSceneSetup {EmptyScene}
    public enum NewSceneMode {Single}
    public enum OpenSceneMode {Single}
    public static class PrefabStageUtility {public static Object GetCurrentPrefabStage()=>null;}
    public static class EditorSceneManager {
        public static void MarkSceneDirty(Scene scene){scene.isDirty=true;}
        public static Scene NewScene(NewSceneSetup setup,NewSceneMode mode)=>SceneManager.active=new Scene();
        public static bool SaveScene(Scene s,string path,bool copy){
            File.WriteAllText(path,JsonUtility.ToJson(s.GetRootGameObjects().Select(g=>new TogetherStudio.Node{
                label=g.name,position=g.transform.localPosition,scale=g.transform.localScale,rotation=g.transform.localRotation}).ToArray()));
            return true;
        }
        public static Scene OpenScene(string path,OpenSceneMode mode){
            SceneManager.active=new Scene();
            foreach(var n in JsonUtility.FromJson<TogetherStudio.Node[]>(File.ReadAllText(path))){
                var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=n.label;
                g.transform.localPosition=n.position;g.transform.localScale=n.scale;g.transform.localRotation=n.rotation;
            }
            return SceneManager.active;
        }
    }
}
