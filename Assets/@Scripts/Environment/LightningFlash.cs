using System.Collections;
using UnityEngine;

public class LightningFlash : MonoBehaviour
{
    [SerializeField] private Light moonLight;
    [SerializeField] private float flashIntensity = 2.5f;
    [SerializeField] private Vector2 intervalRange = new Vector2(12f, 30f);
    [SerializeField] private Color flashAmbient = new Color(0.35f, 0.4f, 0.5f);

    private float baseIntensity;
    private Color baseAmbientSky;

    private void Awake()
    {
        baseIntensity = moonLight.intensity;
        baseAmbientSky = RenderSettings.ambientSkyColor;
    }

    private void OnEnable()
    {
        StartCoroutine(Loop());
    }

    private IEnumerator Loop()
    {
        while (true)
        {
            yield return new WaitForSeconds(Random.Range(intervalRange.x, intervalRange.y));

            // Real lightning is a burst of 2-3 strokes, not a single blink.
            int strokes = Random.Range(2, 4);
            for (int i = 0; i < strokes; i++)
            {
                SetFlash(Random.Range(0.6f, 1f));
                yield return new WaitForSeconds(Random.Range(0.04f, 0.09f));
                SetFlash(0f);
                yield return new WaitForSeconds(Random.Range(0.05f, 0.15f));
            }
        }
    }

    private void SetFlash(float amount)
    {
        moonLight.intensity = baseIntensity + flashIntensity * amount;
        RenderSettings.ambientSkyColor = Color.Lerp(baseAmbientSky, flashAmbient, amount);
    }

    private void OnDisable()
    {
        if (moonLight != null)
        {
            moonLight.intensity = baseIntensity;
            RenderSettings.ambientSkyColor = baseAmbientSky;
        }
    }
}
