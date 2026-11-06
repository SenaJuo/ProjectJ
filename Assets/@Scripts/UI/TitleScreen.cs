using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;

// Title screen: a still black-and-white photo of the shrine floor (only the cinnabar talisman is red),
// the 퇴마록 logo and a small text menu. Life on top of the still: a very slow camera push, dust drifting
// in the moonlight, the red ink breathing, a flickering candle glow, film grain and a vignette.
public class TitleScreen : MonoBehaviour
{
    public Texture2D background, logo;
    public string firstScene = "AbandonedVillage";

    [Header("Spots in the background (0-1, top-left origin)")]
    [Tooltip("Centre of the red talisman")]
    public Vector2 redAccent = new Vector2(0.75f, 0.73f);
    [Tooltip("Moonlight shaft where dust drifts")]
    public Rect lightArea = new Rect(0.58f, 0.05f, 0.38f, 0.55f);

    private const string StartItem = "새로 시작";
    private const string QuitItem = "종료";
    private static readonly Color Paper = new Color(0.92f, 0.90f, 0.86f);
    private static readonly Color Dim = new Color(0.55f, 0.54f, 0.52f);
    private static readonly Color Ember = new Color(0.85f, 0.18f, 0.12f);

    private const float LogoIn = 1.2f;
    private const float MenuIn = 2.6f;
    private const float IntroEnd = 3.8f;

    private string[] items = { StartItem, QuitItem };
    private int selected;
    private bool starting;
    private float t, startT;
    private Rect[] itemRects = new Rect[0];
    private Vector2 lastMouse;

    // Hovering the logo slowly soaks it in blood red; leaving lets it fade back to cream.
    private static readonly Color Blood = new Color(0.66f, 0.07f, 0.05f);
    private const float SoakTime = 1.6f;
    private const float DrainTime = 2.4f;
    private Rect logoRect;
    private float soak;
    private float[] itemSoak = new float[0];

    // Starting the game: blood spreads out from the chosen menu item until it covers the screen, holds,
    // then the screen goes black and the village loads.
    private const float SpreadTime = 2.6f;
    private const float HoldTime = 0.4f;
    private const float BlackTime = 0.9f;
    private const int SpreadWidth = 320;
    private static readonly Color DeepBlood = new Color(0.38f, 0.02f, 0.02f);
    private static readonly Color FrontBlood = new Color(0.82f, 0.09f, 0.06f);
    private int startItem = -1;
    private Texture2D spread;
    private float[] arrival;
    private Color32[] spreadPx;

    private struct Mote { public Vector2 p, v; public float size, phase; }
    private readonly Mote[] motes = new Mote[40];
    private Texture2D grain, vignette, glow, dot;
    private GUIStyle itemStyle, hintStyle;
    private float styleScale = -1f;

