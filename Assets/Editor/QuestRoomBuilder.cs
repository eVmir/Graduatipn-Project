using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>Builds the connected workshop extension and hooks its fetch quest into the factory scene.</summary>
public static class QuestRoomBuilder
{
    private const string FactoryScene = "Assets/Scenes/FactoryIllustratedBlockout.unity";
    private const string WorkshopScene = "Assets/Scenes/WorkshopQuestRoom.unity";
    private const string PlayerPrefab = "Assets/Characters/GoatFactoryWorker/Prefabs/GoatFactoryWorker.prefab";
    private const string NavMeshPath = "Assets/Blockout/NavMeshes/WorkshopQuestRoomNavMesh.asset";
    private const string FactoryNavMeshPath = "Assets/Blockout/NavMeshes/FactoryIllustratedBlockoutNavMesh.asset";
    private const string ConnectedWorkshopRootName = "Office room • maintenance";
    private const string GearRoomRootName = "Gear room • connected";
    private const string GearMeshPath = "Assets/Blockout/FactoryGearProfile.asset";
    private static Mesh sharedGearMesh;

    [MenuItem("Tools/Crew/Connect Workshop to Factory")]
    public static void Build()
    {
        Scene factory = EditorSceneManager.OpenScene(FactoryScene, OpenSceneMode.Single);
        InstallFactoryQuestObjects(factory);
        RebuildFactoryNavMesh();
        EditorSceneManager.MarkSceneDirty(factory);
        EditorSceneManager.SaveScene(factory);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EnsureWorkshopBuildScene();
        EditorSceneManager.OpenScene(FactoryScene, OpenSceneMode.Single);
        Debug.Log("The workshop is connected to the factory as one walkable scene; the technician's quest is ready.");
    }

