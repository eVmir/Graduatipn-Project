using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Briefly marks a clicked movement destination with a small animated ground reticle.</summary>
[DisallowMultipleComponent]
public sealed class ClickDestinationIndicator : MonoBehaviour
{
    private const int RingSegments = 48;
    private const int RadialLines = 8;
    private const int Quads = RingSegments + RadialLines;

    [SerializeField] private Color tint = new Color(1f, 0.76f, 0.18f, 1f);
    [SerializeField, Min(0.1f)] private float duration = 0.62f;
    [SerializeField, Min(0f)] private float groundOffset = 0.045f;

    private GameObject visualRoot;
    private Mesh mesh;
    private MeshRenderer meshRenderer;
    private Material runtimeMaterial;
    private MaterialPropertyBlock propertyBlock;
    private Vector3[] vertices;
    private Vector3[] normals;
    private int[] triangles;
    private float elapsed;
    private bool visible;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake()
    {
        CreateVisuals();
    }

    private void Update()
    {
        if (!visible || visualRoot == null) return;

        elapsed += Time.deltaTime;
        float progress = Mathf.Clamp01(elapsed / Mathf.Max(0.1f, duration));
        float grow = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress / 0.55f));
        float radius = Mathf.Lerp(0.18f, 0.34f, grow);
        float pulse = Mathf.Sin(progress * Mathf.PI * 4f) * 0.008f * (1f - progress);
        float alpha = 1f - Mathf.SmoothStep(0.34f, 1f, progress);

        BuildReticle(radius + pulse, progress * 0.7f);
        Color color = tint;
        color.a *= alpha;
        propertyBlock.SetColor(BaseColorId, color);
        propertyBlock.SetColor(ColorId, color);
        meshRenderer.SetPropertyBlock(propertyBlock);

        if (progress >= 1f)
        {
            visible = false;
            visualRoot.SetActive(false);
        }
    }

    public void ShowAt(Vector3 surfacePosition)
    {
        if (visualRoot == null) return;

        visualRoot.transform.position = surfacePosition + Vector3.up * groundOffset;
        elapsed = 0f;
        visible = true;
        visualRoot.SetActive(true);
        BuildReticle(0.18f, 0f);
        Color color = tint;
        propertyBlock.SetColor(BaseColorId, color);
        propertyBlock.SetColor(ColorId, color);
        meshRenderer.SetPropertyBlock(propertyBlock);
    }

    private void CreateVisuals()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) return;

        runtimeMaterial = new Material(shader) { name = "Click destination reticle (runtime)" };
        ConfigureTransparentMaterial(runtimeMaterial);

        visualRoot = new GameObject("Click Destination Reticle");
        mesh = new Mesh { name = "Click Destination Reticle Mesh" };
        mesh.MarkDynamic();
        vertices = new Vector3[Quads * 4];
        normals = new Vector3[vertices.Length];
        triangles = new int[Quads * 6];
        for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;

        var filter = visualRoot.AddComponent<MeshFilter>();
        meshRenderer = visualRoot.AddComponent<MeshRenderer>();
        filter.sharedMesh = mesh;
        meshRenderer.sharedMaterial = runtimeMaterial;
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        propertyBlock = new MaterialPropertyBlock();
        visualRoot.SetActive(false);
    }

    private static void ConfigureTransparentMaterial(Material material)
    {
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 0f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.SetOverrideTag("RenderType", "Transparent");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.DisableKeyword("_ALPHATEST_ON");
        material.renderQueue = (int)RenderQueue.Transparent;
        material.color = Color.white;
    }

    private void BuildReticle(float radius, float rotation)
    {
        int vertexIndex = 0;
        int triangleIndex = 0;
        float innerRadius = Mathf.Max(0.01f, radius - 0.022f);

        for (int i = 0; i < RingSegments; i++)
        {
            float angleA = i * Mathf.PI * 2f / RingSegments;
            float angleB = (i + 1) * Mathf.PI * 2f / RingSegments;
            Vector3 innerA = PointOnGround(innerRadius, angleA);
            Vector3 outerA = PointOnGround(radius, angleA);
            Vector3 innerB = PointOnGround(innerRadius, angleB);
            Vector3 outerB = PointOnGround(radius, angleB);
            AddQuad(outerA, innerA, innerB, outerB, ref vertexIndex, ref triangleIndex);
        }

        float dashInner = radius * 0.54f;
        float dashOuter = radius + Mathf.Lerp(0.035f, 0.09f, Mathf.Clamp01(elapsed / Mathf.Max(0.1f, duration)));
        for (int i = 0; i < RadialLines; i++)
        {
            float angle = rotation + i * Mathf.PI * 2f / RadialLines;
            float halfWidth = 0.012f;
            Vector3 innerA = PointOnGround(dashInner, angle - halfWidth);
            Vector3 outerA = PointOnGround(dashOuter, angle - halfWidth * 0.55f);
            Vector3 innerB = PointOnGround(dashInner, angle + halfWidth);
            Vector3 outerB = PointOnGround(dashOuter, angle + halfWidth * 0.55f);
            AddQuad(outerA, innerA, innerB, outerB, ref vertexIndex, ref triangleIndex);
        }

        mesh.Clear();
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.triangles = triangles;
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(1.2f, 0.1f, 1.2f));
    }

    private static Vector3 PointOnGround(float radius, float angle)
    {
        return new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
    }

    private void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d,
        ref int vertexIndex, ref int triangleIndex)
    {
        vertices[vertexIndex] = a;
        vertices[vertexIndex + 1] = b;
        vertices[vertexIndex + 2] = c;
        vertices[vertexIndex + 3] = d;

        triangles[triangleIndex] = vertexIndex;
        triangles[triangleIndex + 1] = vertexIndex + 1;
        triangles[triangleIndex + 2] = vertexIndex + 2;
        triangles[triangleIndex + 3] = vertexIndex;
        triangles[triangleIndex + 4] = vertexIndex + 2;
        triangles[triangleIndex + 5] = vertexIndex + 3;

        vertexIndex += 4;
        triangleIndex += 6;
    }

    private void OnDestroy()
    {
        if (visualRoot != null)
        {
            if (Application.isPlaying) Destroy(visualRoot);
            else DestroyImmediate(visualRoot);
        }

        if (mesh != null)
        {
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }

        if (runtimeMaterial != null)
        {
            if (Application.isPlaying) Destroy(runtimeMaterial);
            else DestroyImmediate(runtimeMaterial);
        }
    }
}
