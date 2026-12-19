using UnityEngine;
using UnityEngine.UI;

/// Małe, kwadratowe okno wyboru zdolności nad prawą ręką (tworzy je AbilityManager).
/// Pokazuje 3 zdolności, zaznaczoną ramką, oraz cooldowny. Widoczne tylko w trakcie gry.
[RequireComponent(typeof(AbilityManager))]
public class AbilityPanel : MonoBehaviour
{
    [Tooltip("Wysokość panelu nad kontrolerem (w metrach gracza, przed skalą giganta).")]
    public float heightAboveHand = 0.14f;
    [Tooltip("Bok kwadratu (w metrach gracza).")]
    public float panelSize = 0.13f;

    const float Px = 300f;   // rozmiar kwadratu w pikselach canvasu

    static readonly Color Ready = new Color(0.25f, 0.75f, 0.35f, 1f);
    static readonly Color Charging = new Color(0.8f, 0.55f, 0.15f, 1f);
    static readonly Color Active = new Color(0.3f, 0.8f, 1f, 1f);

    AbilityManager mgr;
    Font font;
    Canvas canvas;
    Transform canvasTf;

    readonly Image[] border = new Image[AbilityManager.Count];
    readonly RectTransform[] fill = new RectTransform[AbilityManager.Count];
    readonly Image[] fillImage = new Image[AbilityManager.Count];
    readonly Text[] label = new Text[AbilityManager.Count];
    readonly Text[] status = new Text[AbilityManager.Count];

    void Start()
    {
        mgr = GetComponent<AbilityManager>();
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Build();
        canvas.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (canvas != null) Destroy(canvas.gameObject);
    }

    void LateUpdate()
    {
        if (canvas == null) return;

        var gm = GameManager.Instance;
        bool show = gm != null && gm.IsPlaying && mgr.RightController != null && mgr.Head != null;

        if (canvas.gameObject.activeSelf != show) canvas.gameObject.SetActive(show);
        if (!show) return;

        // nad prawą ręką, obrócone w stronę głowy (pionowo)
        float s = Mathf.Max(0.0001f, mgr.Head.transform.root.lossyScale.y);
        Vector3 pos = mgr.RightController.position + Vector3.up * heightAboveHand * s;
        Vector3 dir = pos - mgr.Head.transform.position;
        if (dir.sqrMagnitude < 1e-6f) dir = mgr.Head.transform.forward;

        canvasTf.SetPositionAndRotation(pos, Quaternion.LookRotation(dir, Vector3.up));
        canvasTf.localScale = Vector3.one * (panelSize / Px) * s;

        UpdateRows();
    }

    void UpdateRows()
    {
        for (int i = 0; i < AbilityManager.Count; i++)
        {
            border[i].enabled = i == mgr.Selected;

            float remaining = mgr.CooldownRemaining(i);
            float total = Mathf.Max(0.01f, mgr.CooldownTotal(i));

            float amount;
            Color color;
            string text;

            if (i == 0 && mgr.ShieldTimeLeft > 0f)
            {
                amount = Mathf.Clamp01(mgr.ShieldTimeLeft / Mathf.Max(0.01f, mgr.ShieldDuration));
                color = Active;
                text = Mathf.CeilToInt(mgr.ShieldTimeLeft) + "s";
            }
            else if (remaining > 0f)
            {
                amount = 1f - Mathf.Clamp01(remaining / total);
                color = Charging;
                text = Mathf.CeilToInt(remaining) + "s";
            }
            else
            {
                amount = 1f;
                color = Ready;
                text = "GOTOWE";
            }

            fill[i].anchorMax = new Vector2(amount, 1f);
            fillImage[i].color = color;
            status[i].text = text;

            bool dim = remaining > 0f && !(i == 0 && mgr.ShieldTimeLeft > 0f);
            label[i].color = dim ? new Color(1f, 1f, 1f, 0.6f) : Color.white;
        }
    }

    // ---------------------------------------------------------------- budowanie

    void Build()
    {
        var go = new GameObject("Okno zdolności", typeof(RectTransform));
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvasTf = go.transform;

        var rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(Px, Px);

        var bg = MakeRect("Tło", rt, new Vector2(0f, 0f), new Vector2(1f, 1f));
        bg.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.06f, 0.1f, 0.85f);

        for (int i = 0; i < AbilityManager.Count; i++)
        {
            float top = 1f - (10f + i * 100f) / Px;
            float bottom = top - 90f / Px;

            var row = MakeRect("Zdolność " + (i + 1), rt, new Vector2(10f / Px, bottom), new Vector2(1f - 10f / Px, top));

            // żółta ramka zaznaczenia (widoczna tylko dla wybranej zdolności)
            border[i] = row.gameObject.AddComponent<Image>();
            border[i].color = new Color(1f, 0.85f, 0.2f, 1f);

            var inner = MakeRect("Wnętrze", row, new Vector2(0f, 0f), new Vector2(1f, 1f));
            inner.offsetMin = new Vector2(5f, 5f);
            inner.offsetMax = new Vector2(-5f, -5f);
            inner.gameObject.AddComponent<Image>().color = new Color(0.1f, 0.12f, 0.18f, 1f);

            fill[i] = MakeRect("Wypełnienie", inner, new Vector2(0f, 0f), new Vector2(1f, 1f));
            fillImage[i] = fill[i].gameObject.AddComponent<Image>();

            label[i] = MakeText(inner, (i + 1) + "  " + AbilityManager.Names[i], 20,
                                new Vector2(0.04f, 0f), new Vector2(0.68f, 1f), TextAnchor.MiddleLeft);
            status[i] = MakeText(inner, "", 20,
                                 new Vector2(0.55f, 0f), new Vector2(0.97f, 1f), TextAnchor.MiddleRight);
        }
    }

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
        var rt = MakeRect("Tekst", parent, aMin, aMax);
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
}
