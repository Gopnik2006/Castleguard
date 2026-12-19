using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

/// Powieś na obiekcie Shield (dziecko XR Controller Left).
/// - blokuje pociski (wymaga Collidera, NIE trigger),
/// - wibruje kontrolerem przy zablokowaniu pocisku (HapticImpulsePlayer z kontrolera),
/// - jeśli w tarczy nie ma żadnego użytecznego collidera, sam dopasowuje Box Collider do modelu.
/// Rigidbody (kinematic) dodaje się automatycznie.
[RequireComponent(typeof(Rigidbody))]
public class ShieldBlocker : MonoBehaviour
{
    public bool autoFitCollider = true;
    [Range(0.05f, 1f)] public float thicknessRatio = 0.3f;
    public float sizeMultiplier = 1.1f;

    [Header("Przezroczystość")]
    [Tooltip("1 = pełna tarcza, mniej = bardziej przezroczysta. Działa w URP (Lit/Simple Lit/Unlit).")]
    [Range(0.1f, 1f)] public float opacity = 0.65f;

    [Header("Wibracje")]
    public float baseAmplitude = 0.35f;
    public float amplitudePerDamage = 0.04f;
    public float duration = 0.15f;

    HapticImpulsePlayer haptics;

    void Awake()
    {
        var rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        haptics = FindHaptics();

        if (autoFitCollider && !HasUsableCollider()) FitCollider();

        ApplyOpacity();
    }

    /// Robi materiały tarczy półprzezroczystymi (kopie materiałów tylko dla tej tarczy, assety zostają bez zmian).
    /// Uwaga do builda na gogle: ustaw też w materiałach Wood/Metal "Surface Type = Transparent" w Inspectorze,
    /// żeby Unity na pewno dołączył wariant shadera.
    void ApplyOpacity()
    {
        if (opacity >= 0.999f) return;

        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            foreach (var m in r.materials)   // .materials tworzy kopie przypisane do tego renderera
            {
                if (m == null) continue;

                if (m.HasProperty("_Surface"))   // URP: Surface Type -> Transparent (Alpha)
                {
                    m.SetOverrideTag("RenderType", "Transparent");
                    m.SetFloat("_Surface", 1f);
                    m.SetFloat("_Blend", 0f);
                    m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
                    m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_ZWrite", 0f);
                    m.DisableKeyword("_ALPHATEST_ON");
                    m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    m.SetShaderPassEnabled("DepthOnly", false);
                }

                if (m.HasProperty("_BaseColor"))
                {
                    Color c = m.GetColor("_BaseColor");
                    c.a = opacity;
                    m.SetColor("_BaseColor", c);
                }
                else if (m.HasProperty("_Color"))
                {
                    Color c = m.GetColor("_Color");
                    c.a = opacity;
                    m.SetColor("_Color", c);
                }
            }
        }
    }

    // najbliższy HapticImpulsePlayer w górę hierarchii, żeby lewa tarcza wibrowała lewą ręką, a prawa prawą
    HapticImpulsePlayer FindHaptics()
    {
        for (Transform t = transform; t != null; t = t.parent)
        {
            var h = t.GetComponentInChildren<HapticImpulsePlayer>();
            if (h != null) return h;
        }
        return null;
    }

    /// Wywoływane przez Projectile po zablokowaniu pocisku.
    public void OnBlocked(float damage)
    {
        if (haptics != null)
            haptics.SendHapticImpulse(Mathf.Clamp01(baseAmplitude + damage * amplitudePerDamage), duration);
    }

    bool HasUsableCollider()
    {
        foreach (var c in GetComponentsInChildren<Collider>())
        {
            if (!c.enabled || c.isTrigger) continue;
            var mc = c as MeshCollider;
            if (mc != null && mc.sharedMesh == null) continue;
            return true;
        }
        return false;
    }

    void FitCollider()
    {
        bool has = false;
        Bounds b = new Bounds();

        foreach (var mf in GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;

            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + new Vector3(
                    (i & 1) == 0 ? -mb.extents.x : mb.extents.x,
                    (i & 2) == 0 ? -mb.extents.y : mb.extents.y,
                    (i & 4) == 0 ? -mb.extents.z : mb.extents.z);

                Vector3 local = transform.InverseTransformPoint(mf.transform.TransformPoint(corner));
                if (!has) { b = new Bounds(local, Vector3.zero); has = true; }
                else b.Encapsulate(local);
            }
        }

        if (!has) return;

        foreach (var old in GetComponents<Collider>()) Destroy(old);

        Vector3 size = b.size * sizeMultiplier;
        float maxAxis = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
        int thin = 0;
        if (size.y < size[thin]) thin = 1;
        if (size.z < size[thin]) thin = 2;
        size[thin] = Mathf.Max(size[thin], maxAxis * thicknessRatio);

        var box = gameObject.AddComponent<BoxCollider>();
        box.center = b.center;
        box.size = size;
        box.isTrigger = false;
    }
}
