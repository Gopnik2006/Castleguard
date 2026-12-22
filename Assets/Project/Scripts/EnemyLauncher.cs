using UnityEngine;

public class EnemyLauncher : MonoBehaviour
{
    public CastleHealth target;
    public Transform muzzle;             
    public GameObject projectilePrefab;   

    [Header("Rodzaj pocisku")]
    public bool arrow;                    

    [Header("Strzelanie")]
    public float flightTime = 3f;         
    public Vector2 fireInterval = new Vector2(4f, 8f);
    [Range(0f, 1f)] public float aimSpread = 0.5f;
    public float damage = 5f;
    public float projectileScale = 3f;    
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

      
        Vector3 velocity = (aim - start) / flightTime - 0.5f * Physics.gravity * flightTime;

        Projectile p = arrow
            ? Projectile.SpawnArrow(projectilePrefab, start, projectileScale, projectileColor, damage)
            : Projectile.Spawn(projectilePrefab, start, projectileScale, projectileColor, damage, true);
        p.Launch(velocity);

        Effects.PlayLaunch(start, arrow ? 0.6f : projectileScale);

        shotsFired++;
        if (shotsFired >= shotsBeforeLeave) Finished = true;
    }

  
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
