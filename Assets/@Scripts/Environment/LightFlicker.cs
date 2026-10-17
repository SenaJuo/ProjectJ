using UnityEngine;

[RequireComponent(typeof(Light))]
public class LightFlicker : MonoBehaviour
{
    [SerializeField] private float noiseSpeed = 8f;
    [SerializeField] [Range(0f, 1f)] private float noiseAmount = 0.25f;

    // Occasional short blackouts, like a failing street lamp. 0 disables.
    [SerializeField] private float dropoutsPerMinute = 0f;
    [SerializeField] private Renderer emissiveRenderer;
    [SerializeField] private Color emissionColor = Color.white;

    private Light lightSource;
    private float baseIntensity;
    private float seed;
    private float dropoutUntil;
    private MaterialPropertyBlock block;
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    private void Awake()
    {
        lightSource = GetComponent<Light>();
        baseIntensity = lightSource.intensity;
        seed = Random.value * 100f;
        block = new MaterialPropertyBlock();
    }

    private void Update()
    {
        float n = Mathf.PerlinNoise(seed, Time.time * noiseSpeed);
        float k = 1f - noiseAmount + noiseAmount * 2f * n;

        if (dropoutsPerMinute > 0f)
        {
            if (Time.time < dropoutUntil)
            {
                k *= 0.05f;
            }
            else if (Random.value < dropoutsPerMinute / 60f * Time.deltaTime)
            {
                dropoutUntil = Time.time + Random.Range(0.05f, 0.35f);
            }
        }

        lightSource.intensity = baseIntensity * k;

        if (emissiveRenderer != null)
        {
            block.SetColor(EmissionId, emissionColor * k);
            emissiveRenderer.SetPropertyBlock(block);
        }
    }
}