    private void Start()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        items = new[] { StartItem };
#endif
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        System.Random rng = new System.Random(1013);
        for (int i = 0; i < motes.Length; i++)
        {
            motes[i] = new Mote
            {
                p = new Vector2((float)rng.NextDouble(), (float)rng.NextDouble()),
                v = new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.6f) * 0.012f,
                size = 1.5f + (float)rng.NextDouble() * 3f,
                phase = (float)rng.NextDouble() * 10f,
            };
        }
        MakeTextures();
    }

    private void OnDestroy()
    {
        foreach (Texture2D tex in new[] { grain, vignette, glow, dot, spread })
        {
            if (tex != null) Destroy(tex);
        }
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        t += dt;

        for (int i = 0; i < motes.Length; i++)
        {
            Mote m = motes[i];
            m.p += (m.v + new Vector2(Mathf.Sin(t * 0.3f + m.phase), Mathf.Cos(t * 0.23f + m.phase)) * 0.004f) * dt;
            m.p.x = Mathf.Repeat(m.p.x, 1f);
            m.p.y = Mathf.Repeat(m.p.y, 1f);
            motes[i] = m;
        }

        // Logo and menu items soak red under the cursor; once the game is starting everything stays soaked.
        Vector2 cursor = new Vector2(-1f, -1f);
        if (Mouse.current != null)
        {
            Vector2 pos = Mouse.current.position.ReadValue();
            cursor = new Vector2(pos.x, Screen.height - pos.y);
        }
        bool overLogo = starting || (t > LogoIn + 0.5f && logoRect.Contains(cursor));
        soak = Soak(soak, overLogo, dt);
        if (itemSoak.Length != items.Length) itemSoak = new float[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            bool over = starting ? i == startItem : t > MenuIn + 0.6f && i < itemRects.Length && itemRects[i].Contains(cursor);
            itemSoak[i] = Soak(itemSoak[i], over, dt);
        }

        if (starting)
        {
            UpdateSpread();
            return;
        }

        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;
        Mouse mouse = Mouse.current;
        bool any = (kb != null && kb.anyKey.wasPressedThisFrame) || (mouse != null && mouse.leftButton.wasPressedThisFrame)
                   || (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame));
        if (t < IntroEnd)
        {
            // Any key skips the fade-in straight to the menu.
            if (any && t > 0.3f) t = IntroEnd;
            return;
        }

        if (Pressed(kb?.wKey, kb?.upArrowKey, pad?.dpad.up)) selected = (selected + items.Length - 1) % items.Length;
        if (Pressed(kb?.sKey, kb?.downArrowKey, pad?.dpad.down)) selected = (selected + 1) % items.Length;
        if (Pressed(kb?.enterKey, kb?.numpadEnterKey, pad?.buttonSouth)) Activate(selected);

        if (mouse != null)
        {
            // Screen space has y up; GUI space has y down.
            Vector2 pos = mouse.position.ReadValue();
            Vector2 gui = new Vector2(pos.x, Screen.height - pos.y);
            for (int i = 0; i < itemRects.Length; i++)
            {
                if (!itemRects[i].Contains(gui)) continue;
                if (pos != lastMouse) selected = i;
                if (mouse.leftButton.wasPressedThisFrame) Activate(i);
            }
            lastMouse = pos;
        }
    }

    private static bool Pressed(params ButtonControl[] buttons)
    {
        foreach (ButtonControl b in buttons)
        {
            if (b != null && b.wasPressedThisFrame) return true;
        }
        return false;
    }

    private static float Soak(float value, bool on, float dt)
    {
        return Mathf.MoveTowards(value, on ? 1f : 0f, dt / (on ? SoakTime : DrainTime));
    }

    private void Activate(int index)
    {
        switch (items[index])
        {
            case StartItem:
                StartCoroutine(StartGame(index));
                break;
            case QuitItem:
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
                break;
        }
    }

    private IEnumerator StartGame(int index)
    {
        starting = true;
        startT = t;
        startItem = index;
        Rect from = index < itemRects.Length ? itemRects[index] : new Rect(Screen.width * 0.1f, Screen.height * 0.6f, 1f, 1f);
        BuildSpread(new Vector2(from.x + from.width * 0.2f, from.center.y));
        yield return new WaitForSecondsRealtime(SpreadTime + HoldTime + BlackTime);
        // The screen is already black here; the fader carries that black across the load and fades the village in.
        ScreenFader.LoadScene(firstScene, 0.05f, 0.3f);
    }

    // For every cell of a low-res screen grid, when the blood front reaches it (0 at the origin, about 1 at
    // the far corner). Noise makes the edge ragged and pushes a few fingers out ahead of the rest.
    private void BuildSpread(Vector2 originGui)
    {
        int w = SpreadWidth, h = Mathf.Max(1, Mathf.RoundToInt(SpreadWidth * Screen.height / (float)Screen.width));
        if (spread == null || spread.width != w || spread.height != h)
        {
            if (spread != null) Destroy(spread);
            spread = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        }
        arrival = new float[w * h];
        spreadPx = new Color32[w * h];

        float aspect = Screen.width / (float)Screen.height;
        Vector2 o = new Vector2(originGui.x / Screen.width * aspect, 1f - originGui.y / Screen.height);
        float maxDist = 0f;
        foreach (Vector2 c in new[] { new Vector2(0f, 0f), new Vector2(aspect, 0f), new Vector2(0f, 1f), new Vector2(aspect, 1f) })
        {
            maxDist = Mathf.Max(maxDist, Vector2.Distance(o, c));
        }
        float seed = Random.value * 50f;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / w * aspect, (y + 0.5f) / h);
                Vector2 d = p - o;
                float dist = d.magnitude / maxDist;
                float angle = Mathf.Atan2(d.y, d.x);
                float ragged = Mathf.PerlinNoise(p.x * 4f + seed, p.y * 4f) * 0.6f + Mathf.PerlinNoise(p.x * 13f, p.y * 13f + seed) * 0.4f;
                float fingers = Mathf.PerlinNoise(angle * 1.6f + seed, dist * 3f);
                arrival[y * w + x] = dist + (ragged - 0.5f) * 0.22f - fingers * 0.16f * dist;
            }
        }
    }

    private void UpdateSpread()
    {
        if (spread == null || arrival == null) return;
        // The front creeps out of the button, then keeps a steady pace so its ragged edge stays on screen.
        float p = Mathf.Clamp01((t - startT) / SpreadTime);
        float front = Mathf.Lerp(-0.05f, 1.15f, Mathf.Pow(p, 1.3f));
        for (int i = 0; i < arrival.Length; i++)
        {
            float behind = front - arrival[i];
            float a = Mathf.Clamp01(behind / 0.07f);
            float rim = Mathf.Clamp01(behind / 0.015f) * Mathf.Exp(-(behind * behind) / (0.05f * 0.05f));
            Color c = Color.Lerp(DeepBlood, FrontBlood, rim);
            c.a = Mathf.Max(a * 0.86f, rim * 0.95f);
            spreadPx[i] = c;
        }
        spread.SetPixels32(spreadPx);
        spread.Apply(false);
    }

    // ---------- drawing ----------

    private void OnGUI()
    {
        if (background == null || Event.current.type != EventType.Repaint)
        {
            return;
        }

        float W = Screen.width, H = Screen.height;
        float s = H / 1080f;
        BuildStyles(s);
        float spreading = starting ? Mathf.Clamp01((t - startT) / SpreadTime) : 0f;
        float leaving = starting ? Mathf.Clamp01((t - startT - SpreadTime - HoldTime) / BlackTime) : 0f;

        // Very slow push-in, leaning in further while the blood spreads.
        float zoom = 1.04f + 0.025f * Mathf.Sin(t * Mathf.PI * 2f / 70f) + spreading * spreading * 0.05f + leaving * 0.02f;
        float scale = Mathf.Max(W / background.width, H / background.height) * zoom;
        Vector2 size = new Vector2(background.width * scale, background.height * scale);
        Rect cover = new Rect((W - size.x) * 0.5f, (H - size.y) * 0.5f, size.x, size.y);

        // Light drifting like clouds over the moon.
        float light = 0.88f + 0.12f * Mathf.PerlinNoise(t * 0.08f, 0.5f);
        GUI.color = new Color(light, light, light, 1f);
        GUI.DrawTexture(cover, background);
        GUI.color = Color.white;

        DrawDust(cover, s);
        DrawRedBreath(cover, s);

        if (starting && spread != null)
        {
            GUI.DrawTexture(new Rect(0f, 0f, W, H), spread);
        }

        GUI.DrawTexture(new Rect(0f, 0f, W, H), vignette);
        float gx = Random.value, gy = Random.value;
        GUI.color = new Color(1f, 1f, 1f, 0.07f);
        GUI.DrawTextureWithTexCoords(new Rect(0f, 0f, W, H), grain, new Rect(gx, gy, W / 384f, H / 384f));
        GUI.color = Color.white;

        // Logo fades up, then the menu below it.
        logoRect = new Rect(W * 0.07f, H * 0.30f, W * 0.30f, 0f);
        if (logo != null)
        {
            logoRect.height = logoRect.width * logo.height / logo.width;
            float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LogoIn, LogoIn + 1.6f, t)) * (1f - leaving);
            float red = Mathf.SmoothStep(0f, 1f, soak);

            // Once soaked, a faint red bleed breathes behind the lettering.
            if (red > 0f)
            {
                float breath = 0.75f + 0.25f * Mathf.Sin(t * Mathf.PI * 2f / 3f);
                GUI.color = new Color(Blood.r, Blood.g, Blood.b, 0.22f * red * breath * a);
                Rect bleed = new Rect(logoRect.x - logoRect.width * 0.12f, logoRect.y - logoRect.height * 0.35f, logoRect.width * 1.24f, logoRect.height * 1.7f);
                GUI.DrawTexture(bleed, glow);
            }

            // Cream and red versions crossfade; the cream texture tinted red reads as blood ink.
            GUI.color = new Color(1f, 1f, 1f, a * (1f - red));
            GUI.DrawTexture(logoRect, logo);
            GUI.color = new Color(Blood.r, Blood.g, Blood.b, a * red);
            GUI.DrawTexture(logoRect, logo);
            GUI.color = Color.white;
        }

        float menuAlpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(MenuIn, MenuIn + 1.2f, t)) * (1f - leaving);
        if (menuAlpha > 0f)
        {
            if (itemRects.Length != items.Length) itemRects = new Rect[items.Length];
            float x = logoRect.x + 24f * s, y = logoRect.yMax + H * 0.06f;
            for (int i = 0; i < items.Length; i++)
            {
                Rect r = new Rect(x, y + i * 46f * s, 320f * s, 40f * s);
                itemRects[i] = new Rect(r.x - 40f * s, r.y, r.width + 40f * s, r.height);
                bool on = i == selected;
                if (on)
                {
                    float pulse = 0.75f + 0.25f * Mathf.Sin(t * 3f);
                    Label(new Rect(r.x - 34f * s, r.y, 30f * s, r.height), "▶", itemStyle, new Color(Ember.r, Ember.g, Ember.b, menuAlpha * pulse));
                }
                // Same soak as the logo: the label's cream (or dim grey) turns to blood under the cursor.
                float red = i < itemSoak.Length ? Mathf.SmoothStep(0f, 1f, itemSoak[i]) : 0f;
                Color baseColor = on ? Paper : Dim;
                Color c = Color.Lerp(baseColor, Blood * 1.15f, red);
                if (red > 0f)
                {
                    float breath = 0.75f + 0.25f * Mathf.Sin(t * Mathf.PI * 2f / 3f);
                    GUI.color = new Color(Blood.r, Blood.g, Blood.b, 0.18f * red * breath * menuAlpha);
                    GUI.DrawTexture(new Rect(r.x - 20f * s, r.y - r.height * 0.3f, 220f * s, r.height * 1.6f), glow);
                    GUI.color = Color.white;
                }
                Label(new Rect(r.x + 8f * s, r.y, r.width, r.height), items[i], itemStyle, new Color(c.r, c.g, c.b, menuAlpha));
            }
            Label(new Rect(0f, H - H * 0.06f - 30f * s, W - 40f * s, 30f * s), "W/S 선택   Enter 결정", hintStyle,
                new Color(Dim.r, Dim.g, Dim.b, menuAlpha * 0.6f));
        }

        // Fade from black at the start, back to black when leaving.
        float black = Mathf.Max(1f - Mathf.Clamp01(t / 1.8f), leaving);
        if (black > 0f)
        {
            GUI.color = new Color(0f, 0f, 0f, black);
            GUI.DrawTexture(new Rect(0f, 0f, W, H), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }

    private void DrawDust(Rect cover, float s)
    {
        foreach (Mote m in motes)
        {
            Vector2 n = new Vector2(lightArea.x + m.p.x * lightArea.width, lightArea.y + m.p.y * lightArea.height);
            Vector2 p = new Vector2(cover.x + n.x * cover.width, cover.y + n.y * cover.height);
            float twinkle = 0.5f + 0.5f * Mathf.Sin(t * 0.9f + m.phase * 3f);
            // Brightest in the middle of the shaft, fading toward its edges.
            float edge = Mathf.Sin(m.p.x * Mathf.PI) * Mathf.Sin(m.p.y * Mathf.PI);
            float r = m.size * s;
            GUI.color = new Color(1f, 1f, 1f, 0.35f * twinkle * edge);
            GUI.DrawTexture(new Rect(p.x - r, p.y - r, r * 2f, r * 2f), dot);
        }
        GUI.color = Color.white;
    }

    private void DrawRedBreath(Rect cover, float s)
    {
        Vector2 p = new Vector2(cover.x + redAccent.x * cover.width, cover.y + redAccent.y * cover.height);
        float breath = 0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 2f / 4.5f);
        float r = (110f + 20f * breath) * s;
        GUI.color = new Color(Ember.r, Ember.g * 0.6f, Ember.b * 0.6f, 0.10f + 0.10f * breath);
        GUI.DrawTexture(new Rect(p.x - r, p.y - r * 0.6f, r * 2f, r * 1.2f), glow);
        GUI.color = Color.white;
    }

    private static void Label(Rect r, string text, GUIStyle style, Color color)
    {
        Color old = GUI.color;
        GUI.color = color;
        GUI.Label(r, text, style);
        GUI.color = old;
    }

    private void BuildStyles(float s)
    {
        if (Mathf.Approximately(styleScale, s)) return;
        styleScale = s;
        itemStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(30f * s), alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow };
        itemStyle.normal.textColor = Color.white;
        hintStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(17f * s), alignment = TextAnchor.MiddleRight };
        hintStyle.normal.textColor = Color.white;
    }

    private void MakeTextures()
    {
        grain = new Texture2D(256, 256, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
        Color32[] px = new Color32[256 * 256];
        System.Random rng = new System.Random(7);
        for (int i = 0; i < px.Length; i++)
        {
            byte v = (byte)rng.Next(0, 256);
            px[i] = new Color32(v, v, v, 255);
        }
        grain.SetPixels32(px);
        grain.Apply();

        vignette = Radial(256, d => new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 0.85f, Mathf.InverseLerp(0.45f, 1.05f, d))));
        glow = Radial(128, d => new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - d), 2f)));
        dot = Radial(32, d => new Color(1f, 1f, 1f, Mathf.Clamp01(1f - d)));
    }

    // d is the distance from the centre: 0 in the middle, 1 at the edge midpoints.
    private static Texture2D Radial(int size, System.Func<float, Color> shade)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                tex.SetPixel(x, y, shade(Mathf.Sqrt(dx * dx + dy * dy)));
            }
        }
        tex.Apply();
        return tex;
    }
}
