using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

/// Trzy zdolności na prawym kontrolerze (aktywne tylko w trakcie gry, każda ma własny cooldown):
///   1. TARCZA     - prawy kontroler staje się drugą tarczą na kilka sekund,
///   2. LECZENIE   - zamek odzyskuje część HP (domyślnie 25%),
///   3. ZNISZCZENIE - znikają wszyscy wrogowie (katapulty, armaty, łucznicy).
///
/// Sterowanie (prawy kontroler): B (Vive: kliknięcie trackpada) = następna zdolność, chwyt (grip) = użyj wybranej.
/// W symulatorze: przytrzymaj Spację, potem 2 (B) i G (grip). Test z klawiatury: V = następna, B = użyj.
/// Powieś na "XR Origin (VR)" albo na dowolnym obiekcie. Małe okno wyboru nad prawą ręką tworzy się samo (AbilityPanel).
public class AbilityManager : MonoBehaviour
{
    public const int Count = 3;
    public static readonly string[] Names = { "TARCZA", "LECZENIE", "ZNISZCZENIE" };

    [Header("Referencje (puste = znajdzie samo)")]
    public Transform rightController;        // obiekt "XR Controller Right"
    public ShieldBlocker shieldTemplate;     // lewa tarcza; z niej powstaje druga
    public CastleHealth castle;
    public EnemySpawner enemySpawner;
    public Camera head;

    [Header("1. Druga tarcza")]
    public float shieldDuration = 10f;
    public float shieldCooldown = 30f;

    [Header("2. Leczenie zamku")]
    [Range(0f, 1f)] public float healFraction = 0.25f;   // ułamek maksymalnego HP
    public float healCooldown = 30f;

    [Header("3. Zniszczenie wszystkich wrogów")]
    public float wipeCooldown = 30f;
    [Tooltip("Tyle sekund po zniszczeniu nie pojawiają się nowi wrogowie (inaczej od razu wróciliby na miejsce).")]
    public float wipeRespawnDelay = 8f;

    [Header("Przyciski (puste = B zmienia, chwyt używa)")]
    public InputActionReference cycleAction;
    public InputActionReference useAction;

    public int Selected { get; private set; }
    public float ShieldTimeLeft { get; private set; }
    public Transform RightController { get { return rightController; } }
    public Camera Head { get { return head; } }

    readonly float[] cooldown = new float[Count];
    GameObject secondShield;
    HapticImpulsePlayer haptics;

    InputAction cycle, use;
    bool ownsCycle, ownsUse;

    public float CooldownTotal(int i)
    {
        switch (i)
        {
            case 0: return shieldCooldown;
            case 1: return healCooldown;
            default: return wipeCooldown;
        }
    }

    public float CooldownRemaining(int i) { return cooldown[i]; }
    public bool IsReady(int i) { return cooldown[i] <= 0f; }
    public float ShieldDuration { get { return shieldDuration; } }

    bool GameActive { get { return GameManager.Instance != null && GameManager.Instance.IsPlaying; } }

    // ------------------------------------------------------------ start

    void Awake()
    {
        if (head == null) head = Camera.main;
        Transform root = head != null ? head.transform.root : transform.root;

        if (rightController == null) rightController = FindRightController(root);
        if (shieldTemplate == null) shieldTemplate = FindFirstObjectByType<ShieldBlocker>();
        if (castle == null) castle = FindFirstObjectByType<CastleHealth>();
        if (enemySpawner == null) enemySpawner = FindFirstObjectByType<EnemySpawner>();

        if (rightController != null)
            haptics = rightController.GetComponentInChildren<HapticImpulsePlayer>();

        if (rightController == null)
            Debug.LogWarning("[Zdolności] Nie znaleziono prawego kontrolera. Przypisz pole Right Controller (obiekt \"XR Controller Right\").");
        if (shieldTemplate == null)
            Debug.LogWarning("[Zdolności] Nie znaleziono tarczy (ShieldBlocker). Druga tarcza nie będzie działać.");

        if (GetComponent<AbilityPanel>() == null) gameObject.AddComponent<AbilityPanel>();
    }

