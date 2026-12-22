using UnityEngine;

[ExecuteInEditMode]
[RequireComponent(typeof(Camera))]
public class FlickeringStars : MonoBehaviour
{
    public Shader starShader;

    [Range(0, 15)]
    public int numCoordinates = 15;
    [Range(0, 0.5f)]
    public float radius = 0.25f;
    [Range(0, 0.005f)]
    public float starRadius = 0.0025f;
    [Range(0, 5f)]
    public float fadeInDuration, fadeOutDuration = 2f;

    // The shader has fifteen fixed slots.
    private const int MaxCoordinates = 15;
    private const float MaxWaitSeconds = 5f;
    private static readonly int[] CoordinateIds = BuildCoordinateIds();
    private static readonly int RadiusId = Shader.PropertyToID("_Radius");
    private static readonly int StarRadiusId = Shader.PropertyToID("_StarRadius");
    private static readonly int FadeId = Shader.PropertyToID("_Fade");

    private Material starMaterial;
    private Vector4[] coordinates;
    private float fade = 1.0f;
    private float[] fadeInStartTimes;
    private float[] fadeOutEndTimes;

    private static int[] BuildCoordinateIds()
    {
        var ids = new int[MaxCoordinates];
        for (int i = 0; i < MaxCoordinates; i++) ids[i] = Shader.PropertyToID("_Coordinate" + i);
        return ids;
    }

    private bool EnsureSetup()
    {
        if (starShader == null)
        {
            Debug.LogError("Shader not assigned!");
            return false;
        }
        if (starMaterial == null) starMaterial = new Material(starShader);

        int n = Mathf.Clamp(numCoordinates, 0, MaxCoordinates);
        if (coordinates == null || coordinates.Length != n)
        {
            coordinates = new Vector4[n];
            fadeInStartTimes = new float[n];
            fadeOutEndTimes = new float[n];
        }
        return true;
    }

    void OnEnable()
    {
        if (!EnsureSetup()) return;
        for (int i = 0; i < coordinates.Length; i++) Place(i);
    }

    void OnDestroy()
    {
        if (starMaterial != null) DestroyImmediate(starMaterial);
    }

    void Update()
    {
        if (coordinates == null) return;
        float currentTime = Time.time;

        // Update fade states for each coordinate
        for (int i = 0; i < coordinates.Length; i++)
        {
            // Each speck moves on when its own fade has ended. They were all replaced every
            // five seconds, which cut most of them off in the middle.
            if (currentTime > fadeOutEndTimes[i] + fadeOutDuration) Place(i);

            float timeSinceFadeInStart = currentTime - fadeInStartTimes[i];
            float timeSinceFadeOutEnd = currentTime - fadeOutEndTimes[i];

            // Determine fade factor based on current time
            float fade = 0.0f;
            if (timeSinceFadeInStart < 0f)
            {
                fade = 0f; // still waiting for its turn
            }
            else if (timeSinceFadeInStart < fadeInDuration)
            {
                fade = Mathf.Clamp01(timeSinceFadeInStart / fadeInDuration);
            }
            else if (timeSinceFadeOutEnd < fadeOutDuration)
            {
                fade = Mathf.Clamp01(1.0f - timeSinceFadeOutEnd / fadeOutDuration);
            }

            coordinates[i].z = starRadius; // live, so the slider takes effect now, not at the next regeneration
            coordinates[i].w = fade; // Store fade value in the 'w' component
        }
    }

    void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (starMaterial == null || coordinates == null)
        {
            Graphics.Blit(source, destination);
            return;
        }

        // Set shader properties
        starMaterial.SetFloat(RadiusId, radius);
        starMaterial.SetFloat(StarRadiusId, starRadius);
        starMaterial.SetFloat(FadeId, fade);

        // Set coordinates. Cached property ids: building "_Coordinate" + i allocated fifteen
        // strings a frame. Unused slots are zeroed, or they would keep stars from before.
        for (int i = 0; i < MaxCoordinates; i++)
        {
            starMaterial.SetVector(CoordinateIds[i], i < coordinates.Length ? coordinates[i] : Vector4.zero);
        }

        // Apply shader and render
        Graphics.Blit(source, destination, starMaterial);
    }

    // A new speck at a random place near the centre, after a random wait.
    private void Place(int i)
    {
        Vector2 point = new Vector2(0.5f, 0.5f) + Random.insideUnitCircle * radius;
        coordinates[i] = new Vector4(point.x, point.y, starRadius, 0f);
        fadeInStartTimes[i] = Time.time + Random.Range(0f, MaxWaitSeconds);
        fadeOutEndTimes[i] = fadeInStartTimes[i] + fadeInDuration; // the fade-out follows
    }
}
