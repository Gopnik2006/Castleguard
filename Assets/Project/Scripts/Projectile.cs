using UnityEngine;

/// Pocisk: kula (katapulta/armata), strzała (łucznik) albo meteoryt.
/// Oprócz zwykłych kolizji sprawdza całą trasę lotu między klatkami fizyki (SphereCast),
/// dzięki czemu szybki pocisk nie przelatuje przez cienką tarczę.
[RequireComponent(typeof(Rigidbody))]
public class Projectile : MonoBehaviour
{
    public float damage = 5f;
    public float lifetime = 25f;
    public GameObject hitEffect;
    [Range(0.1f, 1f)] public float sweepRadiusFactor = 0.5f;
    public float effectSize = 3f;          // wielkość efektów cząsteczkowych przy trafieniu
    public bool alignToVelocity;           // strzały: obracaj w kierunku lotu

    public static bool LogHits = false;    // true = wypisuje w Console, w co trafił pocisk

    Rigidbody rb;
    Vector3 lastPos;
    float sweepRadius = 0.5f;
    bool done;

    public static Projectile Spawn(GameObject prefab, Vector3 position, float scale, Color color,
                                   float damage, bool useGravity)
    {
        GameObject go;
        if (prefab != null)
        {
            go = Instantiate(prefab, position, Quaternion.identity);
        }
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.transform.position = position;
            go.transform.localScale = Vector3.one * scale;
            go.GetComponent<Renderer>().material.color = color;
        }

        var p = Setup(go, damage, useGravity);
        p.effectSize = scale;
        return p;
    }

    /// Strzała: długi, cienki pocisk obracany zgodnie z kierunkiem lotu. 'length' = długość strzały.
    public static Projectile SpawnArrow(GameObject prefab, Vector3 position, float length, Color color, float damage)
    {
        GameObject go;
        if (prefab != null)
        {
            go = Instantiate(prefab, position, Quaternion.identity);
        }
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.position = position;
            go.transform.localScale = new Vector3(length * 0.06f, length * 0.06f, length);
            go.GetComponent<Renderer>().material.color = color;
        }

        var p = Setup(go, damage, true);
        p.alignToVelocity = true;
        p.sweepRadiusFactor = 0.25f;
        p.effectSize = Mathf.Max(0.5f, length * 0.25f);
        return p;
    }

    static Projectile Setup(GameObject go, float damage, bool useGravity)
    {
        var body = go.GetComponent<Rigidbody>();
        if (body == null) body = go.AddComponent<Rigidbody>();
        body.useGravity = useGravity;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        var p = go.GetComponent<Projectile>();
        if (p == null) p = go.AddComponent<Projectile>();
        p.damage = damage;
        return p;
    }

    public void Launch(Vector3 velocity)
    {
        if (alignToVelocity && velocity.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.LookRotation(velocity);
        GetComponent<Rigidbody>().linearVelocity = velocity;
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        lastPos = transform.position;
    }

    void Start()
    {
        Destroy(gameObject, lifetime);

        var col = GetComponentInChildren<Collider>();
        if (col != null)
        {
            Vector3 e = col.bounds.extents;
            sweepRadius = Mathf.Max(0.05f, Mathf.Max(e.x, Mathf.Max(e.y, e.z)) * sweepRadiusFactor);
        }
    }

    void FixedUpdate()
    {
        if (done) return;

        if (alignToVelocity && rb.linearVelocity.sqrMagnitude > 0.1f)
        {
            rb.angularVelocity = Vector3.zero;
            rb.rotation = Quaternion.LookRotation(rb.linearVelocity);
        }

        Vector3 pos = rb.position;
        Vector3 delta = pos - lastPos;
        float dist = delta.magnitude;

        if (dist > 0.001f)
        {
            var hits = Physics.SphereCastAll(lastPos, sweepRadius, delta / dist, dist, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (var h in hits)
            {
                if (IsIgnored(h.collider)) continue;
                Resolve(h.collider, h.point == Vector3.zero ? pos : h.point);
                return;
            }
        }

        lastPos = pos;
    }

    void OnCollisionEnter(Collision collision)
    {
        if (done) return;
        if (IsIgnored(collision.collider)) return;
        Resolve(collision.collider, transform.position);
    }

    bool IsIgnored(Collider c)
    {
        if (c.transform.IsChildOf(transform)) return true;
        if (c.GetComponentInParent<Projectile>() != null) return true;
        if (c.GetComponentInParent<EnemyLauncher>() != null) return true;
        return false;
    }

    void Resolve(Collider other, Vector3 point)
    {
        done = true;
        if (LogHits) Debug.Log("Projectile hit: " + other.name + " (root: " + other.transform.root.name + ")");

        var shield = other.GetComponentInParent<ShieldBlocker>();
        if (shield != null)
        {
            if (GameManager.Instance != null) GameManager.Instance.AddBlock();
            shield.OnBlocked(damage);
            Effects.PlayBlock(point, effectSize);
        }
        else
        {
            var castle = other.GetComponentInParent<CastleHealth>();
            if (castle != null)
            {
                castle.TakeDamage(damage);
                if (GameManager.Instance != null) GameManager.Instance.AddCastleHit();
                Effects.PlayCastleHit(point, effectSize);
            }
            else
            {
                Effects.PlayGroundHit(point, effectSize);
            }
        }

        if (hitEffect != null) Instantiate(hitEffect, point, Quaternion.identity);
        Destroy(gameObject);
    }
}