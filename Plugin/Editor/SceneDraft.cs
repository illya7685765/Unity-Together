using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TogetherStudio {
[Serializable] internal sealed class DraftEdit {
    // Unity may serialize inline null managed objects as default objects. Explicit presence bits
    // keep additions and removals distinct across both Unity and the standalone fixture.
    public bool hasBefore,hasAfter;
    public Node baseline,result;
    internal Node before {get=>hasBefore?baseline:null;set{hasBefore=value!=null;baseline=value;}}
    internal Node after {get=>hasAfter?result:null;set{hasAfter=value!=null;result=value;}}
    internal string Id=>after?.id??before?.id;
    internal string Label=>after?.label??before?.label??"";
    internal string Kind=>before==null?"Додано":after==null?"Видалено":"Змінено";

    // Existing objects only carry name and local transforms in a draft.
    internal static bool SameFields(Node a,Node b)=>a!=null&&b!=null&&a.label==b.label
        &&a.position.Equals(b.position)&&a.rotation.Equals(b.rotation)&&a.scale.Equals(b.scale);
    internal static bool SameObject(Node a,Node b)=>a!=null&&b!=null&&(a.parent??"")== (b.parent??"")
        &&JsonUtility.ToJson(a)==JsonUtility.ToJson(b);
    internal static Node Read(string json)=>json==null?null:JsonUtility.FromJson<Node>(json);
    internal static Node Copy(Node n)=>Read(JsonUtility.ToJson(n));
    internal static bool Leaf(SceneMirror m,string id)=>m.Get(id)&&m.Get(id).transform.childCount==0;

    internal static List<DraftEdit> Build(SceneMirror m,Dictionary<string,string> baseline,out int skipped) {
        m.Diff(true,true);
        skipped=0;
        var result=new List<DraftEdit>();
        foreach(var id in baseline.Keys.Union(m.cache.Keys)){
            baseline.TryGetValue(id,out var oldJson);m.cache.TryGetValue(id,out var newJson);
            if(oldJson==newJson)continue;
            var before=Read(oldJson);var after=Read(newJson);
            if(before==null){
                if(!ValidAddition(after)||!Leaf(m,id)){skipped++;continue;}
                result.Add(new DraftEdit{after=after});continue;
            }
            if(after==null){result.Add(new DraftEdit{before=before});continue;}
            if((before.parent??"")!=(after.parent??"")||before.rect||after.rect){skipped++;continue;}
            var filtered=Copy(before);
            filtered.label=after.label;filtered.position=after.position;filtered.rotation=after.rotation;filtered.scale=after.scale;
            // Ignore sibling shifts, but call out unsupported field changes.
            filtered.index=after.index;
            if(!SameObject(filtered,after))skipped++;
            filtered.index=before.index;
            if(!SameFields(before,filtered))result.Add(new DraftEdit{before=before,after=filtered});
        }
        return result;
    }
    internal static bool ValidAddition(Node n)=>n!=null&&string.IsNullOrEmpty(n.parent)
        &&string.IsNullOrEmpty(n.prefab)&&!n.rect&&!n.deleted&&n.layer>=0&&n.layer<=31
        &&n.index>=0&&(n.parts==null||n.parts.Length<=32&&n.parts.All(p=>p!=null&&Part.Types.Any(t=>t.Name==p.kind)));
    static bool Finite(float f)=>!float.IsNaN(f)&&!float.IsInfinity(f);
    static bool Finite(Vector3 v)=>Finite(v.x)&&Finite(v.y)&&Finite(v.z);
    static bool ValidNode(Node n)=>n==null||Guid.TryParseExact(n.id,"N",out _)
        &&n.label!=null&&n.label.Length<=256&&Finite(n.position)&&Finite(n.scale)&&
        Finite(n.rotation.x)&&Finite(n.rotation.y)&&Finite(n.rotation.z)&&Finite(n.rotation.w);
    internal static bool Valid(DraftEdit e)=>e!=null&&(e.before!=null||e.after!=null)
        &&ValidNode(e.before)&&ValidNode(e.after)
        &&(e.before==null?ValidAddition(e.after):e.after==null||
            e.before.id==e.after.id&&!e.after.deleted&&!e.before.rect&&!e.after.rect
            &&(e.before.parent??"")== (e.after.parent??""));
}
}
