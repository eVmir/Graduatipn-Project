using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class GoatPlayableCharacterInstaller
{
    private const string PrefabPath = "Assets/Characters/GoatFactoryWorker/Prefabs/GoatFactoryWorker.prefab";
    private const string IllustratedScene = "Assets/Scenes/FactoryIllustratedBlockout.unity";
    private const float VisualScale = 1.18f;
    private const float IllustratedCameraSize = 10.3f;

    [MenuItem("Tools/Crew/Install Goat Playable Character")]
    public static void Install()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) throw new FileNotFoundException("Goat character prefab is missing", PrefabPath);
        string previouslyOpenScene = SceneManager.GetActiveScene().path;
        int installed = 0;
        try
        {
            foreach (string path in new[] { IllustratedScene })
            {
                if (!File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var players = UnityEngine.Object.FindObjectsByType<PointAndClickController>(FindObjectsSortMode.None);
                if (players.Length != 1) throw new InvalidOperationException(path + " needs exactly one point-and-click player; found " + players.Length);
                InstallOnPlayer(players[0].gameObject, prefab);
                if (path == IllustratedScene)
                {
                    var camera = Camera.main;
                    if (camera == null || !camera.orthographic) throw new InvalidOperationException("Illustrated scene needs its isometric camera.");
                    camera.orthographicSize = IllustratedCameraSize;
                    InstallFactoryInteractions(players[0].gameObject);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                installed++;
                Debug.Log("Goat player installed in " + path);
            }
            if (installed == 0) throw new InvalidOperationException("No factory scene found.");
            // The illustrated factory is the current game scene.
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(IllustratedScene, true) };
            AssetDatabase.SaveAssets();
            File.WriteAllText("ArtSource/GoatPlayableInstall.txt", "Goat player installed in " + installed + " factory scenes. Build scene: " + IllustratedScene);
        }
        finally
        {
            if (!string.IsNullOrEmpty(previouslyOpenScene) && File.Exists(previouslyOpenScene))
                EditorSceneManager.OpenScene(previouslyOpenScene, OpenSceneMode.Single);
        }
    }

    public static void InstallFactoryInteractions(GameObject player)
    {
        var stations = UnityEngine.Object.FindObjectsByType<BlockoutInteractable>(FindObjectsSortMode.None);
        BlockoutInteractable locker=null, note=null, circuit=null, wrench=null, machine=null;
        foreach (var station in stations)
        {
            if (station.name.Contains("Worker locker")) { locker=station;station.factoryRole=BlockoutInteractable.FactoryRole.Locker; }
            else if (station.name.Contains("Shift desk")) { note=station;station.factoryRole=BlockoutInteractable.FactoryRole.Note; }
            else if (station.name.Contains("Incident press")) { circuit=station;station.factoryRole=BlockoutInteractable.FactoryRole.Circuit; }
            else if (station.name.Contains("Resonance unit")) { wrench=station;station.factoryRole=BlockoutInteractable.FactoryRole.Wrench; }
            else if (station.name.Contains("Maintenance door") || station.name.Contains("Maintenance machine"))
            { machine=station;station.factoryRole=BlockoutInteractable.FactoryRole.Machine;station.name="3D • Maintenance machine"; }
        }
        if (locker==null || note==null || circuit==null || wrench==null || machine==null)
            throw new InvalidOperationException("All five factory stations must be present.");
        // Keep the press approach on the open floor, clear of its collider and raised bay.
        if (circuit.approachPoint != null) circuit.approachPoint.position = new Vector3(0f,.02f,3.2f);

        Transform purple=wrench.transform.Find("Pulse core");
        if (purple!=null) UnityEngine.Object.DestroyImmediate(purple.gameObject);
        Transform existing=wrench.transform.Find("World wrench");
        if (existing!=null) UnityEngine.Object.DestroyImmediate(existing.gameObject);
        var wrenchModel=new GameObject("World wrench");wrenchModel.transform.SetParent(wrench.transform,false);
        wrenchModel.transform.localPosition=new Vector3(0f,2.67f,0f);
        wrenchModel.transform.localRotation=Quaternion.Euler(0f,0f,35f);
        var steel=AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/GoatFactoryWorker/Materials/SB_Steel.mat");
        MakeWrenchPart(wrenchModel.transform,"Handle",PrimitiveType.Cylinder,new Vector3(0f,-.28f,0f),new Vector3(.085f,.44f,.085f),steel);
        MakeWrenchPart(wrenchModel.transform,"Jaw base",PrimitiveType.Cube,new Vector3(0f,.27f,0f),new Vector3(.34f,.12f,.10f),steel);
        MakeWrenchPart(wrenchModel.transform,"Jaw left",PrimitiveType.Cube,new Vector3(-.145f,.43f,0f),new Vector3(.09f,.27f,.10f),steel);
        MakeWrenchPart(wrenchModel.transform,"Jaw right",PrimitiveType.Cube,new Vector3(.145f,.43f,0f),new Vector3(.09f,.27f,.10f),steel);

        Transform existingBolt=machine.transform.Find("Repair bolt");
        if(existingBolt!=null) UnityEngine.Object.DestroyImmediate(existingBolt.gameObject);
        MakeWrenchPart(machine.transform,"Repair bolt",PrimitiveType.Cylinder,new Vector3(0f,1.55f,.39f),new Vector3(.24f,.05f,.24f),steel);
        Transform oldDetails=machine.transform.Find("Machine details");
        if(oldDetails!=null) UnityEngine.Object.DestroyImmediate(oldDetails.gameObject);
        var details=new GameObject("Machine details");
        details.transform.SetParent(machine.transform,false);
        var dark=AssetDatabase.LoadAssetAtPath<Material>("Assets/Blockout/Materials/Blockout_Prop_Inset.mat");
        var amber=AssetDatabase.LoadAssetAtPath<Material>("Assets/Blockout/Materials/Blockout_Prop_Amber.mat");
        MakeWrenchPart(details.transform,"Gauge housing",PrimitiveType.Cube,new Vector3(0f,2.55f,.36f),new Vector3(.72f,.48f,.10f),dark);
        MakeWrenchPart(details.transform,"Gauge needle",PrimitiveType.Cube,new Vector3(.08f,2.54f,.43f),new Vector3(.06f,.25f,.025f),amber);
        for(int i=0;i<3;i++)
            MakeWrenchPart(details.transform,"Vent "+i,PrimitiveType.Cube,new Vector3(0f,.75f+i*.19f,.36f),new Vector3(.88f,.045f,.09f),dark);
        var lamp=machine.transform.Find("Warning lamp")?.GetComponent<Renderer>();
        var game=player.GetComponent<FactoryGame>();
        if(game==null) game=player.AddComponent<FactoryGame>();
        var data=new SerializedObject(game);
        data.FindProperty("sceneCamera").objectReferenceValue=Camera.main;
        data.FindProperty("wrench").objectReferenceValue=wrench;
        data.FindProperty("worldWrench").objectReferenceValue=wrenchModel;
        data.FindProperty("machine").objectReferenceValue=machine;
        data.FindProperty("machineLamp").objectReferenceValue=lamp;
        data.FindProperty("repairedLampMaterial").objectReferenceValue=AssetDatabase.LoadAssetAtPath<Material>("Assets/Blockout/Materials/Blockout_Player_Teal.mat");
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void MakeWrenchPart(Transform parent,string name,PrimitiveType type,Vector3 position,Vector3 scale,Material material)
    {
        var part=GameObject.CreatePrimitive(type);part.name=name;part.transform.SetParent(parent,false);
        part.transform.localPosition=position;part.transform.localScale=scale;
        UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
        if(material!=null)part.GetComponent<Renderer>().sharedMaterial=material;
    }

    public static void InstallOnPlayer(GameObject player, GameObject prefab)
    {
        if (player == null || prefab == null) throw new ArgumentNullException(player == null ? nameof(player) : nameof(prefab));
        var agent = player.GetComponent<NavMeshAgent>();
        var controller = player.GetComponent<PointAndClickController>();
        if (agent == null || controller == null) throw new InvalidOperationException("Player needs its existing agent and click controller.");
        for (int i = player.transform.childCount - 1; i >= 0; i--)
        {
            Transform child = player.transform.GetChild(i);
            if (child.name.StartsWith("Temporary", StringComparison.OrdinalIgnoreCase) ||
                child.name == "GoatFactoryWorker")
                UnityEngine.Object.DestroyImmediate(child.gameObject);
        }

        var visual = (GameObject)PrefabUtility.InstantiatePrefab(prefab, player.scene);
        visual.name = "GoatFactoryWorker";
        visual.transform.SetParent(player.transform, false);
        visual.transform.localPosition = Vector3.zero;
        // The exported mesh faces -Z; the agent's forward direction is +Z.
        visual.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        visual.transform.localScale = Vector3.one * VisualScale;
        var motion = visual.GetComponent<GoatWorkerVisualMotion>();
        if (motion == null) motion = visual.AddComponent<GoatWorkerVisualMotion>();
        var serialized = new SerializedObject(motion);
        serialized.FindProperty("agent").objectReferenceValue = agent;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        agent.height = 2.15f * VisualScale;
        agent.radius = 0.38f;
        agent.updateRotation = true;
        player.name = "Goat factory worker • playable";
    }
}
