using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

/// <summary>Inventory, report quest, and three-gear mechanism for the connected factory rooms.</summary>
public sealed class FactoryAdventureSystem : MonoBehaviour
{
    public static FactoryAdventureSystem Instance { get; private set; }
    public static bool PanelOpen => Instance != null &&
        (Instance.dialogueOpen || Instance.pinOpen || Instance.puzzleOpen || Instance.containerOpen);
    public static bool PointerOverInventory
    {
        get
        {
            if (Instance == null || Instance.inventory.Count == 0 || Instance.dialogueOpen ||
                Instance.pinOpen || Instance.puzzleOpen || Instance.containerOpen || Mouse.current == null)
                return false;
            Vector2 mouse = Mouse.current.position.ReadValue();
            Rect inventoryRect = new Rect(16f, 16f, Mathf.Min(188f, Screen.width - 24f), 42f + Instance.inventory.Count * 40f);
            return inventoryRect.Contains(new Vector2(mouse.x, Screen.height - mouse.y));
        }
    }

    [SerializeField] private Transform deskDrawer;
    [SerializeField] private GameObject chestKeyVisual;
    [SerializeField] private GameObject reportVisual;
    [SerializeField] private Transform chestLid;
    [SerializeField] private GameObject[] pickupGearVisuals = new GameObject[3];
    [SerializeField] private Transform[] installedGears = new Transform[3];
    [SerializeField] private Transform gateHinge;
    [SerializeField] private Collider gateCollider;
    [SerializeField] private NavMeshLink gateLink;
    [SerializeField] private Transform cabinetDoor;

