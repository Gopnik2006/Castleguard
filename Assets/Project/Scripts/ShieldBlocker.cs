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

        haptics = GetComponentInParent<HapticImpulsePlayer>();
        if (haptics == null) haptics = transform.root.GetComponentInChildren<HapticImpulsePlayer>();

        if (autoFitCollider && !HasUsableCollider()) FitCollider();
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