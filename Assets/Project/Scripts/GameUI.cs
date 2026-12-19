using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// Cały interfejs VR budowany w kodzie:
///  - HUD: HP zamka (pasek), numer fali, czas do wygranej, bloki, przycisk pauzy,
///  - baner "FALA n" przy każdej nowej fali,
///  - menu (Ready/Pauza): suwaki wartości startowych, START/WZNÓW, RESET,
///  - ekran końca gry (ZWYCIĘSTWO / GAME OVER): statystyki, wynik, rekord, RESET.
/// Powieś na pustym obiekcie "GameUI".
public class GameUI : MonoBehaviour
{
    public Transform xrOrigin;                    // puste = root kamery
    public Camera playerCamera;                   // puste = Camera.main
    public CastleHealth castle;
    public float distance = 2f;                   // odległość panelu od głowy (mnożona przez skalę giganta)
    public InputActionReference toggleMenuAction; // opcjonalnie: przycisk Menu na kontrolerze

    Font font;
    Canvas canvas;
    Text hpText, waveText, timerText, blockText, bannerText;
    Text titleText, enemyLabel, archerLabel, meteorLabel, heightLabel, primaryLabel;
    Text resultTitle, resultStats;
    RectTransform hpFill;
    Image hpFillImage;
    GameObject menuPanel, resultPanel, pauseButton, primaryButton;
    GameState lastState = (GameState)(-1);
    float bannerTimer;

    static readonly Color PanelColor = new Color(0.05f, 0.07f, 0.12f, 0.88f);
    static readonly Color ButtonColor = new Color(0.2f, 0.35f, 0.6f, 1f);

    void Start()
    {
        if (playerCamera == null) playerCamera = Camera.main;
        if (xrOrigin == null && playerCamera != null) xrOrigin = playerCamera.transform.root;
        if (castle == null) castle = FindFirstObjectByType<CastleHealth>();

        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        if (FindFirstObjectByType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<XRUIInputModule>();
        }

        BuildUI();
        PlaceInFront();

        if (GameManager.Instance != null) GameManager.Instance.OnWaveChanged += OnWave;

        if (toggleMenuAction != null)
        {
            toggleMenuAction.action.Enable();
            toggleMenuAction.action.performed += OnToggle;
        }
    }

    void OnDestroy()
    {
        if (GameManager.Instance != null) GameManager.Instance.OnWaveChanged -= OnWave;
        if (toggleMenuAction != null) toggleMenuAction.action.performed -= OnToggle;
    }

    void OnToggle(InputAction.CallbackContext ctx)
    {
        if (GameManager.Instance != null) GameManager.Instance.TogglePause();
    }

    void OnWave(int wave)
    {
        if (bannerText == null) return;
        bannerText.text = "FALA " + wave;
        bannerTimer = 2.5f;
    }

    void Update()
    {
        var gm = GameManager.Instance;
        if (gm == null || canvas == null) return;

        if (gm.State != lastState)
        {
            lastState = gm.State;
            RefreshState(gm.State);
        }

        if (castle != null)
        {
            float ratio = castle.maxHealth > 0f ? castle.Current / castle.maxHealth : 0f;
            hpText.text = "ZAMEK: " + Mathf.CeilToInt(castle.Current) + " / " + Mathf.CeilToInt(castle.maxHealth);
            hpFill.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
            hpFillImage.color = Color.Lerp(new Color(0.85f, 0.15f, 0.1f), new Color(0.2f, 0.8f, 0.25f), ratio);
        }

        int t = Mathf.CeilToInt(gm.TimeLeft);
        waveText.text = "Fala " + gm.CurrentWave + "/" + gm.totalWaves;
        timerText.text = string.Format("Czas: {0}:{1:00}", t / 60, t % 60);
        blockText.text = "Bloki: " + gm.BlockedCount;

        enemyLabel.text = "Katapulty i armaty na starcie: " + GameManager.EnemyCount;
        archerLabel.text = "Łucznicy na starcie: " + GameManager.ArcherCount;
        meteorLabel.text = "Meteoryty na minutę (start): " + GameManager.MeteorsPerMinute;
        heightLabel.text = "Wysokość gracza: " + Mathf.RoundToInt(PlayerHeightCalibrator.TargetHeight * 100f) + " cm   (A / X / Menu = ustaw)";

        // baner fali: znika płynnie
        if (bannerTimer > 0f)
        {
            bannerTimer -= Time.unscaledDeltaTime;
            var c = bannerText.color;
            c.a = Mathf.Clamp01(bannerTimer / 0.8f);
            bannerText.color = c;
        }
        else if (bannerText.color.a > 0f)
        {
            var c = bannerText.color;
            c.a = 0f;
            bannerText.color = c;
        }
    }

