using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>Small branching dialogue and fetch quest shared by the factory rooms.</summary>
public sealed class QuestStorySystem : MonoBehaviour
{
    public static QuestStorySystem Instance { get; private set; }
    public static bool PanelOpen => Instance != null && Instance.page != Page.None;

    private enum Page
    {
        None, Greeting, Offer, Accepted, Reminder, ItemBeforeQuest, ItemCollected,
        ItemRepeat, RewardOffer, RewardReceived, Rewarded, LensLocked, LensClue
    }

    private static bool questAccepted;
    private static bool fuseCollected;
    private static bool rewardClaimed;
    private static bool lensUsed;

    private Page page;
    private GUIStyle titleStyle;
    private GUIStyle bodyStyle;
    private GUIStyle trackerStyle;
    private GUIStyle buttonStyle;
    private Texture2D panelTexture;
    private Texture2D buttonTexture;
    private Texture2D buttonHoverTexture;
    private Texture2D buttonActiveTexture;
    private string toast;
    private float toastUntil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStoryState()
    {
        Instance = null;
        questAccepted = false;
        fuseCollected = false;
        rewardClaimed = false;
        lensUsed = false;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
        SyncQuestObjects();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this) Instance = null;
        DestroyTexture(panelTexture);
        DestroyTexture(buttonTexture);
        DestroyTexture(buttonHoverTexture);
        DestroyTexture(buttonActiveTexture);
    }

    private static void DestroyTexture(Texture2D texture)
    {
        if (texture != null) Destroy(texture);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        page = Page.None;
        SyncQuestObjects();
    }

    public bool Interact(BlockoutInteractable.StoryRole role)
    {
        switch (role)
        {
            case BlockoutInteractable.StoryRole.EnterWorkshop:
                page = Page.None;
                return true;
            case BlockoutInteractable.StoryRole.ReturnToFactory:
                page = Page.None;
                return true;
            case BlockoutInteractable.StoryRole.Technician:
                page = !questAccepted ? Page.Greeting :
                    !fuseCollected ? Page.Reminder :
                    !rewardClaimed ? Page.RewardOffer : Page.Rewarded;
                return true;
            case BlockoutInteractable.StoryRole.CeramicFuse:
                if (!questAccepted) page = Page.ItemBeforeQuest;
                else if (fuseCollected) page = Page.ItemRepeat;
                else
                {
                    fuseCollected = true;
                    page = Page.ItemCollected;
                    SyncQuestObjects();
                }
                return true;
            case BlockoutInteractable.StoryRole.InspectResonance:
                if (!rewardClaimed) page = Page.LensLocked;
                else
                {
                    lensUsed = true;
                    ApplyLensVisual();
                    page = Page.LensClue;
                }
                return true;
            default:
                return false;
        }
    }

    private void SyncQuestObjects()
    {
        var items = FindObjectsByType<BlockoutInteractable>(FindObjectsSortMode.None);
        foreach (var item in items)
            if (item.storyRole == BlockoutInteractable.StoryRole.CeramicFuse && fuseCollected)
                item.gameObject.SetActive(false);

        if (lensUsed) ApplyLensVisual();
    }

    private static void ApplyLensVisual()
    {
        var items = FindObjectsByType<BlockoutInteractable>(FindObjectsSortMode.None);
        foreach (var item in items)
        {
            if (item.storyRole != BlockoutInteractable.StoryRole.InspectResonance) continue;
            Transform core = item.transform.Find("Pulse core");
            if (core == null) continue;
            var renderer = core.GetComponent<Renderer>();
            if (renderer == null) continue;
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            Color revealed = new Color(0.37f, 0.83f, 0.72f, 1f);
            block.SetColor("_BaseColor", revealed);
            block.SetColor("_Color", revealed);
            renderer.SetPropertyBlock(block);
        }
    }

    private void Update()
    {
        bool escapePressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#if ENABLE_LEGACY_INPUT_MANAGER
        escapePressed |= Input.GetKeyDown(KeyCode.Escape);
#endif
        if (escapePressed && page != Page.None) page = Page.None;
    }

    private void MakeStyles()
    {
        panelTexture = SolidTexture(new Color(0.055f, 0.075f, 0.078f, 0.97f));
        buttonTexture = SolidTexture(new Color(0.14f, 0.18f, 0.18f, 1f));
        buttonHoverTexture = SolidTexture(new Color(0.22f, 0.29f, 0.27f, 1f));
        buttonActiveTexture = SolidTexture(new Color(0.37f, 0.30f, 0.18f, 1f));

        titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(0.82f, 0.64f, 0.34f) }
        };
        bodyStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 17,
            wordWrap = true,
            normal = { textColor = new Color(0.84f, 0.85f, 0.78f) }
        };
        trackerStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            wordWrap = true,
            normal = { textColor = new Color(0.88f, 0.87f, 0.78f) }
        };
        buttonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 16,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(16, 12, 8, 8),
            normal = { textColor = new Color(0.92f, 0.91f, 0.84f), background = buttonTexture },
            hover = { textColor = Color.white, background = buttonHoverTexture },
            active = { textColor = Color.white, background = buttonActiveTexture }
        };
    }

    private static Texture2D SolidTexture(Color color)
    {
        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Point
        };
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }

    private void OnGUI()
    {
        if (titleStyle == null) MakeStyles();
        DrawQuestTracker();
        if (Time.unscaledTime < toastUntil) DrawToast();
        if (page != Page.None) DrawDialogue();
    }

    private void DrawQuestTracker()
    {
        if (!questAccepted) return;
        Rect box = new Rect(20f, 20f, Mathf.Min(360f, Screen.width * 0.36f), 90f);
        GUI.color = Color.white;
        GUI.DrawTexture(box, panelTexture);
        GUI.Label(new Rect(box.x + 16, box.y + 10, box.width - 32, 22),
            rewardClaimed ? "EKİPMAN" : "AKTİF GÖREV", titleStyle);
        string status = rewardClaimed
            ? lensUsed ? "Frekans işareti: üç kısa, bir uzun." : "Kalibrasyon merceği • Rezonans ünitesinde dene."
            : fuseCollected ? "Seramik sigortayı atölyeye götür." : "Ana fabrikada seramik sigortayı bul.";
        GUI.Label(new Rect(box.x + 16, box.y + 36, box.width - 30, 46), status, trackerStyle);
    }

    private void DrawToast()
    {
        float width = Mathf.Min(560f, Screen.width - 40f);
        Rect box = new Rect((Screen.width - width) * 0.5f, Screen.height - 82f, width, 46f);
        GUI.color = Color.white;
        GUI.DrawTexture(box, panelTexture);
        GUI.Label(new Rect(box.x + 18, box.y + 10, box.width - 36, 28), toast, bodyStyle);
    }

    private void DrawDialogue()
    {
        float width = Mathf.Min(780f, Screen.width - 36f);
        float height = 330f;
        Rect box = new Rect((Screen.width - width) * 0.5f, Screen.height - height - 24f, width, height);
        GUI.color = Color.white;
        GUI.DrawTexture(box, panelTexture);
        GUI.Label(new Rect(box.x + 28f, box.y + 20f, width - 56f, 22f),
            "BAKIM ATÖLYESİ   •   GECE VARDİYASI", titleStyle);
        string text = GetPageText();
        GUI.Label(new Rect(box.x + 30f, box.y + 58f, width - 60f, 112f), text, bodyStyle);

        float buttonX = box.x + 30f;
        float buttonY = box.y + 190f;
        float buttonWidth = width - 60f;
        switch (page)
        {
            case Page.Greeting:
                Choice(buttonX, buttonY, buttonWidth, "Sorun ne?", () => page = Page.Offer);
                Choice(buttonX, buttonY + 48f, buttonWidth, "Şimdilik etrafa bakınıyorum.", CloseDialogue);
                break;
            case Page.Offer:
                Choice(buttonX, buttonY, buttonWidth, "Görevi kabul et.", AcceptQuest);
                Choice(buttonX, buttonY + 48f, buttonWidth, "Şimdi değil.", CloseDialogue);
                break;
            case Page.RewardOffer:
                Choice(buttonX, buttonY, buttonWidth, "Kalibrasyon merceğini al.", ClaimReward);
                Choice(buttonX, buttonY + 48f, buttonWidth, "Önce biraz dinleneyim.", CloseDialogue);
                break;
            default:
                Choice(buttonX, buttonY, buttonWidth, "Tamam.", CloseDialogue);
                break;
        }
        GUI.Label(new Rect(box.x + 30f, box.y + height - 29f, width - 60f, 20f),
            "ESC  •  Konuşmayı kapat", trackerStyle);
    }

    private string GetPageText()
    {
        switch (page)
        {
            case Page.Greeting: return "Hat kalibrasyonu yine düştü. Yeni vardiyadan mısın? Yardım edebilirsen işimiz çabuk biter.";
            case Page.Offer: return "Ana fabrikadaki rezonans ünitesinin sağındaki yedek tepside bir seramik sigorta olmalı. Onu getirirsen besleme hattını güvenle açabilirim.";
            case Page.Accepted: return "Sağ ol. Sigorta küçük, koyu mavi seramik bir parça. Rezonans ünitesinin yanındaki tepside aramaya başla.";
            case Page.Reminder: return "Seramik sigortayı ana fabrikada, rezonans ünitesinin yanındaki yedek tepside bulabilirsin.";
            case Page.ItemBeforeQuest: return "Bu yedek sigortayı atölyedeki teknisyen istemişti. Önce onunla konuş.";
            case Page.ItemCollected: return "Seramik sigortayı aldın. Şimdi atölyeye dönüp teknisyene teslim et.";
            case Page.ItemRepeat: return "Tepside başka sigorta kalmamış. Atölyeye götürdüğün parça yeterli olmalı.";
            case Page.RewardOffer: return "Tam oturdu. Çok teşekkür ederim. Bu kalibrasyon merceğini al; rezonans ünitesindeki gizli frekans izlerini görünür kılar.";
            case Page.RewardReceived: return "Mercek artık sende. Ana fabrikada rezonans ünitesine götürüp incele.";
            case Page.Rewarded: return lensUsed ? "Mercek doğru frekansı yakaladı. Üç kısa titreşim, ardından bir uzun: 3–1 bakım dizisi." : "Mercek işine yarasın. Rezonans ünitesinde dene; normal gözle görünmeyen bir işaret var.";
            case Page.LensLocked: return "Ünitenin içindeki frekans izi çıplak gözle seçilmiyor. Atölyedeki teknisyenden kalibrasyon merceğini almamız gerek.";
            case Page.LensClue: return "Mercek titreşimi ayırıyor: üç kısa sinyal, ardından bir uzun. Bu 3–1 bakım dizisi olmalı.";
            default: return string.Empty;
        }
    }

    private void Choice(float x, float y, float width, string label, System.Action action)
    {
        if (GUI.Button(new Rect(x, y, width, 40f), label, buttonStyle)) action();
    }

    private void AcceptQuest()
    {
        questAccepted = true;
        page = Page.Accepted;
    }

    private void ClaimReward()
    {
        rewardClaimed = true;
        page = Page.RewardReceived;
    }

    private void CloseDialogue()
    {
        page = Page.None;
    }
}
