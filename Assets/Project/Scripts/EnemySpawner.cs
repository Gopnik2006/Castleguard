using System.Collections.Generic;
using UnityEngine;

/// Ustawia na terenie katapulty/armaty i łuczników (liczby z GameManager: start z menu + przyrost za fale)
/// w kole o wybranym środku i promieniu. Gdy wróg odda swoje strzały, znika i pojawia się nowy.
/// Powieś na pustym obiekcie "Spawner". Środek koła = Spawn Area (puste = ten obiekt).
public class EnemySpawner : MonoBehaviour
{
    public CastleHealth castle;
    public GameObject catapultPrefab;   // opcjonalnie: prefab z komponentem EnemyLauncher
    public GameObject cannonPrefab;     // opcjonalnie
    public GameObject archerPrefab;     // opcjonalnie

    [Header("Obszar spawnu")]
    public Transform spawnArea;         // środek koła; puste = ten obiekt
    public float spawnRadius = 60f;
    public float innerRadius = 0f;      // martwa strefa w środku (0 = cały krąg)
    public float minSpacing = 15f;      // minimalna odległość między wrogami

    [Header("Cykl życia wroga")]
    public int shotsPerEnemy = 5;       // katapulty i armaty
    public int shotsPerArcher = 8;
    public float leaveDelay = 1.5f;

    [Header("Wielkość zastępczych modeli (gdy brak prefabów)")]
    public float placeholderScale = 4f;

    readonly List<EnemyLauncher> heavy = new List<EnemyLauncher>();
    readonly List<EnemyLauncher> archers = new List<EnemyLauncher>();
    int heavyTotal;
    float spawnResumeTime;              // do tego czasu nie pojawiają się nowi wrogowie (po zdolności "zniszcz wszystkich")

    Vector3 Center { get { return spawnArea != null ? spawnArea.position : transform.position; } }

    void Start()
    {
        if (castle == null) castle = FindFirstObjectByType<CastleHealth>();
    }

    void Update()
    {
        var gm = GameManager.Instance;
        if (gm == null || castle == null) return;

        Cleanup(heavy);
        Cleanup(archers);

        if (Time.time < spawnResumeTime) return;   // chwila spokoju po zniszczeniu wszystkich wrogów

        bool ready = gm.State == GameState.Ready;
        Maintain(heavy, ready ? 0 : gm.CurrentEnemies, SpawnHeavy);
        Maintain(archers, ready ? 0 : gm.CurrentArchers, SpawnArcher);
    }

    /// Niszczy wszystkich wrogów na scenie (katapulty, armaty, łuczników) i wstrzymuje pojawianie się nowych
    /// na 'respawnDelay' sekund. Zwraca liczbę zniszczonych wrogów. Pociski, które już lecą, nie są usuwane.
    public int DestroyAllEnemies(float respawnDelay)
    {
        int count = 0;

        foreach (var launcher in FindObjectsByType<EnemyLauncher>(FindObjectsSortMode.None))
        {
            if (launcher == null) continue;

            Effects.PlayEnemyDestroyed(launcher.transform.position + Vector3.up * placeholderScale, placeholderScale);
            Destroy(launcher.transform.root.gameObject);
            count++;
        }

        heavy.Clear();
        archers.Clear();
        spawnResumeTime = Time.time + Mathf.Max(0f, respawnDelay);
        return count;
    }

    // usuń wrogów, którzy skończyli strzelać (model znika po chwili)
    void Cleanup(List<EnemyLauncher> list)
    {
        for (int i = list.Count - 1; i >= 0; i--)
        {
            if (list[i] == null) { list.RemoveAt(i); continue; }
            if (list[i].Finished)
            {
                Destroy(list[i].gameObject, leaveDelay);
                list.RemoveAt(i);
            }
        }
    }

    void Maintain(List<EnemyLauncher> list, int want, System.Action spawn)
    {
        while (list.Count < want) spawn();
        while (list.Count > want)
        {
            var last = list[list.Count - 1];
            list.RemoveAt(list.Count - 1);
            if (last != null) Destroy(last.gameObject);
        }
    }

