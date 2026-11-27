using UnityEngine;
using UnityEngine.AI;

/// <summary>Drives a small storybook walk on the unrigged goat mesh.</summary>
public sealed class GoatWorkerVisualMotion : MonoBehaviour
{
    [SerializeField] private NavMeshAgent agent;
    [SerializeField, Min(0f)] private float strideHeight = 0.018f;
    [SerializeField, Min(0f)] private float strideFrequency = 9f;
    [SerializeField, Min(0f)] private float swayDegrees = 1.8f;
    [SerializeField, Range(0f, 1f)] private float legSwing = 0.34f;

    private Vector3 restPosition;
    private Quaternion restRotation;
    private Vector3 previousParentPosition;
    private float stridePhase;
    private float activity;
    private Renderer[] renderers;
    private MaterialPropertyBlock properties;
    private static readonly int WalkPhase = Shader.PropertyToID("_WalkPhase");
    private static readonly int WalkAmount = Shader.PropertyToID("_WalkAmount");

    private void Awake()
    {
        if (agent == null) agent = GetComponentInParent<NavMeshAgent>();
        restPosition = transform.localPosition;
        restRotation = transform.localRotation;
        previousParentPosition = transform.parent != null ? transform.parent.position : transform.position;
        renderers = GetComponentsInChildren<Renderer>(true);
        properties = new MaterialPropertyBlock();
    }

    private void LateUpdate()
    {
        if (properties == null) properties = new MaterialPropertyBlock();
        if (renderers == null) renderers = GetComponentsInChildren<Renderer>(true);

        Vector3 parentPosition = transform.parent != null ? transform.parent.position : transform.position;
        Vector3 displacement = parentPosition - previousParentPosition;
        displacement.y = 0f;
        previousParentPosition = parentPosition;

        // Parent displacement also covers the controller's manual movement fallback.
        float speed = Time.deltaTime > 0f ? displacement.magnitude / Time.deltaTime : 0f;
        float targetActivity = Mathf.Clamp01(speed / Mathf.Max(0.1f, agent != null ? agent.speed : 3.2f));
        activity = Mathf.MoveTowards(activity, targetActivity, Time.deltaTime * 5f);
        if (activity > 0.001f) stridePhase += Time.deltaTime * strideFrequency * Mathf.Max(0.4f, targetActivity);

        float step = Mathf.Sin(stridePhase);
        transform.localPosition = restPosition + Vector3.up * (Mathf.Abs(step) * strideHeight * activity);
        transform.localRotation = restRotation * Quaternion.Euler(0f, 0f, step * swayDegrees * activity);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer part = renderers[i];
            if (part == null) continue;
            part.GetPropertyBlock(properties);
            properties.SetFloat(WalkPhase, stridePhase);
            properties.SetFloat(WalkAmount, activity * legSwing);
            part.SetPropertyBlock(properties);
        }
    }
}
