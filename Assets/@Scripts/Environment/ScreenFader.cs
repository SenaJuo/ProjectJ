using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Full-screen black fade that survives a scene load: fade out, load, fade back in, then removes itself.
public class ScreenFader : MonoBehaviour
{
    private Image image;

    public static void LoadScene(string sceneName, float fadeDuration, float holdDuration)
    {
        GameObject root = new GameObject("ScreenFader");
        DontDestroyOnLoad(root);

        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;

        GameObject imageObject = new GameObject("Black");
        imageObject.transform.SetParent(root.transform, false);
        Image image = imageObject.AddComponent<Image>();
        image.color = new Color(0f, 0f, 0f, 0f);
        image.raycastTarget = false;
        RectTransform rect = image.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        ScreenFader fader = root.AddComponent<ScreenFader>();
        fader.image = image;
        fader.StartCoroutine(fader.FadeAndLoad(sceneName, fadeDuration, holdDuration));
    }

    private IEnumerator FadeAndLoad(string sceneName, float fadeDuration, float holdDuration)
    {
        yield return Fade(0f, 1f, fadeDuration);

        AsyncOperation load = SceneManager.LoadSceneAsync(sceneName);
        while (!load.isDone)
        {
            yield return null;
        }

        yield return new WaitForSecondsRealtime(holdDuration);
        yield return Fade(1f, 0f, fadeDuration);
        Destroy(gameObject);
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            image.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, t / duration));
            yield return null;
        }
        image.color = new Color(0f, 0f, 0f, to);
    }
}
