using UnityEngine;
using UnityEngine.Events;

public sealed class BlockoutInteractable : MonoBehaviour
{
    public enum FactoryRole { None, Locker, Note, Circuit, Wrench, Machine }
    public enum StoryRole { None, EnterWorkshop, Technician, CeramicFuse, ReturnToFactory, InspectResonance }
    public FactoryRole factoryRole;
    public StoryRole storyRole;
    public string adventureAction;
    [Header("Blockout interaction")]
    public string displayName = "Inspect";
    [TextArea(2, 5)] public string observation;
    public Transform approachPoint;

    [Header("Puzzle hook")]
    [SerializeField] private UnityEvent onInteracted = new UnityEvent();

    public void Interact()
    {
        if (!string.IsNullOrEmpty(adventureAction) && FactoryAdventureSystem.Instance != null &&
            FactoryAdventureSystem.Instance.Interact(adventureAction))
            return;

        if (storyRole != StoryRole.None && QuestStorySystem.Instance != null &&
            QuestStorySystem.Instance.Interact(storyRole))
            return;

        if (factoryRole != FactoryRole.None && FactoryGame.Instance != null)
        {
            FactoryGame.Instance.Interact(factoryRole);
            return;
        }
        onInteracted?.Invoke();
    }
}
