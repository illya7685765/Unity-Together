using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
namespace TogetherStudio {
public static class Check {
    public static void Run(){
        var s=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var a=new SceneMirror(s);
        a.Map();
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name="Test куб";
        g.transform.localPosition=new Vector3(1,3,5);
        var child=new GameObject("Child");
        child.transform.SetParent(g.transform);
        var spawn=a.Diff(true,true).ToArray();
        g.transform.localScale=Vector3.one*3;
        var changes=a.Diff(true,true).ToArray();
        UnityEngine.Object.DestroyImmediate(g);
        var deletes=a.Diff(true,true).ToArray();
        var b=new SceneMirror(s);
        b.Map();
        b.Apply(spawn);
        var copy=b.Get(spawn[0].id);
        if(!copy||!copy.GetComponent<MeshFilter>().sharedMesh||copy.transform.childCount!=1||copy.name!="Test куб")throw new Exception("spawn");
        b.Apply(changes);
        if(copy.transform.localScale.x!=3||b.Diff(true,true).Any())throw new Exception("update");
        b.Apply(deletes);
        if(s.rootCount!=0)throw new Exception("delete");
        Debug.Log("Together scene check passed");
    }
}
}
