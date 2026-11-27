using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class GoatWorkerSetup
{
    private const string Root="Assets/Characters/GoatFactoryWorker";
    private const string ModelPath=Root+"/Models/GoatFactoryWorker.fbx";
    private const string PrefabPath=Root+"/Prefabs/GoatFactoryWorker.prefab";
    [Serializable] private class Pigment { public string name; public string baseHex; public string shadowHex; }
    [Serializable] private class Part { public string name; public float outlineWidth; }
    [Serializable] private class Definition { public Pigment[] materials; public Part[] parts; }

    [MenuItem("Tools/Crew/Build Goat Worker Prefab")]
    public static void Build()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var definition=JsonUtility.FromJson<Definition>(File.ReadAllText(Root+"/StorybookDefinition.json"));
        var importer=(ModelImporter)AssetImporter.GetAtPath(ModelPath);
        importer.isReadable=true;importer.importAnimation=false;importer.importCameras=false;importer.importLights=false;
        importer.importNormals=ModelImporterNormals.Import;importer.bakeAxisConversion=true;importer.SaveAndReimport();
        var shader=Shader.Find("Crew/Goat Worker Storybook");var inkShader=Shader.Find("Crew/Goat Worker Ink");
        if(shader==null || inkShader==null)throw new InvalidOperationException("Storybook shaders are missing.");
        EnsureFolder(Root+"/Materials");EnsureFolder(Root+"/Meshes");EnsureFolder(Root+"/Prefabs");
        var materials=new Dictionary<string,Material>();
        foreach(var pigment in definition.materials)
        {
            var material=GetMaterial(pigment.name,shader);
            material.SetColor("_BaseColor",ColorFromHex(pigment.baseHex));
            material.SetColor("_ShadowColor",ColorFromHex(pigment.shadowHex));
            material.SetVector("_PaintLightDirection",new Vector4(-.55f,.85f,-.70f,0));
            material.SetFloat("_LitThreshold",.10f);EditorUtility.SetDirty(material);materials.Add(pigment.name,material);
        }
        var ink=GetMaterial("Storybook_Ink",inkShader);
        ink.SetColor("_InkColor",ColorFromHex("292B2B"));ink.SetFloat("_OutlineWidth",definition.parts.Max(p=>p.outlineWidth));
        EditorUtility.SetDirty(ink);
        var source=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath));
        source.transform.position=Vector3.zero;
        var result=new GameObject("GoatFactoryWorker");
        var outlineSources=new List<Mesh>();
        try
        {
            var groups=new Dictionary<string,List<CombineInstance>>();var outlines=new List<CombineInstance>();
            int maskedInkVertices=0;
            var parts=definition.parts.ToDictionary(p=>p.name,p=>p.outlineWidth);
            foreach(var renderer in source.GetComponentsInChildren<MeshRenderer>())
            {
                var mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
                Mesh inkSource=null;
                if(parts.TryGetValue(renderer.name,out float width) && width>0)
                {
                    inkSource=UnityEngine.Object.Instantiate(mesh);
                    var sourceColors=mesh.colors;
                    bool hasWeights=sourceColors.Length==mesh.vertexCount;
                    float partScale=width/definition.parts.Max(p=>p.outlineWidth);
                    var inkColors=new Color[mesh.vertexCount];
                    for(int vertex=0;vertex<mesh.vertexCount;vertex++)
                    {
                        float weight=hasWeights?Mathf.Clamp01(sourceColors[vertex].a):1f;
                        if(weight<.999f)maskedInkVertices++;
                        inkColors[vertex]=new Color(1,1,1,partScale*weight);
                    }
                    inkSource.colors=inkColors;
                    outlineSources.Add(inkSource);
                }
                for(int i=0;i<mesh.subMeshCount;i++)
                {
                    string key=renderer.sharedMaterials[i].name;
                    if(!materials.ContainsKey(key))throw new InvalidOperationException("Unmapped pigment: "+key);
                    if(!groups.TryGetValue(key,out var list)){list=new List<CombineInstance>();groups.Add(key,list);}
                    var item=new CombineInstance {mesh=mesh,subMeshIndex=i,transform=renderer.transform.localToWorldMatrix};list.Add(item);
                    if(inkSource!=null)outlines.Add(new CombineInstance {mesh=inkSource,subMeshIndex=i,transform=renderer.transform.localToWorldMatrix});
                }
            }
            foreach(var group in groups)MakeMeshChild(result,group.Key,group.Value,materials[group.Key],true);
            MakeMeshChild(result,"Contour",outlines,ink,false);
            var renderers=result.GetComponentsInChildren<Renderer>();var bounds=renderers[0].bounds;
            foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
            if(Mathf.Abs(bounds.size.y-2.15f)>.02f)throw new InvalidOperationException("Unexpected model height: "+bounds.size.y);
            PrefabUtility.SaveAsPrefabAsset(result,PrefabPath);AssetDatabase.SaveAssets();
            CapturePreview(result,bounds);
            foreach(var s in new[]{shader,inkShader})
            {
                var errors=ShaderUtil.GetShaderMessages(s).Where(m=>m.severity.ToString()=="Error").ToArray();
                if(errors.Length>0)throw new InvalidOperationException(s.name+": "+string.Join("; ",errors.Select(e=>e.message)));
            }
            long triangles=result.GetComponentsInChildren<MeshFilter>().Where(m=>m.name!="Contour").Sum(m=>(long)m.sharedMesh.triangles.Length/3);
            string report="Goat worker imported and prefab created. Height="+bounds.size.y.ToString("F3")+
                " m; base triangles="+triangles+"; renderers="+renderers.Length+"; masked contour vertices="+maskedInkVertices+"; shader errors=0; rig=none (static pose).";
            Directory.CreateDirectory("ArtSource");File.WriteAllText("ArtSource/StorybookUnityImport.txt",report);Debug.Log(report);
        }
        finally
        {
            foreach(var mesh in outlineSources)UnityEngine.Object.DestroyImmediate(mesh);
            UnityEngine.Object.DestroyImmediate(source);UnityEngine.Object.DestroyImmediate(result);
        }
        AssetDatabase.SaveAssets();AssetDatabase.Refresh();
    }
    private static void MakeMeshChild(GameObject root,string name,List<CombineInstance> instances,Material material,bool shadows)
    {
        if(instances.Count==0)return;
        string path=Root+"/Meshes/"+name+".asset";var stored=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool fresh=stored==null;
        if(fresh)stored=new Mesh {name=name};
        else stored.Clear();
        stored.indexFormat=IndexFormat.UInt32;
        stored.CombineMeshes(instances.ToArray(),true,true);stored.RecalculateBounds();stored.UploadMeshData(false);
        if(fresh)AssetDatabase.CreateAsset(stored,path);
        else EditorUtility.SetDirty(stored);
        var child=new GameObject(name);child.transform.SetParent(root.transform,false);child.AddComponent<MeshFilter>().sharedMesh=stored;
        var renderer=child.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;
        renderer.shadowCastingMode=shadows?ShadowCastingMode.On:ShadowCastingMode.Off;renderer.receiveShadows=false;
    }
    private static void CapturePreview(GameObject model,Bounds bounds)
    {
        var all=model.GetComponentsInChildren<Transform>();var layers=all.Select(t=>t.gameObject.layer).ToArray();
        foreach(var t in all)t.gameObject.layer=30;
        var go=new GameObject("Temporary Storybook Preview Camera");var camera=go.AddComponent<Camera>();
        var rt=new RenderTexture(960,1200,24,RenderTextureFormat.ARGB32);var texture=new Texture2D(960,1200,TextureFormat.RGB24,false);
        var old=RenderTexture.active;
        try
        {
            camera.orthographic=true;camera.orthographicSize=1.325f;
            camera.transform.position=bounds.center+new Vector3(3.35f,2.0f,-6.8f);camera.transform.LookAt(bounds.center);
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=ColorFromHex("E5DEC9");
            camera.cullingMask=1<<30;camera.allowHDR=false;camera.allowMSAA=false;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            camera.targetTexture=rt;rt.Create();
            RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest {destination=rt});
            RenderTexture.active=rt;texture.ReadPixels(new Rect(0,0,960,1200),0,0);texture.Apply();
            File.WriteAllBytes("ArtSource/GoatFactoryWorker_UnityPreview.png",texture.EncodeToPNG());
        }
        finally
        {
            for(int i=0;i<all.Length;i++)all[i].gameObject.layer=layers[i];
            RenderTexture.active=old;camera.targetTexture=null;rt.Release();
            UnityEngine.Object.DestroyImmediate(texture);UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(go);
        }
    }
    private static Material GetMaterial(string name,Shader shader)
    {
        string path=Root+"/Materials/"+name+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(material==null){material=new Material(shader){name=name};AssetDatabase.CreateAsset(material,path);}
        material.shader=shader;return material;
    }
    private static Color ColorFromHex(string hex){ColorUtility.TryParseHtmlString("#"+hex,out var color);return color;}
    private static void EnsureFolder(string path)
    {
        string[] parts=path.Split('/');string current=parts[0];
        for(int i=1;i<parts.Length;i++){string next=current+"/"+parts[i];if(!AssetDatabase.IsValidFolder(next))AssetDatabase.CreateFolder(current,parts[i]);current=next;}
    }
}
