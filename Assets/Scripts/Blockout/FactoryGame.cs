using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Small self-contained interaction layer for the five factory stations.</summary>
public sealed class FactoryGame : MonoBehaviour
{
    public static FactoryGame Instance { get; private set; }
    public bool PanelOpen => panel != Panel.None;
    public bool RightHoldActive => repairProgress > 0f || CanRepairHere();

    [SerializeField] private Camera sceneCamera;
    [SerializeField] private BlockoutInteractable wrench;
    [SerializeField] private GameObject worldWrench;
    [SerializeField] private BlockoutInteractable machine;
    [SerializeField] private Renderer machineLamp;
    [SerializeField] private Material repairedLampMaterial;

    private enum Panel { None, Locker, Note, Circuit }
    private Panel panel;
    private bool carryingWrench;
    private bool lockerHasWrench;
    private bool circuitFixed;
    private bool machineFixed;
    private readonly bool[] connected = new bool[3];
    private int selectedWire = -1;
    private float repairProgress;
    private GUIStyle titleStyle;
    private GUIStyle bodyStyle;
    private GUIStyle promptStyle;
    private Texture2D lineTexture;
    private Texture2D mouseTexture;
    private static readonly Color[] WireColors =
    {
        new Color(.76f,.29f,.24f), new Color(.25f,.62f,.72f), new Color(.86f,.70f,.29f)
    };
    private static readonly int[] SocketOrder = { 1, 2, 0 };

    private void Awake()
    {
        Instance = this;
        if (sceneCamera == null) sceneCamera = Camera.main;
        lineTexture = Texture2D.whiteTexture;
        mouseTexture = CreateMouseSilhouette();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (mouseTexture != null) Destroy(mouseTexture);
    }

    public void Interact(BlockoutInteractable.FactoryRole role)
    {
        switch (role)
        {
            case BlockoutInteractable.FactoryRole.Locker: panel = Panel.Locker; break;
            case BlockoutInteractable.FactoryRole.Note: panel = Panel.Note; break;
            case BlockoutInteractable.FactoryRole.Circuit: if (!circuitFixed) panel = Panel.Circuit; break;
            // The wrench is collected with E after the player walks to it.
        }
    }

    private void Update()
    {
        bool ePressed = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
        bool escapePressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#if ENABLE_LEGACY_INPUT_MANAGER
        ePressed |= Input.GetKeyDown(KeyCode.E);
        escapePressed |= Input.GetKeyDown(KeyCode.Escape);
#endif
        if (escapePressed) panel = Panel.None;
        if (panel != Panel.None) { repairProgress = 0f; return; }

        if (ePressed && CanPickWrench())
        {
            carryingWrench = true;
            worldWrench.SetActive(false);
        }

        if (CanRepairHere() && RightHeld())
        {
            repairProgress += Time.deltaTime;
            if (repairProgress >= 2.2f)
            {
                machineFixed = true;
                repairProgress = 0f;
                if (machineLamp != null && repairedLampMaterial != null) machineLamp.sharedMaterial = repairedLampMaterial;
            }
        }
        else repairProgress = 0f;
    }

    private bool CanPickWrench()
    {
        return !carryingWrench && !lockerHasWrench && wrench != null && worldWrench != null &&
            worldWrench.activeInHierarchy &&
            HorizontalDistance(transform.position, wrench.approachPoint != null ? wrench.approachPoint.position : wrench.transform.position) < 2f;
    }

    private bool IsNearRepair()
    {
        return !machineFixed && carryingWrench && machine != null &&
            HorizontalDistance(transform.position, machine.approachPoint != null ? machine.approachPoint.position : machine.transform.position) <= 2.1f;
    }

    private bool CanRepairHere()
    {
        return panel == Panel.None && IsNearRepair();
    }

    private static bool RightHeld()
    {
        bool held = Mouse.current != null && Mouse.current.rightButton.isPressed;
#if ENABLE_LEGACY_INPUT_MANAGER
        held |= Input.GetMouseButton(1);
#endif
        return held;
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        a.y = b.y = 0f;
        return Vector3.Distance(a,b);
    }

