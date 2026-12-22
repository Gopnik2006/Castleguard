using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerHeightCalibrator : MonoBehaviour
{
    [Header("Referencje (puste = znajdzie samo)")]
    public Transform xrOrigin;            
    public Camera head;                   

    [Header("Stała pozycja Y")]
    [Tooltip("Włączone: przycisk ustawia XR Origin DOKŁADNIE na współrzędnej Y poniżej (świat), bez liczenia ze skali.")]
    public bool useFixedY = true;
    [Tooltip("Docelowa współrzędna Y XR Origin w świecie (ta sama, którą widzisz w Transform > Position Y).")]
    public float fixedY = 0f;
    [Tooltip("Dodatkowo skoryguj o różnicę wysokości głowy (stojąc/siedząc) względem Target Height. To używa skali giganta.")]
    public bool compensateHeadHeight = false;

    [Header("Wysokość")]
    [Tooltip("Docelowa wysokość głowy nad podłogą w metrach GRACZA (przed skalą giganta). Można zmienić też suwakiem w menu.")]
    [Range(0.8f, 2.2f)] public float targetHeight = 1.7f;

    [Header("Kalibracja")]
    public bool calibrateOnStart = true;  
    public float startDelay = 1f;         

    [Header("Przycisk")]
    [Tooltip("Opcjonalnie: własna akcja. Puste = A (prawy) i X (lewy) oraz klawisz F.")]
    public InputActionReference recenterAction;
    public bool logResult = true;

  
    public static float TargetHeight { get; set; } = 1.7f;

    static bool initialized;
    const float MinTrackedHeight = 0.3f;  

    float baseY;                          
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
            action.AddBinding("<XRController>{RightHand}/primaryButton");   
            action.AddBinding("<XRController>{LeftHand}/primaryButton");    
            action.AddBinding("<XRController>{RightHand}/menu");            
            action.AddBinding("<XRController>{LeftHand}/menu");             
            action.AddBinding("<Keyboard>/f");                              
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

    
    public bool Recenter() { return Recenter(true); }


    public void ApplyLive()
    {
        if (xrOrigin == null || head == null) return;

        float scale = xrOrigin.lossyScale.y;
        if (scale < 0.0001f) return;

        float h = xrOrigin.InverseTransformPoint(head.transform.position).y;
        if (h < MinTrackedHeight) return;   

        Vector3 p = xrOrigin.position;
        p.y = (useFixedY ? fixedY : baseY) + (TargetHeight - h) * scale;
        xrOrigin.position = p;
    }

    bool Recenter(bool verbose)
    {
        if (xrOrigin == null || head == null) return false;

        if (useFixedY && !compensateHeadHeight)
        {
            Vector3 q = xrOrigin.position;
            q.y = fixedY;
            xrOrigin.position = q;

            var ui0 = FindFirstObjectByType<GameUI>();
            if (ui0 != null) ui0.RefreshPlacement();

            if (logResult && verbose) Debug.Log("[Wysokość] XR Origin ustawiony na Y = " + fixedY.ToString("0.00"));
            return true;
        }

        float scale = xrOrigin.lossyScale.y;
        if (scale < 0.0001f) return false;

        float h = xrOrigin.InverseTransformPoint(head.transform.position).y;

        if (h < MinTrackedHeight)
        {
            if (verbose && logResult)
                Debug.LogWarning("[Wysokość] Gogle nie śledzą jeszcze głowy (wysokość " + h.ToString("0.00") + " m).");
            return false;
        }

        float delta = TargetHeight - h;   

        Vector3 p = xrOrigin.position;
        p.y = (useFixedY ? fixedY : baseY) + delta * scale;
        xrOrigin.position = p;

        var ui = FindFirstObjectByType<GameUI>();
        if (ui != null) ui.RefreshPlacement();

        if (logResult && verbose)
            Debug.Log("[Wysokość] Głowa: " + h.ToString("0.00") + " m, cel: " + TargetHeight.ToString("0.00") +
                      " m, korekta: " + delta.ToString("+0.00;-0.00;0.00") + " m (skala x" + scale.ToString("0.#") + ")");

        return true;
    }
}