    Vector3 PickPosition()
    {
        Vector3 c = Center;
        Vector3 best = c;

        for (int attempt = 0; attempt < 12; attempt++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float r = Mathf.Sqrt(Random.Range(innerRadius * innerRadius, spawnRadius * spawnRadius));
            Vector3 p = c + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * r;

            Vector3 top = new Vector3(p.x, c.y + 1000f, p.z);
            if (Physics.Raycast(top, Vector3.down, out RaycastHit hit, 3000f, ~0, QueryTriggerInteraction.Ignore))
                p.y = hit.point.y;

            best = p;
            if (!TooClose(heavy, p) && !TooClose(archers, p)) return p;
        }
        return best;
    }

    bool TooClose(List<EnemyLauncher> list, Vector3 p)
    {
        foreach (var other in list)
        {
            if (other == null) continue;
            Vector3 d = other.transform.position - p;
            d.y = 0f;
            if (d.magnitude < minSpacing) return true;
        }
        return false;
    }

    Quaternion FaceCastle(Vector3 pos)
    {
        Vector3 flatDir = castle.Center - pos;
        flatDir.y = 0f;
        return flatDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(flatDir.normalized) : Quaternion.identity;
    }

    void SpawnHeavy()
    {
        bool cannon = heavyTotal % 2 == 1;
        heavyTotal++;

        Vector3 pos = PickPosition();
        Quaternion rot = FaceCastle(pos);

        GameObject prefab = cannon ? cannonPrefab : catapultPrefab;
        EnemyLauncher launcher;

        if (prefab != null)
        {
            var go = Instantiate(prefab, pos, rot);
            launcher = go.GetComponentInChildren<EnemyLauncher>();
            if (launcher == null)
            {
                launcher = go.AddComponent<EnemyLauncher>();
                ApplyHeavyDefaults(launcher, cannon);   // prefab bez własnego EnemyLauncher dostaje typowe wartości
            }
        }
        else
        {
            launcher = BuildHeavyPlaceholder(cannon, pos, rot);
        }

        launcher.target = castle;
        launcher.shotsBeforeLeave = shotsPerEnemy;
        heavy.Add(launcher);
    }

    void SpawnArcher()
    {
        Vector3 pos = PickPosition();
        Quaternion rot = FaceCastle(pos);

        EnemyLauncher launcher;
        if (archerPrefab != null)
        {
            var go = Instantiate(archerPrefab, pos, rot);
            launcher = go.GetComponentInChildren<EnemyLauncher>();
            if (launcher == null)
            {
                launcher = go.AddComponent<EnemyLauncher>();
                ApplyArcherDefaults(launcher);
            }
        }
        else
        {
            launcher = BuildArcherPlaceholder(pos, rot);
        }

        launcher.arrow = true;
        launcher.target = castle;
        launcher.shotsBeforeLeave = shotsPerArcher;
        archers.Add(launcher);
    }

    EnemyLauncher BuildHeavyPlaceholder(bool cannon, Vector3 pos, Quaternion rot)
    {
        float s = placeholderScale;
        var root = new GameObject(cannon ? "Cannon (placeholder)" : "Catapult (placeholder)");
        root.transform.SetPositionAndRotation(pos, rot);

        var baseObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(baseObj.GetComponent<Collider>());
        baseObj.transform.SetParent(root.transform, false);
        baseObj.transform.localScale = new Vector3(1.6f, 0.8f, 2.4f) * s;
        baseObj.transform.localPosition = Vector3.up * 0.4f * s;
        baseObj.GetComponent<Renderer>().material.color = new Color(0.35f, 0.22f, 0.1f);

        var arm = GameObject.CreatePrimitive(cannon ? PrimitiveType.Cylinder : PrimitiveType.Cube);
        Destroy(arm.GetComponent<Collider>());
        arm.transform.SetParent(root.transform, false);
        arm.transform.localPosition = new Vector3(0f, 1.2f * s, 0.2f * s);
        arm.transform.localRotation = Quaternion.Euler(cannon ? 60f : -50f, 0f, 0f);
        arm.transform.localScale = cannon ? new Vector3(0.7f, 1.2f, 0.7f) * s : new Vector3(0.3f, 0.3f, 2.2f) * s;
        arm.GetComponent<Renderer>().material.color = cannon ? new Color(0.15f, 0.15f, 0.17f) : new Color(0.5f, 0.32f, 0.15f);

        var muzzle = new GameObject("Muzzle").transform;
        muzzle.SetParent(root.transform, false);
        muzzle.localPosition = new Vector3(0f, 2.2f * s, 0.9f * s);

        var launcher = root.AddComponent<EnemyLauncher>();
        launcher.muzzle = muzzle;
        ApplyHeavyDefaults(launcher, cannon);
        return launcher;
    }