    private void OnGUI()
    {
        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, normal = { textColor = new Color(.91f,.87f,.73f) } };
            bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true, normal = { textColor = new Color(.91f,.87f,.73f) } };
            promptStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(.96f,.89f,.65f) } };
        }
        DrawInventory();
        if (repairProgress > 0f) DrawRepairProgress();
        if (panel == Panel.None) DrawInteractionPrompts();
        if (panel == Panel.None) return;

        float width = Mathf.Min(620f, Screen.width - 32f);
        Rect box = new Rect((Screen.width-width)/2f, (Screen.height-390f)/2f, width, 390f);
        GUI.color = new Color(.075f,.095f,.105f,.97f);
        GUI.DrawTexture(box, lineTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(box.x+26,box.y+20,width-100,36),
            panel == Panel.Locker ? "DOLAP" : panel == Panel.Note ? "VARDİYA NOTU" : "BESLEME DEVRESİ",titleStyle);
        if (GUI.Button(new Rect(box.x+width-54,box.y+20,30,30),"×")) panel = Panel.None;
        if (panel == Panel.Locker) DrawLocker(box);
        else if (panel == Panel.Note) DrawNote(box);
        else DrawCircuit(box);
    }

    private void DrawInteractionPrompts()
    {
        if (sceneCamera == null) return;
        if (CanPickWrench())
        {
            Vector3 point = sceneCamera.WorldToScreenPoint(worldWrench.transform.position + Vector3.up * .65f);
            if (point.z > 0f)
            {
                Rect key = new Rect(point.x + 24f, Screen.height - point.y - 9f, 18f, 18f);
                GUI.color = new Color(.07f,.09f,.10f,.94f); GUI.DrawTexture(key,lineTexture);
                GUI.color = Color.white; GUI.Label(key,"E",promptStyle);
            }
        }
        if (!IsNearRepair()) return;
        Vector3 bolt = sceneCamera.WorldToScreenPoint(machine.transform.TransformPoint(new Vector3(.48f,1.62f,.48f)));
        if (bolt.z <= 0f) return;
        float x = bolt.x - 12f, y = Screen.height - bolt.y - 15f;
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(x,y,24f,30f),mouseTexture);
        GUI.color = new Color(.28f,.32f,.32f);
        GUI.DrawTexture(new Rect(x+4f,y+6f,7f,8f),lineTexture);
        GUI.color = Mathf.Sin(Time.unscaledTime*6f) > 0f ? new Color(.97f,.72f,.32f) : new Color(.38f,.42f,.41f);
        GUI.DrawTexture(new Rect(x+13f,y+6f,7f,8f),lineTexture);
        GUI.color = new Color(.20f,.23f,.23f);
        GUI.DrawTexture(new Rect(x+11f,y+4f,1f,12f),lineTexture);
        GUI.color = Color.white;
    }

    private static Texture2D CreateMouseSilhouette()
    {
        var texture = new Texture2D(36,44,TextureFormat.RGBA32,false);
        var pixels = new Color32[36*44];
        for (int y=0;y<44;y++)
            for (int x=0;x<36;x++)
            {
                float dx=x-17.5f;
                float dy=Mathf.Max(0f,Mathf.Abs(y-21.5f)-4f);
                float distance=dx*dx+dy*dy;
                pixels[y*36+x] = distance>17f*17f ? new Color32(0,0,0,0) :
                    distance>14.5f*14.5f ? new Color32(18,23,24,255) : new Color32(185,187,175,255);
            }
        texture.SetPixels32(pixels);
        texture.Apply();
        texture.filterMode=FilterMode.Bilinear;
        return texture;
    }

    private void DrawInventory()
    {
        // Keep the screen clear until the player actually carries an item.
        if (!carryingWrench || FactoryAdventureSystem.PanelOpen) return;
        Rect bar = new Rect(Mathf.Max(12f,Screen.width-440f),125f,178f,60f);
        GUI.color = new Color(.075f,.095f,.105f,.94f); GUI.DrawTexture(bar,lineTexture); GUI.color = Color.white;
        GUI.Label(new Rect(bar.x+12,bar.y+4,150,22),"ENVANTER",bodyStyle);
        if (carryingWrench) GUI.Label(new Rect(bar.x+12,bar.y+29,155,25),"İngiliz anahtarı",bodyStyle);
    }

    private void DrawLocker(Rect box)
    {
        string contents = lockerHasWrench ? "İngiliz anahtarı" : "Boş";
        GUI.Label(new Rect(box.x+30,box.y+92,box.width-60,35),contents,bodyStyle);
        if (carryingWrench && GUI.Button(new Rect(box.x+30,box.y+150,155,38),"Bırak"))
        { carryingWrench=false; lockerHasWrench=true; }
        if (lockerHasWrench && GUI.Button(new Rect(box.x+30,box.y+150,155,38),"Al"))
        { lockerHasWrench=false; carryingWrench=true; }
    }

    private void DrawNote(Rect box)
    {
        GUI.Label(new Rect(box.x+30,box.y+95,box.width-60,235),
            "Vardiya 17 / Bakım\n\nPres besleme hattı kesildi. Üç uç yerinden çıkmış.\n\nHat: 1 — kırmızı, 2 — mavi, 3 — sarı.\n\nSağ kabindeki somun da gevşek.",bodyStyle);
    }

    private void DrawCircuit(Rect box)
    {
        for (int wire=0;wire<3;wire++)
        {
            int row=System.Array.IndexOf(SocketOrder,wire);
            float leftY=box.y+106+wire*73;
            float rightY=box.y+106+row*73;
            if (connected[wire]) DrawLine(new Vector2(box.x+180,leftY+16),new Vector2(box.x+box.width-180,rightY+16),WireColors[wire],4);
            GUI.color=WireColors[wire];
            if (GUI.Button(new Rect(box.x+45,leftY,135,34),(wire+1).ToString())) selectedWire=wire;
            GUI.color=Color.white;
        }
        for (int row=0;row<3;row++)
        {
            int socket=SocketOrder[row];
            float y=box.y+106+row*73;
            GUI.color=WireColors[socket];
            if (GUI.Button(new Rect(box.x+box.width-180,y,135,34),(socket+1).ToString()) && selectedWire>=0)
            {
                if (selectedWire==socket) connected[socket]=true;
                selectedWire=-1;
                if (connected[0] && connected[1] && connected[2]) { circuitFixed=true; panel=Panel.None; }
            }
            GUI.color=Color.white;
        }
        if (selectedWire>=0) GUI.Label(new Rect(box.x+30,box.y+330,box.width-60,28),"Seçili uç: "+(selectedWire+1),bodyStyle);
    }

    private void DrawRepairProgress()
    {
        Rect back=new Rect((Screen.width-170f)/2f,Screen.height-110f,170f,9f);
        GUI.color=new Color(.12f,.15f,.16f);GUI.DrawTexture(back,lineTexture);
        GUI.color=new Color(.78f,.66f,.39f);GUI.DrawTexture(new Rect(back.x,back.y,back.width*Mathf.Clamp01(repairProgress/2.2f),back.height),lineTexture);
        GUI.color=Color.white;
    }

    private void DrawLine(Vector2 a,Vector2 b,Color color,float width)
    {
        Matrix4x4 previous=GUI.matrix;
        GUI.color=color;
        float angle=Mathf.Atan2(b.y-a.y,b.x-a.x)*Mathf.Rad2Deg;
        GUIUtility.RotateAroundPivot(angle,a);
        GUI.DrawTexture(new Rect(a.x,a.y,Vector2.Distance(a,b),width),lineTexture);
        GUI.matrix=previous;GUI.color=Color.white;
    }
}
