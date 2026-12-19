using UnityEngine;

/// Katapulta, armata albo łucznik. Strzela po paraboli tak, żeby pocisk doleciał w zamek po 'flightTime' sekundach.
/// Z każdą falą strzela szybciej (GameManager.Difficulty).
/// Po 'shotsBeforeLeave' strzałach przestaje strzelać i jest oznaczony jako Finished
/// (EnemySpawner usuwa go i stawia nowego).
public class EnemyLauncher : MonoBehaviour
{
    public CastleHealth target;
    public Transform muzzle;              // miejsce wylotu pocisku (opcjonalnie); puste = góra modelu
    public GameObject projectilePrefab;   // puste = zwykła kula albo prosta strzała

    [Header("Rodzaj pocisku")]
    public bool arrow;                    // true = łucznik (strzała obracana w kierunku lotu)

    [Header("Strzelanie")]
    public float flightTime = 3f;         // armata ~2, katapulta ~4, łucznik ~1.4
    public Vector2 fireInterval = new Vector2(4f, 8f);
    [Range(0f, 1f)] public float aimSpread = 0.5f;
    public float damage = 5f;
    public float projectileScale = 3f;    // kula: średnica, strzała: długość
    public Color projectileColor = Color.black;

    [Header("Limit strzałów")]
    public int shotsBeforeLeave = 5;

    public bool Finished { get; private set; }

    int shotsFired;
    float timer;
    Vector3 fallbackMuzzleLocal;

    void Start()
    {
        timer = Random.Range(1f, fireInterval.y);
        if (muzzle == null) fallbackMuzzleLocal = ComputeFallbackMuzzle();
    }

    void Update()
    {
        if (Finished || target == null || GameManager.Instance == null || !GameManager.Instance.IsPlaying) return;

        timer -= Time.deltaTime * GameManager.Instance.Difficulty;
        if (timer <= 0f)
        {
            timer = Random.Range(fireInterval.x, fireInterval.y);
            Fire();
        }
    }

    void Fire()
    {
        Vector3 start = muzzle != null ? muzzle.position : transform.TransformPoint(fallbackMuzzleLocal);
        Vector3 aim = target.Center + Random.insideUnitSphere * target.Radius * aimSpread;

        // v = d/t - 0.5 * g * t
        Vector3 velocity = (aim - start) / flightTime - 0.5f * Physics.gravity * flightTime;

        Projectile p = arrow
            ? Projectile.SpawnArrow(projectilePrefab, start, projectileScale, projectileColor, damage)
            : Projectile.Spawn(projectilePrefab, start, projectileScale, projectileColor, damage, true);
        p.Launch(velocity);

        Effects.PlayLaunch(start, arrow ? 0.6f : projectileScale);

        shotsFired++;
        if (shotsFired >= shotsBeforeLeave) Finished = true;
    }

    // gdy nie ustawiono Muzzle: góra modelu, lekko do przodu (w stronę zamku)
    Vector3 ComputeFallbackMuzzle()
    {
        var renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return Vector3.up * 2f;

        Bounds b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);

        Vector3 top = b.center + Vector3.up * b.extents.y
                      + transform.forward * Mathf.Min(b.extents.x, b.extents.z) * 0.5f;
        return transform.InverseTransformPoint(top);
    }
}