    public static void EnsureWorkshopBuildScene()
    {
        var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>();
        bool factoryFound = false;
        foreach (var scene in EditorBuildSettings.scenes)
        {
            if (scene.path == WorkshopScene) continue;
            scenes.Add(scene);
            if (scene.path == FactoryScene) factoryFound = true;
        }
        if (!factoryFound) scenes.Insert(0, new EditorBuildSettingsScene(FactoryScene, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    public static void InstallFactoryQuestObjects(Scene scene)
    {
        RemoveIfPresent("Quest Story System");
        RemoveIfPresent("Quest • workshop door");
        RemoveIfPresent("Quest • ceramic fuse tray");
        RemoveIfPresent("Workshop • open threshold");
        RemoveIfPresent("Workshop • doorway nav link");
        RemoveIfPresent("Office room • open threshold");
        RemoveIfPresent("Office room • doorway nav link");
        // Clean up the previous NPC-root name so rebuilding does not leave
        // the old floating name tag or duplicate workshop in the scene.
        RemoveIfPresent("Connected workshop • Narin");
        RemoveIfPresent("Connected workshop • technician");
        RemoveIfPresent(ConnectedWorkshopRootName);
        RemoveIfPresent(GearRoomRootName);
        RemoveIfPresent("Gear room • open threshold");
        RemoveIfPresent("Gear room • doorway nav link");
        RemoveIfPresent("Factory Adventure System");
        RemoveIfPresent("Quest • ceramic fuse tray");
        RemoveIfPresent("Old maintenance toolbox");
        RemoveIfPresent("Gear III pickup");
        // These approach markers were created at scene root by older builds.
        // They are separate objects from their interactables, so deleting the
        // interactable alone leaves one new marker behind on every rebuild.
        RemoveIfPresent("Gear III pickup • approach");
        RemoveIfPresent("Teknisyen • approach");
        RemoveIfPresent("Bakım atölyesi • approach");
        RemoveIfPresent("Vardiya teknisyeni");

        EnsureFactoryWorkshopOpening();
        EnsureFactoryGearOpening();

        var story = new GameObject("Quest Story System");
        story.AddComponent<QuestStorySystem>();
        var adventureObject = new GameObject("Factory Adventure System");
        FactoryAdventureSystem adventure = adventureObject.AddComponent<FactoryAdventureSystem>();

        Material frame = LoadMaterial("Assets/Blockout/Materials/Blockout_Prop_Frame.mat");
        Material metal = LoadMaterial("Assets/Blockout/Materials/Blockout_Prop_Metal.mat");
        Material inset = LoadMaterial("Assets/Blockout/Materials/Blockout_Prop_Inset.mat");
        Material amber = LoadMaterial("Assets/Blockout/Materials/Blockout_Prop_Amber.mat");
        Material violet = LoadMaterial("Assets/Blockout/Materials/Blockout_Prop_Anomaly.mat");

        CreateOpenThreshold(frame, amber);
        CreateGearRoom(LoadMaterial("Assets/Blockout/Materials/Blockout_IllustratedFloor.mat"),
            LoadMaterial("Assets/Blockout/Materials/Blockout_Walls.mat"), frame, metal, inset, amber,
            LoadMaterial("Assets/Blockout/Materials/Blockout_Prop_Anomaly.mat"), out Transform[] gearVisuals,
            out Transform gearGateHinge, out Collider gearGateCollider, out NavMeshLink gearGateLink,
            out GameObject[] gearPickups, out Transform gearChestLid);
        CreateGearRoomThreshold(frame, amber);
        CreateConnectedWorkshop(LoadMaterial("Assets/Blockout/Materials/Blockout_IllustratedFloor.mat"),
            LoadMaterial("Assets/Blockout/Materials/Blockout_Walls.mat"), frame, metal, inset, amber,
            LoadMaterial("Assets/Blockout/Materials/Blockout_Player_Teal.mat"), out Transform officeDrawer,
            out GameObject keyVisual, out GameObject reportVisual, out Transform cabinetDoor,
            out GameObject[] officeGearPickups);
        CreateTechnician(null, violet);
        GameObject gearThree = CreateThirdGearToolbox(LoadMaterial("Assets/Blockout/Materials/Blockout_Prop_Metal.mat"),
            LoadMaterial("Assets/Blockout/Materials/Blockout_Prop_Amber.mat"));

        var adventureSerialized = new SerializedObject(adventure);
        adventureSerialized.FindProperty("deskDrawer").objectReferenceValue = officeDrawer;
        adventureSerialized.FindProperty("chestKeyVisual").objectReferenceValue = keyVisual;
        adventureSerialized.FindProperty("reportVisual").objectReferenceValue = reportVisual;
        adventureSerialized.FindProperty("chestLid").objectReferenceValue = gearChestLid;
        SetObjectArray(adventureSerialized.FindProperty("pickupGearVisuals"), gearPickups[0], officeGearPickups[1], gearThree);
        SetTransformArray(adventureSerialized.FindProperty("installedGears"), gearVisuals);
        adventureSerialized.FindProperty("gateHinge").objectReferenceValue = gearGateHinge;
        adventureSerialized.FindProperty("gateCollider").objectReferenceValue = gearGateCollider;
        adventureSerialized.FindProperty("gateLink").objectReferenceValue = gearGateLink;
        adventureSerialized.FindProperty("cabinetDoor").objectReferenceValue = cabinetDoor;
        adventureSerialized.ApplyModifiedPropertiesWithoutUndo();

        ReframeFactoryCamera();
        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static void EnsureFactoryWorkshopOpening()
    {
        RemoveIfPresent("East Wall");
        RemoveIfPresent("East Wall • south section");
        RemoveIfPresent("East Wall • north section");
        RemoveIfPresent("East Wall • opening lintel");
        // The generator adds a short perimeter blocker here. It crosses the
        // doorway at ankle height, so remove it and let the split wall define
        // the room edge while leaving the threshold floor completely clear.
        RemoveIfPresent("Room boundary • right");

        Material wall = LoadMaterial("Assets/Blockout/Materials/Blockout_Walls.mat");
        // Continue the south section down to the workshop's lower wall corner.
        // The opening's north edge stays fixed at z = -3.8.
        AddBlock(null, "East Wall • south section", new Vector3(9.7f, 2.575f, -6.75f), new Vector3(0.3f, 5.15f, 5.9f), wall);
        AddBlock(null, "East Wall • north section", new Vector3(9.7f, 2.575f, 3.675f), new Vector3(0.3f, 5.15f, 10.55f), wall);
        AddBlock(null, "East Wall • opening lintel", new Vector3(9.7f, 4.275f, -2.7f), new Vector3(0.3f, 1.75f, 2.2f), wall);
    }

    private static void EnsureFactoryGearOpening()
    {
        RemoveIfPresent("West Wall");
        RemoveIfPresent("West Wall • south section");
        RemoveIfPresent("West Wall • north section");
        RemoveIfPresent("West Wall • opening lintel");
        RemoveIfPresent("Room boundary • left");
        Material wall = LoadMaterial("Assets/Blockout/Materials/Blockout_Walls.mat");
        AddBlock(null, "West Wall • south section", new Vector3(-9.7f, 2.575f, -6.75f), new Vector3(0.3f, 5.15f, 5.9f), wall);
        AddBlock(null, "West Wall • north section", new Vector3(-9.7f, 2.575f, 3.675f), new Vector3(0.3f, 5.15f, 10.55f), wall);
        AddBlock(null, "West Wall • opening lintel", new Vector3(-9.7f, 4.275f, -2.7f), new Vector3(0.3f, 1.75f, 2.2f), wall);
    }

    private static void CreateOpenThreshold(Material frame, Material amber)
    {
        CreateOpenThresholdAt(9.7f, "Office room • open threshold", "Office room • doorway nav link", frame, amber);
    }

    private static void CreateGearRoomThreshold(Material frame, Material amber)
    {
        CreateOpenThresholdAt(-9.7f, "Gear room • open threshold", "Gear room • doorway nav link", frame, amber);
    }

    private static void CreateOpenThresholdAt(float x, string thresholdName, string linkName, Material frame, Material amber)
    {
        var threshold = new GameObject(thresholdName);
        threshold.transform.position = new Vector3(x, 0f, -2.7f);
        threshold.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        AddPart(threshold.transform, "Threshold • left post", PrimitiveType.Cube,
            new Vector3(-1.05f, 1.7f, 0f), new Vector3(0.2f, 3.4f, 0.2f), frame);
        AddPart(threshold.transform, "Threshold • right post", PrimitiveType.Cube,
            new Vector3(1.05f, 1.7f, 0f), new Vector3(0.2f, 3.4f, 0.2f), frame);
        AddPart(threshold.transform, "Threshold • lintel", PrimitiveType.Cube,
            new Vector3(0f, 3.5f, 0f), new Vector3(2.2f, 0.2f, 0.22f), amber);

        // Keep movement connected even when NavMesh erosion separates the two floors.
        var linkObject = new GameObject(linkName);
        linkObject.transform.position = threshold.transform.position;
        linkObject.transform.rotation = threshold.transform.rotation;
        var link = linkObject.AddComponent<NavMeshLink>();
        link.startPoint = new Vector3(0f, 0.05f, -0.85f);
        link.endPoint = new Vector3(0f, 0.05f, 0.85f);
        link.width = 2f;
        link.bidirectional = true;
        link.autoUpdate = true;
        link.activated = true;
    }

    private static void CreateConnectedWorkshop(Material floorMat, Material wallMat, Material frame,
        Material metal, Material inset, Material amber, Material teal, out Transform deskDrawer,
        out GameObject keyVisual, out GameObject reportVisual, out Transform cabinetDoor,
        out GameObject[] gearPickups)
    {
        var rootObject = new GameObject(ConnectedWorkshopRootName);
        rootObject.transform.position = new Vector3(14.7f, 0f, -2.7f);
        rootObject.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        Transform root = rootObject.transform;

        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "3D • Connected workshop floor";
        floor.transform.SetParent(root, false);
        // Extend the floor through the factory wall. The overlap keeps both the
        // walkable surface and the baked NavMesh continuous at the doorway.
        floor.transform.localPosition = new Vector3(0f, 0.003f, -0.5f);
        floor.transform.localScale = new Vector3(1.4f, 1f, 1.1f);
        floor.GetComponent<Renderer>().sharedMaterial = floorMat;
        floor.AddComponent<BlockoutWalkable>();

        AddBlock(root, "Workshop outer wall", new Vector3(0f, 2.2f, 4.85f), new Vector3(14f, 4.4f, 0.3f), wallMat);
        AddBlock(root, "Workshop north wall", new Vector3(-6.85f, 2.2f, 0f), new Vector3(0.3f, 4.4f, 10f), wallMat);
        AddBlock(root, "Workshop south wall", new Vector3(6.85f, 2.2f, 0f), new Vector3(0.3f, 4.4f, 10f), wallMat);
        AddBlock(root, "Workshop outer beam", new Vector3(0f, 4.45f, 4.65f), new Vector3(14f, 0.22f, 0.5f), frame);
        AddBlock(root, "Workshop north beam", new Vector3(-6.65f, 4.45f, 0f), new Vector3(0.5f, 0.22f, 10f), frame);
        AddBlock(root, "Workshop south beam", new Vector3(6.65f, 4.45f, 0f), new Vector3(0.5f, 0.22f, 10f), frame);

        AddBlock(root, "Service board", new Vector3(-4.55f, 2.4f, 4.62f), new Vector3(2.5f, 1.18f, 0.08f), frame);
        AddBlock(root, "Board paper", new Vector3(-4.55f, 2.42f, 4.55f), new Vector3(2.12f, 0.83f, 0.04f), metal);
        AddBlock(root, "Board status stripe", new Vector3(-4.55f, 2.72f, 4.51f), new Vector3(1.48f, 0.07f, 0.035f), amber);
        AddBlock(root, "Repair bench base", new Vector3(0.75f, 0.56f, 3.45f), new Vector3(4.2f, 1.02f, 1.15f), frame);
        AddBlock(root, "Repair bench top", new Vector3(0.75f, 1.12f, 3.45f), new Vector3(4.45f, 0.16f, 1.32f), metal);
        AddBlock(root, "Bench inset", new Vector3(0.75f, 1.22f, 3.45f), new Vector3(1.42f, 0.045f, 0.48f), inset);
        AddBlock(root, "Diagnostic screen", new Vector3(1.95f, 1.57f, 3.85f), new Vector3(0.86f, 0.66f, 0.08f), teal);
        GameObject cabinetA = AddBlock(root, "Parts cabinet A", new Vector3(5.2f, 1.2f, 1.5f), new Vector3(1.1f, 2.4f, 0.75f), frame);
        cabinetA.layer = 2;
        // Place the code cabinet on the left long wall as the player enters.
        // Rotate its front toward the center of the workshop.
        var cabinet = new GameObject("Parts cabinet B");
        cabinet.transform.SetParent(root, false);
        cabinet.transform.localPosition = new Vector3(-6.15f, 1.35f, -1f);
        cabinet.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);

        AddCabinetBlock(cabinet.transform, "Code cabinet rear panel", new Vector3(0f, 0f, 0.435f),
            new Vector3(1.5f, 2.7f, 0.08f), inset);
        AddCabinetBlock(cabinet.transform, "Code cabinet left side", new Vector3(-0.71f, 0f, 0f),
            new Vector3(0.08f, 2.7f, 0.95f), frame);
        AddCabinetBlock(cabinet.transform, "Code cabinet right side", new Vector3(0.71f, 0f, 0f),
            new Vector3(0.08f, 2.7f, 0.95f), frame);
        AddCabinetBlock(cabinet.transform, "Code cabinet top", new Vector3(0f, 1.31f, 0f),
            new Vector3(1.5f, 0.08f, 0.95f), metal);
        AddCabinetBlock(cabinet.transform, "Code cabinet bottom", new Vector3(0f, -1.31f, 0f),
            new Vector3(1.5f, 0.08f, 0.95f), metal);
        AddCabinetBlock(cabinet.transform, "Code cabinet shelf", new Vector3(0f, -0.42f, 0f),
            new Vector3(1.32f, 0.07f, 0.82f), metal);
        AddCabinetBlock(cabinet.transform, "Code cabinet inner light", new Vector3(0f, 1.12f, 0.37f),
            new Vector3(1.1f, 0.045f, 0.035f), amber);

        var cabinetHinge = new GameObject("Code cabinet hinge");
        cabinetHinge.transform.SetParent(cabinet.transform, false);
        cabinetHinge.transform.localPosition = new Vector3(-0.71f, 0f, -0.48f);
        AddCabinetBlock(cabinetHinge.transform, "Code cabinet door", new Vector3(0.71f, 0f, 0f),
            new Vector3(1.42f, 2.5f, 0.08f), frame);
        AddCabinetBlock(cabinetHinge.transform, "Code cabinet door inset", new Vector3(0.71f, 0f, -0.052f),
            new Vector3(1.18f, 2.22f, 0.025f), metal);
        AddCabinetBlock(cabinetHinge.transform, "Code cabinet keypad", new Vector3(0.72f, -0.12f, -0.074f),
            new Vector3(0.32f, 0.55f, 0.035f), inset);
        AddCabinetBlock(cabinetHinge.transform, "Code cabinet keypad display", new Vector3(0.72f, 0.27f, -0.098f),
            new Vector3(0.23f, 0.13f, 0.025f), amber);
        AddCabinetBlock(cabinetHinge.transform, "Code cabinet handle", new Vector3(1.22f, 0f, -0.085f),
            new Vector3(0.07f, 0.46f, 0.07f), amber);
        cabinetDoor = cabinetHinge.transform;
        BlockoutInteractable cabinetInteraction = AddPuzzleTrigger(root, "Code cabinet interaction",
            new Vector3(-6.15f, 1.35f, -1f), new Vector3(1.9f, 2.8f, 1.45f),
            "codeCabinet", new Vector3(-4.25f, 0.02f, -1f));
        cabinetInteraction.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
        AddBlock(root, "Cabinet label", new Vector3(4.62f, 1.94f, 1.5f), new Vector3(0.035f, 0.18f, 0.34f), amber);
        CreateEntryArch(root, frame, amber);
        CreateOfficePuzzleProps(root, frame, metal,
            LoadMaterial("Assets/Blockout/Materials/Blockout_Prop_Paper.mat"), amber,
            LoadMaterial("Assets/Blockout/Materials/Blockout_DarkMetal.mat"),
            LoadMaterial("Assets/Blockout/Materials/Blockout_Prop_Anomaly.mat"),
            out deskDrawer, out keyVisual, out reportVisual, out gearPickups);
        CreateWorkshopLighting(root);
    }

    private static void CreateOfficePuzzleProps(Transform root, Material frame, Material metal, Material paper,
        Material amber, Material ink, Material violet, out Transform deskDrawer, out GameObject keyVisual,
        out GameObject reportVisual, out GameObject[] gearPickups)
    {
        GameObject deskBase = AddBlock(root, "Office desk base", new Vector3(-3.8f, 0.62f, 1.2f), new Vector3(4.05f, 1.15f, 1.52f), frame);
        deskBase.layer = 2;
        GameObject deskTop = AddBlock(root, "Office desk top", new Vector3(-3.8f, 1.27f, 1.2f), new Vector3(4.35f, 0.16f, 1.72f), metal);
        deskTop.layer = 2;
        deskDrawer = AddBlock(root, "Office desk drawer", new Vector3(-3.8f, 0.92f, 0.29f), new Vector3(2.8f, 0.42f, 0.48f), metal).transform;
        deskDrawer.gameObject.layer = 2;
        AddPuzzleTrigger(root, "Office desk drawer interaction", new Vector3(-3.8f, 0.92f, 0.21f),
            new Vector3(2.95f, 0.62f, 0.78f), "officeDrawer", new Vector3(-2.05f, 0.02f, -0.05f));
        AddPart(root, "Desk pull", PrimitiveType.Cube, new Vector3(-3.8f, 0.92f, -0.02f), new Vector3(0.62f, 0.08f, 0.06f), amber);

        keyVisual = CreatePickup(root, "Chest key", new Vector3(-3.8f, 1.39f, 0.9f), "chestKey", metal, amber);
        keyVisual.SetActive(false);
        AddPart(root, "Maintenance report backing", PrimitiveType.Cube,
            new Vector3(-3.25f, 1.375f, 1.15f), new Vector3(1.06f, 0.07f, 0.76f), amber);
        reportVisual = CreateReportPickup(root, new Vector3(-3.25f, 1.425f, 1.15f), paper, ink, amber);
        AddPart(root, "Office ledger stack", PrimitiveType.Cube, new Vector3(-4.45f, 1.38f, 1.22f), new Vector3(0.55f, 0.05f, 0.52f), paper);
        AddPart(root, "Office paper clip", PrimitiveType.Cylinder, new Vector3(-2.8f, 1.39f, 1.4f), new Vector3(0.08f, 0.025f, 0.08f), amber);

        AddPart(root, "Cabinet status lamp", PrimitiveType.Sphere,
            new Vector3(-5.6f, 2.76f, -1f), new Vector3(0.16f, 0.16f, 0.12f), amber).layer = 2;
        GameObject gearTwo = CreatePickup(root, "Gear II pickup", new Vector3(-6.15f, 1.22f, -1f), "gear2", metal, violet);
        gearTwo.SetActive(false);
        gearPickups = new[] { null, gearTwo };

        AddBlock(root, "Office divider file stack", new Vector3(-0.5f, 0.35f, 4.15f), new Vector3(2.1f, 0.7f, 0.4f), paper);
    }

    private static GameObject CreateReportPickup(Transform parent, Vector3 position, Material paper,
        Material ink, Material accent)
    {
        var report = new GameObject("Maintenance report");
        report.transform.SetParent(parent, false);
        report.transform.localPosition = position;

        AddPart(report.transform, "Report sheet", PrimitiveType.Cube, Vector3.zero,
            new Vector3(0.92f, 0.035f, 0.62f), paper);
        AddPart(report.transform, "Report header", PrimitiveType.Cube, new Vector3(0f, 0.021f, 0.19f),
            new Vector3(0.7f, 0.012f, 0.045f), ink);
        AddPart(report.transform, "Report text line 1", PrimitiveType.Cube, new Vector3(-0.04f, 0.021f, 0.105f),
            new Vector3(0.62f, 0.012f, 0.022f), ink);
        AddPart(report.transform, "Report text line 2", PrimitiveType.Cube, new Vector3(0.03f, 0.021f, 0.045f),
            new Vector3(0.76f, 0.012f, 0.022f), ink);
        AddPart(report.transform, "Report text line 3", PrimitiveType.Cube, new Vector3(-0.02f, 0.021f, -0.02f),
            new Vector3(0.66f, 0.012f, 0.022f), ink);
        AddPart(report.transform, "Report text line 4", PrimitiveType.Cube, new Vector3(0.045f, 0.021f, -0.085f),
            new Vector3(0.72f, 0.012f, 0.022f), ink);
        AddPart(report.transform, "Report text line 5", PrimitiveType.Cube, new Vector3(-0.01f, 0.021f, -0.15f),
            new Vector3(0.58f, 0.012f, 0.022f), ink);
        AddPart(report.transform, "Report stamp", PrimitiveType.Cube, new Vector3(0.31f, 0.022f, -0.22f),
            new Vector3(0.16f, 0.014f, 0.1f), accent);

        AddPuzzleTrigger(report.transform, "Maintenance report interaction", Vector3.zero,
            new Vector3(1.15f, 0.8f, 0.9f), "maintenanceReport",
            new Vector3(1.2f, -1.405f, -1.2f));
        return report;
    }

    private static GameObject CreatePickup(Transform parent, string name, Vector3 position, string action,
        Material baseMaterial, Material accentMaterial)
    {
        var pickup = new GameObject(name);
        pickup.transform.SetParent(parent, false);
        pickup.transform.localPosition = position;
        bool isGear = name.StartsWith("Gear ");
        if (isGear)
        {
            GameObject gear = CreateGearVisual(pickup.transform, name + " model", Vector3.zero, 0.48f, baseMaterial, accentMaterial);
            gear.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }
        else
        {
            AddPart(pickup.transform, name + " body", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.42f, 0.08f, 0.42f), baseMaterial);
            AddPart(pickup.transform, name + " hub", PrimitiveType.Cylinder, new Vector3(0f, 0.07f, 0f), new Vector3(0.16f, 0.035f, 0.16f), accentMaterial);
        }
        Vector3 triggerSize = isGear ? new Vector3(1.25f, 0.85f, 1.25f) : new Vector3(0.7f, 0.7f, 0.7f);
        AddPuzzleTrigger(pickup.transform, name + " interaction", Vector3.zero, triggerSize, action, Vector3.zero);
        return pickup;
    }

    private static BlockoutInteractable AddPuzzleTrigger(Transform parent, string name, Vector3 position,
        Vector3 size, string action, Vector3 approach)
    {
        var target = new GameObject(name);
        target.transform.SetParent(parent, false);
        target.transform.localPosition = position;
        var collider = target.AddComponent<BoxCollider>();
        collider.isTrigger = true;
        collider.size = size;
        var interactable = target.AddComponent<BlockoutInteractable>();
        interactable.adventureAction = action;
        interactable.approachPoint = AddApproachPoint(parent, name + " • approach", approach);
        return interactable;
    }

    private static void CreateGearRoom(Material floorMat, Material wallMat, Material frame, Material metal,
        Material inset, Material amber, Material gearMat, out Transform[] gearVisuals,
        out Transform gateHinge, out Collider gateCollider, out NavMeshLink gateLink, out GameObject[] gearPickups,
        out Transform chestLid)
    {
        var roomObject = new GameObject(GearRoomRootName);
        roomObject.transform.position = new Vector3(-14.7f, 0f, -2.7f);
        roomObject.transform.rotation = Quaternion.Euler(0f, 270f, 0f);
        Transform root = roomObject.transform;

        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "3D • Gear room walkable floor";
        floor.transform.SetParent(root, false);
        floor.transform.localPosition = new Vector3(0f, 0.003f, -0.5f);
        floor.transform.localScale = new Vector3(1.4f, 1f, 1.1f);
        floor.GetComponent<Renderer>().sharedMaterial = floorMat;
        floor.AddComponent<BlockoutWalkable>();

        // Cut away the camera-facing wall in the middle so the machinery can be read clearly.
        AddBlock(root, "Gear room north wall • front cutaway left", new Vector3(-6.85f, 2.2f, -4.15f), new Vector3(0.3f, 4.4f, 1.7f), wallMat);
        AddBlock(root, "Gear room north wall • front cutaway right", new Vector3(-6.85f, 2.2f, 4.75f), new Vector3(0.3f, 4.4f, 0.5f), wallMat);
        AddBlock(root, "Gear room south wall", new Vector3(6.85f, 2.2f, 0f), new Vector3(0.3f, 4.4f, 10f), wallMat);
        AddBlock(root, "Gear room north beam", new Vector3(-6.65f, 4.45f, 0f), new Vector3(0.5f, 0.22f, 10f), frame);
        AddBlock(root, "Gear room south beam", new Vector3(6.65f, 4.45f, 0f), new Vector3(0.5f, 0.22f, 10f), frame);

        // Split the far wall around a wide mechanical gate.
        AddBlock(root, "Gear room far wall • north", new Vector3(-4.65f, 2.2f, 4.85f), new Vector3(4.7f, 4.4f, 0.3f), wallMat);
        AddBlock(root, "Gear room far wall • south", new Vector3(4.65f, 2.2f, 4.85f), new Vector3(4.7f, 4.4f, 0.3f), wallMat);
        AddBlock(root, "Gear room far wall • lintel", new Vector3(0f, 3.8f, 4.85f), new Vector3(4.6f, 1.2f, 0.3f), wallMat);
        AddBlock(root, "Gear room far beam", new Vector3(0f, 4.45f, 4.65f), new Vector3(14f, 0.22f, 0.5f), frame);

        // A walkable service passage sits beyond the gate without adding another room.
        GameObject passage = GameObject.CreatePrimitive(PrimitiveType.Plane);
        passage.name = "Gear room • service passage floor";
        passage.transform.SetParent(root, false);
        passage.transform.localPosition = new Vector3(0f, 0.003f, 10.2f);
        passage.transform.localScale = new Vector3(0.46f, 1f, 1.12f);
        passage.GetComponent<Renderer>().sharedMaterial = floorMat;
        passage.AddComponent<BlockoutWalkable>();
        AddBlock(root, "Gear room • passage rail north", new Vector3(-2.2f, 0.45f, 9.8f), new Vector3(0.12f, 0.9f, 9.5f), frame);
        AddBlock(root, "Gear room • passage rail south", new Vector3(2.2f, 0.45f, 9.8f), new Vector3(0.12f, 0.9f, 9.5f), frame);

        // The board sits just inside the cutaway wall and faces the fixed game camera.
        AddBlock(root, "Gear drive housing", new Vector3(-5.98f, 2.45f, 0.3f), new Vector3(0.28f, 3.55f, 7.35f), frame);
        AddBlock(root, "Gear drive panel", new Vector3(-6.17f, 2.45f, 0.3f), new Vector3(0.12f, 3.2f, 7.08f), inset);
        AddBlock(root, "Gear drive pipe A", new Vector3(-6.22f, 0.84f, -3.35f), new Vector3(0.18f, 0.22f, 1.2f), metal);
        AddBlock(root, "Gear drive pipe B", new Vector3(-6.22f, 3.99f, 3.95f), new Vector3(0.18f, 0.22f, 1.2f), metal);

        float[] positions = { -2.1f, 0.35f, 2.8f };
        float[] radii = { 1.15f, 0.88f, 0.62f };
        gearVisuals = new Transform[3];
        for (int i = 0; i < 3; i++)
        {
            Vector3 socketPosition = new Vector3(-6.27f, 2.52f, positions[i]);
            var socket = new GameObject("Gear socket " + (i + 1));
            socket.transform.SetParent(root, false);
            socket.transform.localPosition = socketPosition;
            CreateGearSocketVisual(socket.transform, "Empty toothed socket", radii[i] * 1.08f, metal, amber);

            Vector3 gearPosition = new Vector3(-6.42f, 2.52f, positions[i]);
            var gear = CreateGearVisual(root, "Gear " + (i + 1) + " installed", gearPosition, radii[i], gearMat, amber);
            gear.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            gearVisuals[i] = gear.transform;
            gear.SetActive(false);
            AddPuzzleTrigger(root, "Gear slot " + (i + 1) + " interaction",
                new Vector3(-5.92f, 2.52f, positions[i]),
                new Vector3(1.25f, radii[i] * 2.1f, radii[i] * 2.1f), "gearSlot" + (i + 1),
                new Vector3(-4.5f, 0.02f, positions[i]));
        }

        // Locked access gate and its clear walking link.
        var hinge = new GameObject("Mechanical gate hinge");
        hinge.transform.SetParent(root, false);
        hinge.transform.localPosition = new Vector3(-1.95f, 1.5f, 4.62f);
        GameObject gateLeaf = AddBlock(hinge.transform, "Mechanical gate leaf", new Vector3(1.95f, 0f, 0f),
            new Vector3(3.9f, 3f, 0.16f), frame);
        gateLeaf.layer = 2; // The gate stays physically solid until opened; the click trigger remains reachable.
        gateHinge = hinge.transform;
        gateCollider = gateLeaf.GetComponent<Collider>();
        AddPuzzleTrigger(root, "Mechanical gate interaction", new Vector3(0f, 1.45f, 4.35f),
            new Vector3(3.8f, 2.9f, 0.45f), "gearGate", new Vector3(0f, 0.02f, 2.7f));
        var linkObject = new GameObject("Mechanical gate nav link");
        linkObject.transform.SetParent(root, false);
        linkObject.transform.localPosition = new Vector3(0f, 0f, 4.85f);
        gateLink = linkObject.AddComponent<NavMeshLink>();
        gateLink.startPoint = new Vector3(0f, 0.05f, -1.1f);
        gateLink.endPoint = new Vector3(0f, 0.05f, 1.1f);
        gateLink.width = 3.2f;
        gateLink.bidirectional = true;
        gateLink.autoUpdate = true;
        gateLink.activated = false;

        var chest = new GameObject("Locked gear chest");
        chest.transform.SetParent(root, false);
        chest.transform.localPosition = new Vector3(4.5f, 0.08f, -2.8f);
        GameObject chestBase = AddBlock(chest.transform, "Chest base", Vector3.zero, new Vector3(1.55f, 0.8f, 1.05f), frame);
        chestBase.layer = 2; // Keep the collider for navigation, but let the click trigger receive clicks.
        var lid = new GameObject("Chest lid hinge");
        lid.transform.SetParent(chest.transform, false);
        lid.transform.localPosition = new Vector3(0f, 0.39f, 0.49f);
        GameObject chestLidObject = AddBlock(lid.transform, "Chest lid", new Vector3(0f, 0.22f, -0.49f), new Vector3(1.58f, 0.22f, 1.05f), metal);
        chestLidObject.layer = 2;
        chestLid = lid.transform;
        AddPuzzleTrigger(root, "Locked gear chest interaction", new Vector3(4.5f, 0.55f, -3.45f),
            new Vector3(1.8f, 1.1f, 1f), "gearChest", new Vector3(2.8f, 0.02f, -3.1f));
        GameObject gearOne = CreatePickup(root, "Gear I pickup", new Vector3(4.5f, 0.58f, -2.8f), "gear1", gearMat, amber);
        gearOne.SetActive(false);
        gearPickups = new[] { gearOne };

    }

    private static GameObject CreateGearVisual(Transform parent, string name, Vector3 position, float radius,
        Material body, Material accent)
    {
        var gear = new GameObject(name);
        gear.transform.SetParent(parent, false);
        gear.transform.localPosition = position;
        gear.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        gear.transform.localScale = Vector3.one * radius;

        var filter = gear.AddComponent<MeshFilter>();
        filter.sharedMesh = GetGearMesh();
        var renderer = gear.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = body;

        for (int i = 0; i < 6; i++)
        {
            GameObject spoke = AddPart(gear.transform, "Gear spoke", PrimitiveType.Cube,
                new Vector3(0f, 0f, 0.105f), new Vector3(0.11f, 0.7f, 0.1f), accent);
            spoke.transform.localRotation = Quaternion.Euler(0f, 0f, i * 60f);
            GameObject reverseSpoke = AddPart(gear.transform, "Gear reverse spoke", PrimitiveType.Cube,
                new Vector3(0f, 0f, -0.105f), new Vector3(0.11f, 0.7f, 0.1f), accent);
            reverseSpoke.transform.localRotation = Quaternion.Euler(0f, 0f, i * 60f);
        }
        AddPart(gear.transform, "Gear hub", PrimitiveType.Cylinder, Vector3.zero,
            new Vector3(0.42f, 0.2f, 0.42f), accent).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI / 4f;
            AddPart(gear.transform, "Gear face bolt", PrimitiveType.Sphere,
                new Vector3(Mathf.Cos(angle) * 0.68f, Mathf.Sin(angle) * 0.68f, 0.12f),
                Vector3.one * 0.075f, accent);
            AddPart(gear.transform, "Gear reverse face bolt", PrimitiveType.Sphere,
                new Vector3(Mathf.Cos(angle) * 0.68f, Mathf.Sin(angle) * 0.68f, -0.12f),
                Vector3.one * 0.075f, accent);
        }
        return gear;
    }

    private static GameObject CreateGearSocketVisual(Transform parent, string name, float radius,
        Material body, Material accent)
    {
        var socket = new GameObject(name);
        socket.transform.SetParent(parent, false);
        socket.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
        socket.transform.localScale = Vector3.one * radius;
        var filter = socket.AddComponent<MeshFilter>();
        filter.sharedMesh = GetGearMesh();
        var renderer = socket.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = body;
        AddPart(socket.transform, "Socket center pin", PrimitiveType.Cylinder,
            new Vector3(0f, 0f, 0.12f), new Vector3(0.28f, 0.16f, 0.28f), accent)
            .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        return socket;
    }

    private static Mesh GetGearMesh()
    {
        if (sharedGearMesh != null) return sharedGearMesh;
        sharedGearMesh = AssetDatabase.LoadAssetAtPath<Mesh>(GearMeshPath);
        if (sharedGearMesh != null) return sharedGearMesh;

        sharedGearMesh = BuildGearMesh();
        AssetDatabase.CreateAsset(sharedGearMesh, GearMeshPath);
        EditorUtility.SetDirty(sharedGearMesh);
        return sharedGearMesh;
    }

    private static Mesh BuildGearMesh()
    {
        const int teeth = 16;
        const int samplesPerTooth = 6;
        const float rootRadius = 0.8f;
        const float innerRadius = 0.23f;
        const float halfThickness = 0.08f;
        int count = teeth * samplesPerTooth;
        var vertices = new Vector3[count * 4];
        var triangles = new System.Collections.Generic.List<int>(count * 24);

        for (int i = 0; i < count; i++)
        {
            float phase = (i % samplesPerTooth) / (float)samplesPerTooth;
            float radius = phase < 0.17f || phase > 0.83f ? rootRadius : 1f;
            float angle = i * Mathf.PI * 2f / count;
            float x = Mathf.Cos(angle);
            float y = Mathf.Sin(angle);
            vertices[i] = new Vector3(x * radius, y * radius, halfThickness);
            vertices[count + i] = new Vector3(x * innerRadius, y * innerRadius, halfThickness);
            vertices[count * 2 + i] = new Vector3(x * radius, y * radius, -halfThickness);
            vertices[count * 3 + i] = new Vector3(x * innerRadius, y * innerRadius, -halfThickness);
        }

        for (int i = 0; i < count; i++)
        {
            int next = (i + 1) % count;
            int frontOuter = i;
            int frontInner = count + i;
            int backOuter = count * 2 + i;
            int backInner = count * 3 + i;
            int frontOuterNext = next;
            int frontInnerNext = count + next;
            int backOuterNext = count * 2 + next;
            int backInnerNext = count * 3 + next;

            triangles.AddRange(new[] { frontOuter, frontOuterNext, frontInnerNext, frontOuter, frontInnerNext, frontInner });
            triangles.AddRange(new[] { backOuter, backInnerNext, backOuterNext, backOuter, backInner, backInnerNext });
            triangles.AddRange(new[] { frontOuter, backOuter, backOuterNext, frontOuter, backOuterNext, frontOuterNext });
            triangles.AddRange(new[] { frontInner, frontInnerNext, backInnerNext, frontInner, backInnerNext, backInner });
        }

        var mesh = new Mesh { name = "Factory gear • 16 tooth profile" };
        mesh.vertices = vertices;
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static GameObject CreateThirdGearToolbox(Material metal, Material amber)
    {
        var box = new GameObject("Old maintenance toolbox");
        box.transform.position = new Vector3(-6.1f, 0.35f, 5.8f);
        AddPart(box.transform, "Toolbox body", PrimitiveType.Cube, Vector3.zero, new Vector3(1.45f, 0.65f, 0.85f), metal);
        AddPart(box.transform, "Toolbox lid", PrimitiveType.Cube, new Vector3(0f, 0.36f, 0f), new Vector3(1.5f, 0.16f, 0.9f), amber);
        BlockoutInteractable pickup = AddPuzzleTrigger(null, "Gear III pickup", new Vector3(-6.1f, 0.5f, 5.8f),
            new Vector3(1.7f, 1.2f, 1.2f), "gear3", new Vector3(-5.1f, 0.02f, 5.4f));
        GameObject gear = CreateGearVisual(pickup.transform, "Gear III on toolbox", new Vector3(0f, 0.38f, 0f),
            0.48f, metal, amber);
        gear.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        return pickup.gameObject;
    }

    private static void SetObjectArray(SerializedProperty property, params GameObject[] values)
    {
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    private static void SetTransformArray(SerializedProperty property, Transform[] values)
    {
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    private static void CreateWorkshopLighting(Transform parent)
    {
        var taskLightObject = new GameObject("Workshop • warm task lamp");
        taskLightObject.transform.SetParent(parent, false);
        taskLightObject.transform.localPosition = new Vector3(-1.1f, 3.65f, 1.6f);
        var taskLight = taskLightObject.AddComponent<Light>();
        taskLight.type = LightType.Point;
        taskLight.color = new Color(1f, 0.63f, 0.32f);
        taskLight.intensity = 5f;
        taskLight.range = 8f;
        taskLight.shadows = LightShadows.None;
    }

    private static void ReframeFactoryCamera()
    {
        Camera camera = Camera.main;
        if (camera == null) return;
        camera.orthographic = true;
        camera.orthographicSize = 18.5f;
        Vector3 target = new Vector3(0f, 4f, -0.4f);
        camera.transform.position = new Vector3(-17f, 40f, -31f);
        camera.transform.rotation = Quaternion.LookRotation(target - camera.transform.position, Vector3.up);
    }

    private static void RebuildFactoryNavMesh()
    {
        var surface = Object.FindFirstObjectByType<NavMeshSurface>();
        if (surface == null) return;
        surface.BuildNavMesh();
        if (AssetDatabase.LoadAssetAtPath<NavMeshData>(FactoryNavMeshPath) != null)
            AssetDatabase.DeleteAsset(FactoryNavMeshPath);
        AssetDatabase.CreateAsset(surface.navMeshData, FactoryNavMeshPath);
        EditorUtility.SetDirty(surface);
    }

    private static void BuildWorkshopScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        scene.name = "WorkshopQuestRoom";
        var root = new GameObject("BAKIM ATÖLYESİ");

        Material floorMat = LoadMaterial("Assets/Blockout/Materials/Blockout_IllustratedFloor.mat");
        Material wallMat = LoadMaterial("Assets/Blockout/Materials/Blockout_Walls.mat");
        Material frame = LoadMaterial("Assets/Blockout/Materials/Blockout_Prop_Frame.mat");
        Material metal = LoadMaterial("Assets/Blockout/Materials/Blockout_Prop_Metal.mat");
        Material inset = LoadMaterial("Assets/Blockout/Materials/Blockout_Prop_Inset.mat");
        Material amber = LoadMaterial("Assets/Blockout/Materials/Blockout_Prop_Amber.mat");
        Material violet = LoadMaterial("Assets/Blockout/Materials/Blockout_Prop_Anomaly.mat");
        Material teal = LoadMaterial("Assets/Blockout/Materials/Blockout_Player_Teal.mat");

        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "3D • Workshop walkable floor";
        floor.transform.SetParent(root.transform, false);
        floor.transform.localScale = new Vector3(1.4f, 1f, 1f);
        floor.GetComponent<Renderer>().sharedMaterial = floorMat;
        floor.AddComponent<BlockoutWalkable>();

        AddBlock(root.transform, "Back wall", new Vector3(0f, 2.2f, 4.85f), new Vector3(14f, 4.4f, 0.3f), wallMat);
        AddBlock(root.transform, "Right wall", new Vector3(6.85f, 2.2f, 0f), new Vector3(0.3f, 4.4f, 10f), wallMat);
        AddBlock(root.transform, "Back wall beam", new Vector3(0f, 4.45f, 4.65f), new Vector3(14f, 0.22f, 0.5f), frame);
        AddBlock(root.transform, "Right wall beam", new Vector3(6.65f, 4.45f, 0f), new Vector3(0.5f, 0.22f, 10f), frame);

        // A different, workshop-like silhouette: notice board, repair bench, and parts cabinets.
        AddBlock(root.transform, "Service board", new Vector3(-4.55f, 2.4f, 4.62f), new Vector3(2.5f, 1.18f, 0.08f), frame);
        AddBlock(root.transform, "Board paper", new Vector3(-4.55f, 2.42f, 4.55f), new Vector3(2.12f, 0.83f, 0.04f), metal);
        AddBlock(root.transform, "Board status stripe", new Vector3(-4.55f, 2.72f, 4.51f), new Vector3(1.48f, 0.07f, 0.035f), amber);
        AddBlock(root.transform, "Repair bench base", new Vector3(0.75f, 0.56f, 3.45f), new Vector3(4.2f, 1.02f, 1.15f), frame);
        AddBlock(root.transform, "Repair bench top", new Vector3(0.75f, 1.12f, 3.45f), new Vector3(4.45f, 0.16f, 1.32f), metal);
        AddBlock(root.transform, "Bench inset", new Vector3(0.75f, 1.22f, 3.45f), new Vector3(1.42f, 0.045f, 0.48f), inset);
        AddBlock(root.transform, "Diagnostic screen", new Vector3(1.95f, 1.57f, 3.85f), new Vector3(0.86f, 0.66f, 0.08f), teal);
        AddBlock(root.transform, "Parts cabinet A", new Vector3(5.2f, 1.2f, 1.5f), new Vector3(1.1f, 2.4f, 0.75f), frame);
        AddBlock(root.transform, "Parts cabinet B", new Vector3(5.2f, 1.2f, 0.55f), new Vector3(1.1f, 2.4f, 0.75f), metal);
        AddBlock(root.transform, "Cabinet label", new Vector3(4.62f, 1.94f, 1.5f), new Vector3(0.035f, 0.18f, 0.34f), amber);
        CreateEntryArch(root.transform, frame, amber);
        CreateTechnician(root.transform, violet);
        CreateExitDoor(root.transform, frame, metal, amber);
        CreatePlayer(root.transform);
        CreateCameraAndLight(root.transform);
        CreatePersistentQuestSystem();
        BuildNavMesh(root.transform);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, WorkshopScene);
        AssetDatabase.SaveAssets();
    }

    private static void CreateEntryArch(Transform parent, Material frame, Material amber)
    {
        AddBlock(parent, "Entry • left post", new Vector3(-1.1f, 1.5f, -4.65f), new Vector3(0.2f, 3f, 0.24f), frame);
        AddBlock(parent, "Entry • right post", new Vector3(1.1f, 1.5f, -4.65f), new Vector3(0.2f, 3f, 0.24f), frame);
        AddBlock(parent, "Entry • lintel", new Vector3(0f, 3f, -4.65f), new Vector3(2.4f, 0.22f, 0.24f), amber);
    }

    private static void CreateTechnician(Transform parent, Material purple)
    {
        var npc = new GameObject("Vardiya teknisyeni");
        npc.transform.SetParent(parent, false);
        npc.transform.localPosition = parent == null
            ? new Vector3(6.1f, 0.02f, 0.8f)
            : new Vector3(-3.25f, 0.02f, 0.75f);
        var hitbox = npc.AddComponent<BoxCollider>();
        hitbox.isTrigger = true;
        hitbox.center = new Vector3(0f, 1.15f, 0f);
        hitbox.size = new Vector3(1.35f, 2.5f, 1.25f);
        var interactable = npc.AddComponent<BlockoutInteractable>();
        interactable.displayName = "Vardiya teknisyeni";
        interactable.observation = "Bakım atölyesinin gece vardiyasını yürütüyor.";
        interactable.storyRole = BlockoutInteractable.StoryRole.None;
        interactable.adventureAction = "technician";
        interactable.approachPoint = AddApproachPoint(parent, "Teknisyen • approach", parent == null
            ? new Vector3(4.9f, 0.02f, 0.8f) : new Vector3(-1.9f, 0.02f, 0.75f));

        AddTechnicianPart(npc.transform, "Technician torso", PrimitiveType.Cylinder,
            new Vector3(0f, 1.29f, 0f), new Vector3(0.3f, 0.43f, 0.3f), Vector3.zero, purple);
        AddTechnicianPart(npc.transform, "Technician head", PrimitiveType.Sphere,
            new Vector3(0f, 1.91f, 0f), new Vector3(0.42f, 0.42f, 0.42f), Vector3.zero, purple);
        AddTechnicianPart(npc.transform, "Technician left arm", PrimitiveType.Cylinder,
            new Vector3(-0.3f, 1.48f, 0f), new Vector3(0.105f, 0.38f, 0.105f), new Vector3(0f, 0f, -30f), purple);
        AddTechnicianPart(npc.transform, "Technician right arm", PrimitiveType.Cylinder,
            new Vector3(0.3f, 1.48f, 0f), new Vector3(0.105f, 0.38f, 0.105f), new Vector3(0f, 0f, 30f), purple);
        AddTechnicianPart(npc.transform, "Technician left leg", PrimitiveType.Cylinder,
            new Vector3(-0.14f, 0.46f, 0f), new Vector3(0.12f, 0.38f, 0.12f), new Vector3(0f, 0f, -12f), purple);
        AddTechnicianPart(npc.transform, "Technician right leg", PrimitiveType.Cylinder,
            new Vector3(0.14f, 0.46f, 0f), new Vector3(0.12f, 0.38f, 0.12f), new Vector3(0f, 0f, 12f), purple);
    }

    private static void AddTechnicianPart(Transform parent, string partName, PrimitiveType shape,
        Vector3 localPosition, Vector3 localScale, Vector3 localEulerAngles, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(shape);
        part.name = partName;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;
        part.transform.localEulerAngles = localEulerAngles;
        part.GetComponent<Renderer>().sharedMaterial = material;
        Object.DestroyImmediate(part.GetComponent<Collider>());
    }

    private static void CreateExitDoor(Transform parent, Material frame, Material metal, Material amber)
    {
        var door = NewInteractable("Atölye • factory return door", new Vector3(0f, 0f, -4.43f),
            new Vector3(1.95f, 3.05f, 1f), "Fabrikaya dön", "ReturnToFactory",
            new Vector3(0f, 0.02f, -3.1f), parent);
        AddPart(door.transform, "Door frame left", PrimitiveType.Cube, new Vector3(-0.88f, 1.48f, 0.04f), new Vector3(0.16f, 2.96f, 0.2f), frame);
        AddPart(door.transform, "Door frame right", PrimitiveType.Cube, new Vector3(0.88f, 1.48f, 0.04f), new Vector3(0.16f, 2.96f, 0.2f), frame);
        AddPart(door.transform, "Door frame top", PrimitiveType.Cube, new Vector3(0f, 2.92f, 0.04f), new Vector3(1.92f, 0.18f, 0.2f), amber);
        AddPart(door.transform, "Return door", PrimitiveType.Cube, new Vector3(0f, 1.4f, 0.12f), new Vector3(1.55f, 2.75f, 0.12f), metal);
        AddPart(door.transform, "Return door inset", PrimitiveType.Cube, new Vector3(0f, 1.48f, 0.04f), new Vector3(1.15f, 2.18f, 0.035f), frame);
    }

    private static void CreatePlayer(Transform parent)
    {
        var player = new GameObject("Goat factory worker • workshop player");
        player.transform.SetParent(parent, false);
        player.transform.position = new Vector3(1.8f, 0.03f, -2.75f);
        var agent = player.AddComponent<NavMeshAgent>();
        agent.height = 2.54f;
        agent.radius = 0.38f;
        agent.speed = 3.2f;
        agent.acceleration = 8f;
        agent.angularSpeed = 540f;
        agent.stoppingDistance = 0.15f;
        agent.autoBraking = true;
        agent.updateRotation = true;
        player.AddComponent<PointAndClickController>();

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
        if (prefab == null) throw new FileNotFoundException("Goat worker prefab missing", PlayerPrefab);
        var visual = (GameObject)PrefabUtility.InstantiatePrefab(prefab, player.scene);
        visual.name = "GoatFactoryWorker";
        visual.transform.SetParent(player.transform, false);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        visual.transform.localScale = Vector3.one * 1.18f;
        var motion = visual.GetComponent<GoatWorkerVisualMotion>();
        if (motion == null) motion = visual.AddComponent<GoatWorkerVisualMotion>();
        var motionData = new SerializedObject(motion);
        motionData.FindProperty("agent").objectReferenceValue = agent;
        motionData.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void CreateCameraAndLight(Transform parent)
    {
        var cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        cameraObject.transform.SetParent(parent, false);
        cameraObject.transform.position = new Vector3(-13.2f, 18.5f, -13.2f);
        cameraObject.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 1.1f, 0f) - cameraObject.transform.position, Vector3.up);
        var camera = cameraObject.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 8.1f;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 100f;
        cameraObject.AddComponent<AudioListener>();

        var lightObject = new GameObject("Workshop • soft overhead light");
        lightObject.transform.SetParent(parent, false);
        lightObject.transform.rotation = Quaternion.Euler(48f, -28f, 0f);
        var light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 0.9f;
        light.color = new Color(1f, 0.9f, 0.73f);
        light.shadows = LightShadows.None;

        var taskLightObject = new GameObject("Workshop • warm task lamp");
        taskLightObject.transform.SetParent(parent, false);
        taskLightObject.transform.position = new Vector3(-1.1f, 3.65f, 1.6f);
        var taskLight = taskLightObject.AddComponent<Light>();
        taskLight.type = LightType.Point;
        taskLight.color = new Color(1f, 0.63f, 0.32f);
        taskLight.intensity = 5f;
        taskLight.range = 8f;
        taskLight.shadows = LightShadows.None;
    }

    private static void CreatePersistentQuestSystem()
    {
        var system = new GameObject("Quest Story System");
        system.AddComponent<QuestStorySystem>();
    }

    private static void CreateDoorSign(Transform parent, string text, Vector3 position, Material colorSource)
    {
        var label = new GameObject("Workshop • door sign");
        label.transform.SetParent(parent, false);
        label.transform.position = position;
        Vector3 cameraPosition = new Vector3(-22f, 28f, -22f);
        label.transform.rotation = Quaternion.LookRotation(label.transform.position - cameraPosition, Vector3.up);
        var mesh = label.AddComponent<TextMesh>();
        mesh.text = text;
        mesh.anchor = TextAnchor.MiddleCenter;
        mesh.alignment = TextAlignment.Center;
        mesh.fontSize = 44;
        mesh.characterSize = 0.045f;
        mesh.fontStyle = FontStyle.Bold;
        mesh.color = colorSource != null ? colorSource.color * 1.25f : new Color(0.95f, 0.72f, 0.38f);
    }

    private static void BuildNavMesh(Transform parent)
    {
        var navObject = new GameObject("Navigation Surface");
        navObject.transform.SetParent(parent, false);
        var surface = navObject.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.All;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.layerMask = ~0;
        surface.BuildNavMesh();
        if (AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshPath) != null)
            AssetDatabase.DeleteAsset(NavMeshPath);
        AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);
        EditorUtility.SetDirty(surface);
    }

    private static GameObject NewInteractable(string name, Vector3 position, Vector3 hitSize,
        string displayName, string roleName, Vector3 approach, Transform parent = null)
    {
        var go = new GameObject(name);
        if (parent != null)
        {
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
        }
        else go.transform.position = position;
        var trigger = go.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, hitSize.y * 0.5f, 0f);
        trigger.size = hitSize;
        var interactable = go.AddComponent<BlockoutInteractable>();
        interactable.displayName = displayName;
        interactable.storyRole = (BlockoutInteractable.StoryRole)System.Enum.Parse(typeof(BlockoutInteractable.StoryRole), roleName);
        interactable.approachPoint = AddApproachPoint(parent, displayName + " • approach", approach);
        return go;
    }

    private static Transform AddApproachPoint(Transform parent, string name, Vector3 position)
    {
        var point = new GameObject(name);
        if (parent != null)
        {
            point.transform.SetParent(parent, false);
            point.transform.localPosition = position;
        }
        else point.transform.position = position;
        return point.transform;
    }

    private static GameObject AddBlock(Transform parent, string name, Vector3 position, Vector3 size, Material material)
    {
        GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = name;
        block.transform.SetParent(parent, false);
        block.transform.localPosition = position;
        block.transform.localScale = size;
        if (material != null) block.GetComponent<Renderer>().sharedMaterial = material;
        return block;
    }

    private static GameObject AddCabinetBlock(Transform parent, string name, Vector3 position,
        Vector3 size, Material material)
    {
        GameObject part = AddBlock(parent, name, position, size, material);
        part.layer = 2; // Preserve NavMesh collision while letting the cabinet trigger receive clicks.
        return part;
    }

    private static GameObject AddPart(Transform parent, string name, PrimitiveType type, Vector3 localPosition,
        Vector3 localScale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;
        var collider = part.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);
        if (material != null) part.GetComponent<Renderer>().sharedMaterial = material;
        return part;
    }

    private static Material LoadMaterial(string path)
    {
        return AssetDatabase.LoadAssetAtPath<Material>(path);
    }

    private static void RemoveIfPresent(string name)
    {
        GameObject old;
        while ((old = GameObject.Find(name)) != null)
            Object.DestroyImmediate(old);
    }
}