    private const string CabinetCode = "4826";
    private readonly List<string> inventory = new List<string>();
    private string selectedItem;
    private bool dialogueOpen;
    private bool pinOpen;
    private bool puzzleOpen;
    private bool containerOpen;
    private bool reportRequested;
    private bool reportDelivered;
    private bool codeKnown;
    private bool chestKeyTaken;
    private bool drawerOpen;
    private bool chestOpen;
    private bool cabinetOpen;
    private bool gateOpen;
    private readonly bool[] gearsInstalled = new bool[3];
    private string pinInput = string.Empty;
    private string pinMessage = string.Empty;
    private string feedback;
    private string puzzleMessage;
    private int draggedGearIndex = -1;
    private Vector2 dragPosition;
    private float feedbackUntil;
    private float gateProgress;
    private float cabinetOpenProgress;
    private GUIStyle bodyStyle;
    private GUIStyle titleStyle;
    private GUIStyle buttonStyle;
    private Texture2D panelTexture;
    private Texture2D buttonTexture;
    private Texture2D gearTexture;
    private Texture2D keyTexture;
    private Quaternion gateClosedRotation;
    private Quaternion cabinetClosedRotation;
    private Vector3 chestClosedEuler;
    private Vector3 drawerClosedPosition;
    private enum ContainerType { None, Drawer, Chest, Cabinet }
    private ContainerType openContainer;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        if (gateHinge != null) gateClosedRotation = gateHinge.localRotation;
        if (cabinetDoor != null) cabinetClosedRotation = cabinetDoor.localRotation;
        if (chestLid != null) chestClosedEuler = chestLid.localEulerAngles;
        if (deskDrawer != null) drawerClosedPosition = deskDrawer.localPosition;
        for (int i = 0; i < installedGears.Length; i++)
            if (installedGears[i] != null) installedGears[i].gameObject.SetActive(false);
        if (chestKeyVisual != null) chestKeyVisual.SetActive(false);
        for (int i = 0; i < pickupGearVisuals.Length && i < 2; i++)
            if (pickupGearVisuals[i] != null) pickupGearVisuals[i].SetActive(false);
        if (gateCollider != null) gateCollider.enabled = true;
        if (gateLink != null) gateLink.activated = false;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (panelTexture != null) Destroy(panelTexture);
        if (buttonTexture != null) Destroy(buttonTexture);
        if (gearTexture != null) Destroy(gearTexture);
        if (keyTexture != null) Destroy(keyTexture);
    }

    public bool Interact(string action)
    {
        if (string.IsNullOrEmpty(action)) return false;
        switch (action)
        {
            case "technician": InteractTechnician(); return true;
            case "officeDrawer": OpenDrawer(); return true;
            case "chestKey": Collect("Chest key", chestKeyVisual); return true;
            case "maintenanceReport": CollectReport(); return true;
            case "codeCabinet": OpenCabinet(); return true;
            case "gear1": CollectGear(0); return true;
            case "gear2": CollectGear(1); return true;
            case "gear3": CollectGear(2); return true;
            case "gearChest": OpenChest(); return true;
            case "gearSlot1":
            case "gearSlot2":
            case "gearSlot3": OpenGearPuzzle(); return true;
            case "gearGate":
                SetFeedback(gateOpen ? "Mekanizma kapıyı açtı." : "Kapı mekanizma çalışmadan açılmıyor.");
                return true;
            default: return false;
        }
    }

    private void InteractTechnician()
    {
        pinOpen = false;
        dialogueOpen = true;
        if (selectedItem == "Maintenance report" && reportRequested && !reportDelivered)
        {
            DeliverReport();
            return;
        }
        if (reportDelivered)
        {
            dialoguePage = DialoguePage.Code;
            return;
        }
        dialoguePage = reportRequested
            ? inventory.Contains("Maintenance report") ? DialoguePage.ReportReady : DialoguePage.Reminder
            : DialoguePage.Intro;
    }

    private enum DialoguePage { Intro, Reminder, ReportReady, Thanks, Code }
    private DialoguePage dialoguePage;

    private void OpenDrawer()
    {
        if (drawerOpen)
        {
            OpenContainer(ContainerType.Drawer);
            return;
        }
        drawerOpen = true;
        if (deskDrawer != null) deskDrawer.localPosition = drawerClosedPosition + new Vector3(0f, 0f, -0.42f);
        SetFeedback("Çekmece açıldı. İçini görmek için tekrar tıkla.");
    }

    private void Collect(string item, GameObject visual)
    {
        if (visual != null && !visual.activeInHierarchy)
        {
            SetFeedback("Önce çekmeceyi aç.");
            return;
        }
        if (inventory.Contains(item))
        {
            SetFeedback("Bu eşya zaten envanterinde.");
            return;
        }
        AddItem(item);
        if (visual != null) visual.SetActive(false);
        SetFeedback(item + " envantere eklendi.");
    }

    private void OpenChest()
    {
        if (chestOpen)
        {
            OpenContainer(ContainerType.Chest);
            return;
        }
        if (selectedItem != "Chest key")
        {
            SetFeedback("Sandık kilitli. Envanterden anahtarı seçip sandığa tıkla.");
            return;
        }
        RemoveItem("Chest key");
        chestOpen = true;
        if (chestLid != null) chestLid.localEulerAngles = chestClosedEuler + new Vector3(-72f, 0f, 0f);
        SetFeedback("Sandık açıldı. İçini görmek için tekrar tıkla.");
    }

    private void OpenCabinet()
    {
        if (cabinetOpen)
        {
            OpenContainer(ContainerType.Cabinet);
            return;
        }

        dialogueOpen = false;
        pinInput = string.Empty;
        pinMessage = string.Empty;
        pinOpen = true;
        if (!codeKnown) SetFeedback("Dört haneli kodu teknisyenden öğrenmelisin.");
    }

    private void OpenContainer(ContainerType type)
    {
        if (type == ContainerType.Drawer && !drawerOpen) return;
        if (type == ContainerType.Chest && !chestOpen) return;
        if (type == ContainerType.Cabinet && !cabinetOpen) return;
        dialogueOpen = false;
        pinOpen = false;
        puzzleOpen = false;
        openContainer = type;
        containerOpen = true;
    }

    private void CollectReport()
    {
        if (!reportRequested)
        {
            SetFeedback("Önce teknisyenle konuş.");
            return;
        }
        if (reportDelivered || inventory.Contains("Maintenance report"))
        {
            SetFeedback("Bakım raporu sende ya da teslim edilmiş.");
            return;
        }
        AddItem("Maintenance report");
        if (reportVisual != null) reportVisual.SetActive(false);
        SetFeedback("Bakım raporu envantere eklendi. Teknisyene götür.");
    }

    private void CollectGear(int index)
    {
        if (index < 0 || index >= pickupGearVisuals.Length) return;
        if (index == 0 && !chestOpen)
        {
            SetFeedback("Çark sandıkta. Önce anahtarla aç.");
            return;
        }
        if (index == 1 && !cabinetOpen)
        {
            SetFeedback("Çark şifreli dolabın içinde.");
            return;
        }
        string name = GearItemName(index);
        if (inventory.Contains(name) || gearsInstalled[index])
        {
            SetFeedback("Bu çarkı zaten aldın.");
            return;
        }
        AddItem(name);
        if (pickupGearVisuals[index] != null) pickupGearVisuals[index].SetActive(false);
        SetFeedback(name + " envantere eklendi.");
    }

    private void AddItem(string item)
    {
        if (!inventory.Contains(item)) inventory.Add(item);
        selectedItem = item;
    }

    private void RemoveItem(string item)
    {
        inventory.Remove(item);
        if (selectedItem == item) selectedItem = inventory.Count > 0 ? inventory[inventory.Count - 1] : null;
    }

    private void OpenGearPuzzle()
    {
        if (gateOpen)
        {
            SetFeedback("Mekanizma zaten çalışıyor.");
            return;
        }
        puzzleOpen = true;
        dialogueOpen = false;
        pinOpen = false;
        draggedGearIndex = -1;
        puzzleMessage = "Eksik çarkları doğru yuvalara sürükle.";
    }

    private void PlaceGearInPuzzle(int gearIndex, int slot)
    {
        if (slot < 0 || slot >= gearsInstalled.Length || gearIndex < 0 || gearIndex >= 3) return;
        if (gearsInstalled[slot])
        {
            puzzleMessage = "Bu yuvada zaten bir çark var.";
            return;
        }

        string item = GearItemName(gearIndex);
        if (!inventory.Contains(item)) return;
        if (gearIndex != slot)
        {
            puzzleMessage = "Bu çark yuvaya oturmuyor. Diş ölçülerini karşılaştır.";
            return;
        }

        RemoveItem(item);
        gearsInstalled[slot] = true;
        if (installedGears[slot] != null) installedGears[slot].gameObject.SetActive(true);
        puzzleMessage = item + " doğru yuvaya oturdu.";
        if (gearsInstalled[0] && gearsInstalled[1] && gearsInstalled[2])
        {
            puzzleOpen = false;
            gateProgress = 0.001f;
            SetFeedback("Mekanizma çalışmaya başladı.");
        }
    }

    private static string GearItemName(int index)
    {
        return index == 0 ? "Gear I" : index == 1 ? "Gear II" : "Gear III";
    }

    private void Update()
    {
        if (cabinetOpen && cabinetDoor != null && cabinetOpenProgress < 1f)
        {
            cabinetOpenProgress = Mathf.MoveTowards(cabinetOpenProgress, 1f, Time.deltaTime / 0.42f);
            float t = Mathf.SmoothStep(0f, 1f, cabinetOpenProgress);
            cabinetDoor.localRotation = Quaternion.Slerp(cabinetClosedRotation,
                cabinetClosedRotation * Quaternion.Euler(0f, 85f, 0f), t);
        }

        if (gateProgress > 0f && !gateOpen)
        {
            gateProgress += Time.deltaTime / 1.6f;
            float t = Mathf.Clamp01(gateProgress);
            for (int i = 0; i < installedGears.Length; i++)
                if (installedGears[i] != null)
                    installedGears[i].Rotate(Vector3.forward, (i % 2 == 0 ? 1f : -1f) * 180f * Time.deltaTime, Space.Self);
            if (gateHinge != null)
                gateHinge.localRotation = Quaternion.Slerp(gateClosedRotation,
                    gateClosedRotation * Quaternion.Euler(0f, -92f, 0f), t);
            if (t >= 1f)
            {
                gateOpen = true;
                gateProgress = 0f;
                if (gateCollider != null) gateCollider.enabled = false;
                if (gateLink != null) gateLink.activated = true;
                SetFeedback("Mekanizma tamamlandı. Kapı açıldı.");
            }
        }

        bool escape = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        if (escape) { dialogueOpen = false; pinOpen = false; puzzleOpen = false; containerOpen = false; draggedGearIndex = -1; }
    }

    private void OnGUI()
    {
        if (titleStyle == null) MakeStyles();
        DrawInventory();
        if (dialogueOpen) DrawDialogue();
        if (pinOpen) DrawPinPad();
        if (puzzleOpen) DrawGearPuzzle();
        if (containerOpen) DrawContainer();
        if (Time.unscaledTime < feedbackUntil && !dialogueOpen && !pinOpen && !puzzleOpen && !containerOpen) DrawFeedback();
    }

    private void MakeStyles()
    {
        panelTexture = SolidTexture(new Color(0.055f, 0.075f, 0.078f, 0.97f));
        buttonTexture = SolidTexture(new Color(0.14f, 0.18f, 0.18f, 1f));
        gearTexture = CreateGearTexture(128, 12);
        keyTexture = CreateKeyTexture(128);
        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.9f, 0.72f, 0.43f) } };
        bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true, normal = { textColor = new Color(0.88f, 0.87f, 0.78f) } };
        buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 15, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(12, 8, 6, 6), normal = { textColor = Color.white, background = buttonTexture } };
    }

    private static Texture2D SolidTexture(Color color)
    {
        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }

    private void DrawInventory()
    {
        if (inventory.Count == 0 || dialogueOpen || pinOpen || puzzleOpen || containerOpen) return;
        float width = Mathf.Min(188f, Screen.width - 24f);
        float height = 42f + inventory.Count * 40f;
        Rect box = new Rect(16f, 16f, width, height);
        GUI.color = Color.white;
        GUI.DrawTexture(box, panelTexture);
        GUI.Label(new Rect(box.x + 12f, box.y + 8f, width - 24f, 24f), "ENVANTER", titleStyle);
        for (int i = 0; i < inventory.Count; i++)
        {
            float y = box.y + 35f + i * 40f;
            GUI.color = inventory[i] == selectedItem ? new Color(0.44f, 0.34f, 0.18f) : Color.white;
            if (GUI.Button(new Rect(box.x + 10f, y, width - 20f, 34f), inventory[i], buttonStyle)) selectedItem = inventory[i];
        }
        GUI.color = Color.white;
    }

    private void DrawContainer()
    {
        float width = Mathf.Min(700f, Screen.width - 32f);
        float height = Mathf.Min(470f, Screen.height - 32f);
        Rect box = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
        Color oldColor = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.72f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.DrawTexture(box, panelTexture);

        string title = openContainer == ContainerType.Drawer ? "ÇEKMECE İÇİ" :
            openContainer == ContainerType.Chest ? "SANDIK İÇİ" : "ŞİFRELİ DOLAP İÇİ";
        GUI.Label(new Rect(box.x + 26f, box.y + 18f, width - 52f, 30f), title, titleStyle);
        GUI.Label(new Rect(box.x + 26f, box.y + 54f, width - 52f, 26f),
            "İçindeki eşyayı seçerek envantere ekle.", bodyStyle);

        Rect interior = new Rect(box.x + 28f, box.y + 94f, width - 56f, height - 158f);
        GUI.color = new Color(0.075f, 0.09f, 0.088f, 1f);
        GUI.DrawTexture(interior, buttonTexture);
        GUI.color = new Color(0.35f, 0.27f, 0.16f, 1f);
        for (int shelf = 0; shelf < 3; shelf++)
        {
            float y = interior.y + interior.height * (0.28f + shelf * 0.25f);
            GUI.DrawTexture(new Rect(interior.x + 28f, y, interior.width - 56f, 3f), Texture2D.whiteTexture);
        }
        GUI.color = Color.white;

        string itemName;
        string displayName;
        string itemStatus;
        Texture2D icon;
        bool alreadyTaken;
        switch (openContainer)
        {
            case ContainerType.Drawer:
                itemName = "Chest key";
                displayName = "Sandık anahtarı";
                icon = keyTexture;
                alreadyTaken = chestKeyTaken || inventory.Contains(itemName);
                itemStatus = inventory.Contains(itemName) ? "Envanterinde" : chestOpen ? "Sandık açmak için kullanıldı" : "Alındı";
                break;
            case ContainerType.Chest:
                itemName = GearItemName(0);
                displayName = "Birinci çark • büyük";
                icon = gearTexture;
                alreadyTaken = inventory.Contains(itemName) || gearsInstalled[0];
                itemStatus = gearsInstalled[0] ? "Mekanizmaya takıldı" : "Envanterinde";
                break;
            case ContainerType.Cabinet:
                itemName = GearItemName(1);
                displayName = "İkinci çark • orta";
                icon = gearTexture;
                alreadyTaken = inventory.Contains(itemName) || gearsInstalled[1];
                itemStatus = gearsInstalled[1] ? "Mekanizmaya takıldı" : "Envanterinde";
                break;
            default:
                GUI.color = oldColor;
                return;
        }

        float cardWidth = Mathf.Min(330f, interior.width - 32f);
        Rect card = new Rect(interior.center.x - cardWidth * 0.5f,
            interior.center.y - 67f, cardWidth, 142f);
        GUI.DrawTexture(card, panelTexture);
        Rect iconRect = new Rect(card.x + 18f, card.y + 20f, 100f, 100f);
        GUI.color = alreadyTaken ? new Color(0.45f, 0.45f, 0.42f, 0.7f) : new Color(1f, 0.78f, 0.36f, 1f);
        if (icon != null) GUI.DrawTexture(iconRect, icon, ScaleMode.ScaleToFit, true);
        GUI.color = Color.white;
        GUI.Label(new Rect(card.x + 132f, card.y + 30f, card.width - 148f, 48f), displayName, titleStyle);
        GUI.Label(new Rect(card.x + 132f, card.y + 82f, card.width - 148f, 34f),
            alreadyTaken ? itemStatus : "Üstüne tıkla ve al", bodyStyle);

        if (!alreadyTaken && GUI.Button(card, GUIContent.none, GUIStyle.none))
        {
            if (openContainer == ContainerType.Drawer)
            {
                chestKeyTaken = true;
                Collect("Chest key", null);
            }
            else if (openContainer == ContainerType.Chest) CollectGear(0);
            else CollectGear(1);
        }

        if (GUI.Button(new Rect(box.x + width - 132f, box.y + height - 48f, 104f, 32f), "Kapat", buttonStyle))
            containerOpen = false;
        GUI.color = oldColor;
    }

    private void DrawGearPuzzle()
    {
        float width = Mathf.Min(940f, Screen.width - 32f);
        float height = Mathf.Min(620f, Screen.height - 32f);
        Rect box = new Rect((Screen.width - width) * .5f, (Screen.height - height) * .5f, width, height);
        Color oldColor = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.78f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.DrawTexture(box, panelTexture);
        GUI.Label(new Rect(box.x + 28f, box.y + 20f, width - 120f, 32f), "DİŞLİ MEKANİZMASI", titleStyle);
        GUI.Label(new Rect(box.x + 28f, box.y + 55f, width - 56f, 32f),
            "Bulduğun çarkları uygun ölçüdeki yuvalara sürükle.", bodyStyle);

        float gap = 18f;
        float socketWidth = (width - 80f - gap * 2f) / 3f;
        float socketY = box.y + 112f;
        float socketHeight = Mathf.Min(202f, height * 0.36f);
        Rect[] socketRects = new Rect[3];
        for (int i = 0; i < 3; i++)
        {
            Rect socket = new Rect(box.x + 22f + i * (socketWidth + gap), socketY, socketWidth, socketHeight);
            socketRects[i] = socket;
            GUI.color = new Color(0.11f, 0.14f, 0.14f, 1f);
            GUI.DrawTexture(socket, buttonTexture);
            float ghostSize = 112f - i * 18f;
            Rect ghostRect = new Rect(socket.center.x - ghostSize * 0.5f,
                socket.y + 22f + (108f - ghostSize) * 0.5f, ghostSize, ghostSize);
            GUI.color = new Color(0.69f, 0.54f, 0.32f, 0.9f);
            GUI.DrawTexture(ghostRect, gearTexture);
            float installedSize = ghostSize * 0.78f;
            GUI.color = gearsInstalled[i] ? new Color(0.92f, 0.69f, 0.31f, 1f) : new Color(0.34f, 0.39f, 0.37f, 0.8f);
            GUI.DrawTexture(new Rect(socket.center.x - installedSize * 0.5f, ghostRect.center.y - installedSize * 0.5f,
                installedSize, installedSize), gearTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(socket.x + 8f, socket.y + 138f, socket.width - 16f, 26f),
                "YUVA " + (i + 1) + "  •  " + GearSizeName(i), bodyStyle);
            GUI.Label(new Rect(socket.x + 8f, socket.y + 164f, socket.width - 16f, 24f),
                gearsInstalled[i] ? "Çark yerinde" : "Eksik", bodyStyle);
        }

        float trayY = socketY + socketHeight + 25f;
        GUI.Label(new Rect(box.x + 28f, trayY, width - 56f, 25f), "BULUNAN ÇARKLAR", titleStyle);
        Rect[] gearRects = new Rect[3];
        float gearWidth = Mathf.Min(220f, (width - 72f) / 3f);
        for (int i = 0; i < 3; i++)
        {
            float x = box.x + 26f + i * (gearWidth + 10f);
            Rect itemRect = new Rect(x, trayY + 34f, gearWidth, 88f);
            gearRects[i] = itemRect;
            bool available = inventory.Contains(GearItemName(i));
            GUI.color = available ? new Color(0.18f, 0.22f, 0.21f, 1f) : new Color(0.095f, 0.11f, 0.11f, 1f);
            GUI.DrawTexture(itemRect, buttonTexture);
            float trayIconSize = 60f - i * 10f;
            GUI.color = available ? new Color(0.91f, 0.67f, 0.31f, 1f) : new Color(0.32f, 0.35f, 0.33f, 0.55f);
            GUI.DrawTexture(new Rect(itemRect.x + 40f - trayIconSize * 0.5f,
                itemRect.y + 44f - trayIconSize * 0.5f, trayIconSize, trayIconSize), gearTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(itemRect.x + 76f, itemRect.y + 14f, itemRect.width - 84f, 24f),
                GearItemName(i), bodyStyle);
            GUI.Label(new Rect(itemRect.x + 76f, itemRect.y + 42f, itemRect.width - 84f, 22f),
                available ? GearSizeName(i) : "Bulunmadı", bodyStyle);
        }

        if (!string.IsNullOrEmpty(puzzleMessage))
            GUI.Label(new Rect(box.x + 28f, box.y + height - 53f, width - 170f, 28f), puzzleMessage, bodyStyle);

        if (Event.current.type == EventType.MouseDown && Event.current.button == 0)
        {
            for (int i = 0; i < gearRects.Length; i++)
            {
                if (!gearRects[i].Contains(Event.current.mousePosition) || !inventory.Contains(GearItemName(i))) continue;
                draggedGearIndex = i;
                dragPosition = Event.current.mousePosition;
                Event.current.Use();
                break;
            }
        }
        else if (Event.current.type == EventType.MouseDrag && draggedGearIndex >= 0)
        {
            dragPosition = Event.current.mousePosition;
            Event.current.Use();
        }
        else if (Event.current.type == EventType.MouseUp && draggedGearIndex >= 0)
        {
            int droppedSlot = -1;
            for (int i = 0; i < socketRects.Length; i++)
                if (socketRects[i].Contains(Event.current.mousePosition)) { droppedSlot = i; break; }
            if (droppedSlot >= 0) PlaceGearInPuzzle(draggedGearIndex, droppedSlot);
            draggedGearIndex = -1;
            Event.current.Use();
        }

        if (draggedGearIndex >= 0 && Event.current.type == EventType.Repaint)
        {
            dragPosition = Event.current.mousePosition;
            GUI.color = new Color(1f, 0.76f, 0.38f, 0.92f);
            GUI.DrawTexture(new Rect(dragPosition.x - 32f, dragPosition.y - 32f, 64f, 64f), gearTexture);
        }

        if (GUI.Button(new Rect(box.x + width - 112f, box.y + height - 50f, 84f, 32f), "Kapat", buttonStyle))
        {
            puzzleOpen = false;
            draggedGearIndex = -1;
        }
        GUI.color = oldColor;
    }

    private static string GearSizeName(int index)
    {
        return index == 0 ? "Büyük" : index == 1 ? "Orta" : "Küçük";
    }

    private static Texture2D CreateGearTexture(int size, int teeth)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        Color32[] pixels = new Color32[size * size];
        float center = (size - 1) * 0.5f;
        float maxRadius = size * 0.46f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = x - center;
            float dy = y - center;
            float angle = Mathf.Atan2(dy, dx);
            float phase = Mathf.Repeat(angle / (Mathf.PI * 2f) * teeth, 1f);
            float toothProfile = phase < 0.24f || phase > 0.76f ? 0.88f : 1f;
            float radius = Mathf.Sqrt(dx * dx + dy * dy) / maxRadius;
            bool inside = radius <= toothProfile && radius >= 0.19f;
            pixels[y * size + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }

    private static Texture2D CreateKeyTexture(int size)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        Color32[] pixels = new Color32[size * size];
        float center = (size - 1) * 0.5f;
        float outerRadius = size * 0.22f;
        float innerRadius = size * 0.12f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = x - size * 0.29f;
            float dy = y - center;
            float radius = Mathf.Sqrt(dx * dx + dy * dy);
            bool ring = radius <= outerRadius && radius >= innerRadius;
            bool shaft = x >= size * 0.47f && x <= size * 0.91f &&
                y >= center - size * 0.055f && y <= center + size * 0.055f;
            bool tooth = x >= size * 0.72f && x <= size * 0.81f &&
                y >= center + size * 0.04f && y <= center + size * 0.19f;
            pixels[y * size + x] = ring || shaft || tooth
                ? new Color32(255, 255, 255, 255)
                : new Color32(255, 255, 255, 0);
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }

    private void DrawDialogue()
    {
        float width = Mathf.Min(720f, Screen.width - 32f);
        Rect box = new Rect((Screen.width - width) * .5f, Screen.height - 250f, width, 222f);
        GUI.color = Color.white;
        GUI.DrawTexture(box, panelTexture);
        GUI.Label(new Rect(box.x + 24f, box.y + 14f, width - 48f, 26f), "VARDİYA TEKNİSYENİ", titleStyle);
        GUI.Label(new Rect(box.x + 24f, box.y + 48f, width - 48f, 66f), DialogueText(), bodyStyle);
        float buttonY = box.y + 126f;
        string choice = dialoguePage == DialoguePage.Intro ? "Bakım raporunu bulup getireceğim." :
            dialoguePage == DialoguePage.ReportReady ? "Bakım raporunu teslim et." : "Tamam.";
        if (GUI.Button(new Rect(box.x + 24f, buttonY, width - 48f, 38f), choice, buttonStyle))
        {
            if (dialoguePage == DialoguePage.Intro)
            {
                reportRequested = true;
                if (reportVisual != null) reportVisual.SetActive(true);
                dialoguePage = DialoguePage.Reminder;
            }
            else if (dialoguePage == DialoguePage.ReportReady) DeliverReport();
            else dialogueOpen = false;
        }
        if (dialoguePage == DialoguePage.Intro && GUI.Button(new Rect(box.x + 24f, buttonY + 42f, width - 48f, 34f), "Şimdilik değil.", buttonStyle)) dialogueOpen = false;
    }

    private string DialogueText()
    {
        switch (dialoguePage)
        {
            case DialoguePage.Intro: return "Ofisteki bakım raporunu bulup bana getirir misin? Raporda dolabın açma kodu da olmalı.";
            case DialoguePage.Reminder: return "Bakım raporu ofiste, çalışma masasının yakınında. Bulunca bana geri getir.";
            case DialoguePage.ReportReady: return "Bakım raporunu bulmuşsun. Hattı tekrar devreye almam için bu çok işime yarayacak.";
            case DialoguePage.Thanks: return "Teşekkür ederim. Şifreli dolabın kodu 4826. İçindeki parça mekanizmaya uyabilir.";
            case DialoguePage.Code: return "Yardımın için tekrar teşekkürler. Dolabın kodu 4826.";
            default: return string.Empty;
        }
    }

    private void DeliverReport()
    {
        RemoveItem("Maintenance report");
        reportDelivered = true;
        codeKnown = true;
        dialoguePage = DialoguePage.Thanks;
        dialogueOpen = true;
    }

    private void DrawPinPad()
    {
        float width = Mathf.Min(380f, Screen.width - 32f);
        float height = 480f;
        Rect box = new Rect((Screen.width - width) * .5f, (Screen.height - height) * .5f, width, height);
        GUI.color = Color.white;
        GUI.DrawTexture(box, panelTexture);
        GUI.Label(new Rect(box.x + 24f, box.y + 18f, width - 48f, 26f), "ŞİFRELİ DOLAP", titleStyle);
        GUI.Label(new Rect(box.x + 24f, box.y + 50f, width - 48f, 38f), codeKnown ? "Dört haneli kodu gir." : "Kodu teknisyenden öğrenmelisin.", bodyStyle);
        string visiblePin = new string('•', pinInput.Length).PadRight(4, '—');
        GUI.Label(new Rect(box.x + 24f, box.y + 90f, width - 48f, 36f), visiblePin, titleStyle);
        if (!string.IsNullOrEmpty(pinMessage))
            GUI.Label(new Rect(box.x + 24f, box.y + 116f, width - 48f, 24f), pinMessage, bodyStyle);
        float cell = 64f, gap = 8f, startX = box.x + (width - (cell * 3f + gap * 2f)) * .5f, startY = box.y + 148f;
        for (int number = 1; number <= 9; number++)
        {
            int n = number;
            int index = number - 1;
            Rect b = new Rect(startX + (index % 3) * (cell + gap), startY + (index / 3) * (cell + gap), cell, cell);
            if (GUI.Button(b, number.ToString(), buttonStyle) && codeKnown && pinInput.Length < 4) pinInput += n.ToString();
        }
        if (GUI.Button(new Rect(startX, startY + 3f * (cell + gap), cell, 40f), "Sil", buttonStyle)) pinInput = string.Empty;
        if (GUI.Button(new Rect(startX + cell + gap, startY + 3f * (cell + gap), cell, 40f), "0", buttonStyle) && codeKnown && pinInput.Length < 4) pinInput += "0";
        if (GUI.Button(new Rect(startX + (cell + gap) * 2f, startY + 3f * (cell + gap), cell, 40f), "Aç", buttonStyle))
        {
            if (!codeKnown) SetFeedback("Önce teknisyenden kodu öğren.");
            else if (pinInput == CabinetCode)
            {
                cabinetOpen = true;
                cabinetOpenProgress = 0f;
                pinOpen = false;
                pinMessage = string.Empty;
                SetFeedback("Dolap açıldı. İçini görmek için dolaba tekrar tıkla.");
            }
            else
            {
                pinInput = string.Empty;
                pinMessage = "Kod yanlış.";
            }
        }
        if (GUI.Button(new Rect(box.x + 24f, box.y + height - 48f, width - 48f, 34f), "Kapat", buttonStyle)) pinOpen = false;
    }

    private void DrawFeedback()
    {
        float width = Mathf.Min(560f, Screen.width - 32f);
        Rect box = new Rect((Screen.width - width) * .5f, Screen.height - 70f, width, 44f);
        GUI.color = Color.white;
        GUI.DrawTexture(box, panelTexture);
        GUI.Label(new Rect(box.x + 16f, box.y + 8f, width - 32f, 28f), feedback, bodyStyle);
    }

    private void SetFeedback(string message)
    {
        feedback = message;
        feedbackUntil = Time.unscaledTime + 2.6f;
    }
}