    static Transform FindRightController(Transform root)
    {
        Transform fallback = null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (n == "xr controller right") return t;
            if (fallback == null && n.Contains("right") && n.Contains("controller") && !n.Contains("[")) fallback = t;
        }
        return fallback;
    }

    void OnEnable()
    {
        cycle = Resolve(cycleAction, "AbilityCycle", out ownsCycle,
                        "<XRController>{RightHand}/secondaryButton",   // Oculus/Quest: B
                        "<XRController>{RightHand}/trackpadClicked",   // HTC Vive: kliknięcie trackpada
                        "<Keyboard>/v");
        use = Resolve(useAction, "AbilityUse", out ownsUse,
                      "<XRController>{RightHand}/gripButton", "<Keyboard>/b");

        cycle.performed += OnCycle;
        use.performed += OnUse;
        cycle.Enable();
        use.Enable();
    }

    void OnDisable()
    {
        Release(ref cycle, OnCycle, ownsCycle);
        Release(ref use, OnUse, ownsUse);
        ownsCycle = ownsUse = false;
    }

    static InputAction Resolve(InputActionReference reference, string name, out bool owns, params string[] paths)
    {
        if (reference != null && reference.action != null)
        {
            owns = false;
            return reference.action;
        }

        var a = new InputAction(name, InputActionType.Button);
        foreach (var p in paths) a.AddBinding(p);
        owns = true;
        return a;
    }

    static void Release(ref InputAction a, System.Action<InputAction.CallbackContext> handler, bool owns)
    {
        if (a == null) return;
        a.performed -= handler;
        if (owns)
        {
            a.Disable();
            a.Dispose();
        }
        a = null;
    }

    // ------------------------------------------------------------ pętla

    void Update()
    {
        if (!GameActive) return;

        float dt = Time.deltaTime;
        for (int i = 0; i < Count; i++)
            if (cooldown[i] > 0f) cooldown[i] = Mathf.Max(0f, cooldown[i] - dt);

        if (ShieldTimeLeft > 0f)
        {
            ShieldTimeLeft -= dt;
            if (ShieldTimeLeft <= 0f) EndShield();
        }
    }

    void OnCycle(InputAction.CallbackContext ctx)
    {
        if (!GameActive) return;
        Selected = (Selected + 1) % Count;
        Rumble(0.15f, 0.05f);
    }

    void OnUse(InputAction.CallbackContext ctx)
    {
        if (!GameActive) return;
        Use(Selected);
    }

    /// Wybiera zdolność (0 = tarcza, 1 = leczenie, 2 = zniszczenie).
    public void Select(int index) { Selected = Mathf.Clamp(index, 0, Count - 1); }

    /// Używa zdolności, jeśli jest gotowa. Zwraca true, gdy się udało.
    public bool Use(int index)
    {
        if (!GameActive || index < 0 || index >= Count) return false;

        if (cooldown[index] > 0f)
        {
            Effects.PlayDeny();
            return false;
        }

        bool ok = false;
        switch (index)
        {
            case 0: ok = StartShield(); break;
            case 1: ok = Heal(); break;
            case 2: ok = Wipe(); break;
        }

        if (!ok) { Effects.PlayDeny(); return false; }

        cooldown[index] = CooldownTotal(index);
        Effects.PlayAbilityUse();
        Rumble(0.5f, 0.15f);
        return true;
    }

    // ------------------------------------------------------------ zdolności

    bool StartShield()
    {
        if (rightController == null || shieldTemplate == null) return false;

        if (secondShield != null) Destroy(secondShield);

        secondShield = Instantiate(shieldTemplate.gameObject, rightController);
        secondShield.name = "Shield (prawa ręka)";

        // ten sam rozmiar w świecie co lewa tarcza, mimo odbicia lustrzanego (ujemna skala) prawego kontrolera
        Vector3 parent = rightController.lossyScale;
        Vector3 template = shieldTemplate.transform.lossyScale;
        if (Mathf.Abs(parent.x) > 1e-5f && Mathf.Abs(parent.y) > 1e-5f && Mathf.Abs(parent.z) > 1e-5f)
            secondShield.transform.localScale = new Vector3(template.x / parent.x, template.y / parent.y, template.z / parent.z);

        ShieldTimeLeft = shieldDuration;
        return true;
    }

    void EndShield()
    {
        ShieldTimeLeft = 0f;
        if (secondShield != null) Destroy(secondShield);
        secondShield = null;
    }

    bool Heal()
    {
        if (castle == null) return false;

        castle.Heal(castle.maxHealth * healFraction);
        Effects.PlayHeal(castle.Center, castle.Radius * 0.25f);
        return true;
    }

    bool Wipe()
    {
        if (enemySpawner == null) return false;

        int n = enemySpawner.DestroyAllEnemies(wipeRespawnDelay);
        Debug.Log("[Zdolności] Zniszczono wrogów: " + n);
        return true;
    }

    void Rumble(float amplitude, float duration)
    {
        if (haptics != null) haptics.SendHapticImpulse(amplitude, duration);
    }

    void OnDestroy()
    {
        if (secondShield != null) Destroy(secondShield);
    }
}