    void RefreshState(GameState state)
    {
        bool ended = state == GameState.Won || state == GameState.Lost;

        menuPanel.SetActive(state == GameState.Ready || state == GameState.Paused);
        resultPanel.SetActive(ended);
        pauseButton.SetActive(state == GameState.Playing);

        titleText.text = state == GameState.Ready ? "OBRONA ZAMKU" : "PAUZA";
        primaryLabel.text = state == GameState.Ready ? "START" : "WZNÓW";

        if (ended) FillResult(state);
        if (state != GameState.Playing) PlaceInFront();
    }

    void FillResult(GameState state)
    {
        var gm = GameManager.Instance;
        bool won = state == GameState.Won;

        resultTitle.text = won ? "ZWYCIĘSTWO!" : "GAME OVER";
        resultTitle.color = won ? new Color(0.4f, 1f, 0.5f) : new Color(1f, 0.35f, 0.3f);

        int time = Mathf.FloorToInt(gm.Elapsed);
        int hp = castle != null ? Mathf.CeilToInt(castle.Current) : 0;

        resultStats.text =
            "Fala: " + gm.CurrentWave + " / " + gm.totalWaves + "\n" +
            "Czas: " + (time / 60) + ":" + (time % 60).ToString("00") + "\n" +
            "Zablokowane pociski: " + gm.BlockedCount + "\n" +
            "Trafienia w zamek: " + gm.CastleHits + "\n" +
            "HP zamku: " + hp + "\n\n" +
            "WYNIK: " + gm.Score + "\n" +
            "Rekord: " + Mathf.Max(GameManager.BestScore, gm.Score);
    }

    /// Ustawia panel ponownie przed graczem (wywoływane po kalibracji wysokości).
    public void RefreshPlacement()
    {
        if (canvas != null) PlaceInFront();
    }

    void PlaceInFront()
    {
        if (playerCamera == null) return;
        float s = xrOrigin != null ? xrOrigin.lossyScale.y : 1f;

        Vector3 fwd = playerCamera.transform.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        fwd.Normalize();

        Vector3 pos = playerCamera.transform.position + fwd * distance * s + Vector3.down * 0.15f * s;
        canvas.transform.position = pos;
        canvas.transform.rotation = Quaternion.LookRotation(pos - playerCamera.transform.position);
        canvas.transform.localScale = Vector3.one * 0.0015f * s;
    }

    // ---------------------------------------------------------------- budowanie UI

    void BuildUI()
    {
        var go = new GameObject("VR Game Canvas", typeof(RectTransform));
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = playerCamera;
        go.AddComponent<TrackedDeviceGraphicRaycaster>();
        var rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(800f, 640f);

        // --- HUD (zawsze widoczny)
        hpText = MakeText(rt, "", 24, V(0f, 0.92f), V(0.31f, 1f), TextAnchor.MiddleLeft);
        waveText = MakeText(rt, "", 26, V(0.31f, 0.92f), V(0.50f, 1f), TextAnchor.MiddleCenter);
        timerText = MakeText(rt, "", 26, V(0.50f, 0.92f), V(0.70f, 1f), TextAnchor.MiddleCenter);
        blockText = MakeText(rt, "", 22, V(0.70f, 0.92f), V(0.86f, 1f), TextAnchor.MiddleCenter);

        var barBg = MakeRect("HPBarBG", rt, V(0f, 0.875f), V(1f, 0.915f));
        barBg.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
        hpFill = MakeRect("HPBarFill", barBg, V(0f, 0f), V(1f, 1f));
        hpFillImage = hpFill.gameObject.AddComponent<Image>();

        Text unused;
        var pause = MakeButton(rt, "II", V(0.87f, 0.92f), V(1f, 1f), () => GameManager.Instance.Pause(), out unused);
        pauseButton = pause.gameObject;

        // --- Menu (Ready / Pauza)
        var menu = MakeRect("Menu", rt, V(0f, 0f), V(1f, 0.85f));
        menu.gameObject.AddComponent<Image>().color = PanelColor;
        menuPanel = menu.gameObject;

        titleText = MakeText(menu, "", 44, V(0f, 0.89f), V(1f, 1f), TextAnchor.MiddleCenter);

        enemyLabel = MakeText(menu, "", 24, V(0.05f, 0.79f), V(0.95f, 0.88f), TextAnchor.MiddleLeft);
        MakeSlider(menu, V(0.05f, 0.725f), V(0.95f, 0.79f), 0, 6, GameManager.EnemyCount,
                   v => GameManager.EnemyCount = (int)v);

        archerLabel = MakeText(menu, "", 24, V(0.05f, 0.625f), V(0.95f, 0.715f), TextAnchor.MiddleLeft);
        MakeSlider(menu, V(0.05f, 0.56f), V(0.95f, 0.625f), 0, 6, GameManager.ArcherCount,
                   v => GameManager.ArcherCount = (int)v);

        meteorLabel = MakeText(menu, "", 24, V(0.05f, 0.46f), V(0.95f, 0.55f), TextAnchor.MiddleLeft);
        MakeSlider(menu, V(0.05f, 0.395f), V(0.95f, 0.46f), 0, 30, GameManager.MeteorsPerMinute,
                   v => GameManager.MeteorsPerMinute = (int)v);

        // wysokość gracza w cm; sama wartość jest tylko zapamiętywana, ustawia ją przycisk A / X na kontrolerze
        heightLabel = MakeText(menu, "", 24, V(0.05f, 0.295f), V(0.95f, 0.385f), TextAnchor.MiddleLeft);
        MakeSlider(menu, V(0.05f, 0.23f), V(0.95f, 0.295f), 100, 220,
                   Mathf.RoundToInt(PlayerHeightCalibrator.TargetHeight * 100f),
                   v => PlayerHeightCalibrator.TargetHeight = v / 100f);

        var primary = MakeButton(menu, "START", V(0.05f, 0.03f), V(0.48f, 0.2f),
                                 () => GameManager.Instance.StartOrResume(), out primaryLabel);
        primaryButton = primary.gameObject;
        MakeButton(menu, "RESET", V(0.52f, 0.03f), V(0.95f, 0.2f),
                   () => GameManager.Instance.ResetGame(), out unused);

        // --- Ekran końca gry
        var result = MakeRect("Result", rt, V(0f, 0f), V(1f, 0.85f));
        result.gameObject.AddComponent<Image>().color = PanelColor;
        resultPanel = result.gameObject;

        resultTitle = MakeText(result, "", 56, V(0f, 0.8f), V(1f, 1f), TextAnchor.MiddleCenter);
        resultStats = MakeText(result, "", 28, V(0.1f, 0.24f), V(0.9f, 0.8f), TextAnchor.MiddleCenter);
        MakeButton(result, "RESET", V(0.25f, 0.04f), V(0.75f, 0.2f),
                   () => GameManager.Instance.ResetGame(), out unused);
        resultPanel.SetActive(false);

        // --- Baner fali (na wierzchu)
        bannerText = MakeText(rt, "", 90, V(0f, 0.45f), V(1f, 0.72f), TextAnchor.MiddleCenter);
        bannerText.color = new Color(1f, 0.85f, 0.2f, 0f);
    }