    // typowe wartości katapulty / armaty (używane dla modeli zastępczych i prefabów bez własnego EnemyLauncher)
    static void ApplyHeavyDefaults(EnemyLauncher launcher, bool cannon)
    {
        launcher.flightTime = cannon ? 2.2f : 3.8f;
        launcher.damage = cannon ? 4f : 7f;
        launcher.projectileScale = cannon ? 2.5f : 4f;
        launcher.projectileColor = cannon ? new Color(0.1f, 0.1f, 0.1f) : new Color(0.45f, 0.4f, 0.35f);
    }

    static void ApplyArcherDefaults(EnemyLauncher launcher)
    {
        launcher.arrow = true;
        launcher.flightTime = 1.4f;
        launcher.fireInterval = new Vector2(1.5f, 3.2f);
        launcher.aimSpread = 0.7f;
        launcher.damage = 2f;
        launcher.projectileScale = 5f;   // długość strzały
        launcher.projectileColor = new Color(0.55f, 0.4f, 0.2f);
    }

    EnemyLauncher BuildArcherPlaceholder(Vector3 pos, Quaternion rot)
    {
        float s = placeholderScale;
        var root = new GameObject("Archer (placeholder)");
        root.transform.SetPositionAndRotation(pos, rot);

        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        Destroy(body.GetComponent<Collider>());
        body.transform.SetParent(root.transform, false);
        body.transform.localScale = new Vector3(0.8f, 1.2f, 0.8f) * s;
        body.transform.localPosition = Vector3.up * 1.2f * s;
        body.GetComponent<Renderer>().material.color = new Color(0.2f, 0.45f, 0.2f);

        var bow = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(bow.GetComponent<Collider>());
        bow.transform.SetParent(root.transform, false);
        bow.transform.localScale = new Vector3(0.1f, 1.6f, 0.1f) * s;
        bow.transform.localPosition = new Vector3(0f, 1.4f * s, 0.6f * s);
        bow.GetComponent<Renderer>().material.color = new Color(0.45f, 0.3f, 0.15f);

        var muzzle = new GameObject("Muzzle").transform;
        muzzle.SetParent(root.transform, false);
        muzzle.localPosition = new Vector3(0f, 1.5f * s, 0.8f * s);

        var launcher = root.AddComponent<EnemyLauncher>();
        launcher.muzzle = muzzle;
        ApplyArcherDefaults(launcher);
        return launcher;
    }

    // koło spawnu widoczne na scenie (zaznacz obiekt Spawner)
    void OnDrawGizmosSelected()
    {
        Vector3 c = Center;
        DrawCircle(c, spawnRadius, new Color(1f, 0.3f, 0.1f));
        if (innerRadius > 0f) DrawCircle(c, innerRadius, new Color(1f, 0.8f, 0.1f));
    }

    static void DrawCircle(Vector3 center, float radius, Color color)
    {
        Gizmos.color = color;
        const int steps = 64;
        Vector3 prev = center + new Vector3(radius, 0f, 0f);
        for (int i = 1; i <= steps; i++)
        {
            float a = i / (float)steps * Mathf.PI * 2f;
            Vector3 next = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }
}
