using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// Kalibracja wysokości gracza: po wciśnięciu przycisku na kontrolerze XR Origin jest przesuwany w pionie
/// tak, żeby głowa gracza znalazła się na zadanej wysokości. Dzięki temu stojąc i siedząc widzisz świat
/// z tego samego miejsca (uwzględnia skalę giganta). Powieś na "XR Origin (VR)".
///
/// Domyślne przyciski: A (prawy kontroler) i X (lewy kontroler); na HTC Vive: przycisk Menu (nad trackpadem). W symulatorze: przytrzymaj Spację i naciśnij 1
/// (prawy A) albo przytrzymaj Shift i naciśnij 1 (lewy X). Do testów w edytorze działa też klawisz F.
/// Wysokość ustawisz w Inspectorze (Target Height) albo suwakiem w menu gry.
public class PlayerHeightCalibrator : MonoBehaviour
{
    [Header("Referencje (puste = znajdzie samo)")]
    public Transform xrOrigin;            // puste = root kamery
    public Camera head;                   // puste = Camera.main

    [Header("Wysokość")]
    [Tooltip("Docelowa wysokość głowy nad podłogą w metrach GRACZA (przed skalą giganta). Można zmienić też suwakiem w menu.")]
    [Range(0.8f, 2.2f)] public float targetHeight = 1.7f;

    [Header("Kalibracja")]
    public bool calibrateOnStart = true;  // ustaw wysokość automatycznie po starcie sceny (także po RESET)
    public float startDelay = 1f;         // ile sekund poczekać, aż gogle zaczną śledzić głowę

    [Header("Przycisk")]
    [Tooltip("Opcjonalnie: własna akcja. Puste = A (prawy) i X (lewy) oraz klawisz F.")]
    public InputActionReference recenterAction;
    public bool logResult = true;

    /// Aktualna wysokość docelowa (m). Zmieniana z menu, przeżywa reset sceny.
    public static float TargetHeight { get; set; } = 1.7f;

    static bool initialized;
    const float MinTrackedHeight = 0.3f;  // poniżej tego uznajemy, że gogle jeszcze nie śledzą głowy

    float baseY;                          // wysokość świata, na której stoją "stopy" giganta (z początku sceny)
    InputAction action;
    bool ownsAction;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { initialized = false; }

    void Awake()
    {
        if (!initialized)
        {
            TargetHeight = targetHeight;
            initialized = true;
        }

        if (head == null) head = Camera.main;
        if (xrOrigin == null) xrOrigin = head != null ? head.transform.root : transform;
        baseY = xrOrigin.position.y;
    }

    void OnEnable()
    {
        if (recenterAction != null && recenterAction.action != null)
        {
            action = recenterAction.action;
        }
        else
        {
            action = new InputAction("RecenterHeight", InputActionType.Button);
            action.AddBinding("<XRController>{RightHand}/primaryButton");   // A
            action.AddBinding("<XRController>{LeftHand}/primaryButton");    // X
            action.AddBinding("<XRController>{RightHand}/menu");            // Vive: przycisk Menu nad trackpadem
            action.AddBinding("<XRController>{LeftHand}/menu");             // Vive: to samo na lewym kontrolerze
            action.AddBinding("<Keyboard>/f");                              // test w edytorze
            ownsAction = true;
        }

        action.performed += OnPressed;
        action.Enable();
    }

    void OnDisable()
    {
        if (action == null) return;
        action.performed -= OnPressed;

        if (ownsAction)
        {
            action.Disable();
            action.Dispose();
            ownsAction = false;
        }
        action = null;
    }

    IEnumerator Start()
    {
        if (!calibrateOnStart) yield break;

        yield return new WaitForSecondsRealtime(startDelay);

        // gogle mogą potrzebować chwili na śledzenie głowy: próbuj przez kilka sekund
        for (int i = 0; i < 10; i++)
        {
            if (Recenter(false)) yield break;
            yield return new WaitForSecondsRealtime(0.5f);
        }
    }

    void OnPressed(InputAction.CallbackContext ctx)
    {
        Recenter(true);
    }

    /// Ustawia XR Origin tak, żeby głowa była na wysokości TargetHeight. Można też wywołać z innego skryptu.
    public bool Recenter() { return Recenter(true); }

    bool Recenter(bool verbose)
    {
        if (xrOrigin == null || head == null) return false;

        float scale = xrOrigin.lossyScale.y;
        if (scale < 0.0001f) return false;

        // wysokość głowy nad podłogą origin, w metrach gracza (niezależna od tego, gdzie stoi origin w świecie)
        float h = xrOrigin.InverseTransformPoint(head.transform.position).y;

        if (h < MinTrackedHeight)
        {
            if (verbose && logResult)
                Debug.LogWarning("[Wysokość] Gogle nie śledzą jeszcze głowy (wysokość " + h.ToString("0.00") + " m).");
            return false;
        }

        float delta = TargetHeight - h;   // o ile metrów gracza trzeba podnieść (+) albo obniżyć (-) świat gracza

        Vector3 p = xrOrigin.position;
        p.y = baseY + delta * scale;
        xrOrigin.position = p;

        // panel menu / HUD ustaw ponownie przed nową pozycją głowy
        var ui = FindFirstObjectByType<GameUI>();
        if (ui != null) ui.RefreshPlacement();

        if (logResult && verbose)
            Debug.Log("[Wysokość] Głowa: " + h.ToString("0.00") + " m, cel: " + TargetHeight.ToString("0.00") +
                      " m, korekta: " + delta.ToString("+0.00;-0.00;0.00") + " m (skala x" + scale.ToString("0.#") + ")");

        return true;
    }
}