    static Vector2 V(float x, float y) { return new Vector2(x, y); }

    RectTransform MakeRect(string name, Transform parent, Vector2 aMin, Vector2 aMax)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return rt;
    }

    Text MakeText(Transform parent, string content, int size, Vector2 aMin, Vector2 aMax, TextAnchor anchor)
    {
        var rt = MakeRect("Text", parent, aMin, aMax);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = font;
        t.text = content;
        t.fontSize = size;
        t.alignment = anchor;
        t.color = Color.white;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    Button MakeButton(Transform parent, string label, Vector2 aMin, Vector2 aMax, UnityAction onClick, out Text labelText)
    {
        var rt = MakeRect("Button " + label, parent, aMin, aMax);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = Color.white;
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;

        var c = btn.colors;
        c.normalColor = ButtonColor;
        c.highlightedColor = new Color(0.4f, 0.65f, 1f);
        c.pressedColor = new Color(0.1f, 0.2f, 0.4f);
        c.selectedColor = ButtonColor;
        btn.colors = c;

        btn.onClick.AddListener(onClick);
        labelText = MakeText(rt, label, 32, V(0f, 0f), V(1f, 1f), TextAnchor.MiddleCenter);
        return btn;
    }

    Slider MakeSlider(Transform parent, Vector2 aMin, Vector2 aMax, int min, int max, int value, UnityAction<float> onChange)
    {
        var root = MakeRect("Slider", parent, aMin, aMax);

        var bg = MakeRect("Background", root, V(0f, 0.3f), V(1f, 0.7f));
        bg.gameObject.AddComponent<Image>().color = new Color(0.15f, 0.15f, 0.2f, 1f);

        var fillArea = MakeRect("Fill Area", root, V(0f, 0.3f), V(1f, 0.7f));
        fillArea.offsetMin = new Vector2(5f, 0f);
        fillArea.offsetMax = new Vector2(-15f, 0f);
        var fill = MakeRect("Fill", fillArea, V(0f, 0f), V(1f, 1f));
        fill.gameObject.AddComponent<Image>().color = new Color(0.3f, 0.6f, 0.9f, 1f);

        var handleArea = MakeRect("Handle Slide Area", root, V(0f, 0f), V(1f, 1f));
        handleArea.offsetMin = new Vector2(10f, 0f);
        handleArea.offsetMax = new Vector2(-10f, 0f);
        var handle = MakeRect("Handle", handleArea, V(0f, 0f), V(0f, 1f));
        handle.sizeDelta = new Vector2(30f, 0f);
        var handleImg = handle.gameObject.AddComponent<Image>();
        handleImg.color = Color.white;

        var s = root.gameObject.AddComponent<Slider>();
        s.fillRect = fill;
        s.handleRect = handle;
        s.targetGraphic = handleImg;
        s.direction = Slider.Direction.LeftToRight;
        s.minValue = min;
        s.maxValue = max;
        s.wholeNumbers = true;
        s.value = value;
        s.onValueChanged.AddListener(onChange);
        return s;
    }
}
