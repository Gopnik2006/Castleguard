using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

/// Efekty cząsteczkowe, dźwięki 3D i wibracje kontrolerów.
/// Tworzy się sam (GameManager). Wszystkie efekty i dźwięki są generowane w kodzie,
/// więc nie trzeba żadnych assetów. Własne dźwięki i materiał można podpiąć w Inspectorze.
public class Effects : MonoBehaviour
{
    public static Effects Instance { get; private set; }

    [Header("Opcjonalne zasoby (puste = generowane w kodzie)")]
    public Material particleMaterial;
    public AudioClip blockClip;
    public AudioClip castleHitClip;
    public AudioClip groundHitClip;
    public AudioClip launchClip;
    public AudioClip waveClip;
    public AudioClip winClip;
    public AudioClip loseClip;
    public AudioClip healClip;
    public AudioClip abilityClip;
    public AudioClip denyClip;

    [Header("Ustawienia")]
    [Range(0f, 1f)] public float volume = 0.8f;
    public float minAudioDistance = 40f;     // od tej odległości dźwięk zaczyna cichnąć (świat giganta jest duży)
    public float maxAudioDistance = 1500f;
    public float effectScale = 1f;
    public bool rumbleOnCastleHit = true;

    const int SampleRate = 22050;

    Material runtimeMaterial;
    AudioSource uiSource;
    HapticImpulsePlayer[] players;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        uiSource = gameObject.AddComponent<AudioSource>();
        uiSource.spatialBlend = 0f;
        uiSource.playOnAwake = false;

        if (blockClip == null) blockClip = MakeClang();
        if (castleHitClip == null) castleHitClip = MakeBoom("castleHit", 1.0f, 110f, 35f, 0.5f, 3.5f);
        if (groundHitClip == null) groundHitClip = MakeBoom("groundHit", 0.6f, 80f, 40f, 0.3f, 6f);
        if (launchClip == null) launchClip = MakeWhoosh();
        if (waveClip == null) waveClip = MakeHorn();
        if (winClip == null) winClip = MakeWin();
        if (loseClip == null) loseClip = MakeLose();
        if (healClip == null) healClip = MakeChime();
        if (abilityClip == null) abilityClip = MakePowerUp();
        if (denyClip == null) denyClip = MakeDeny();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ------------------------------------------------------------ API (bezpieczne, gdy brak Effects)

    public static void PlayBlock(Vector3 pos, float size)
    {
        if (Instance == null) return;
        Instance.Burst(pos, new Color(1f, 0.9f, 0.5f, 1f), size, 28);
        Instance.Sfx(Instance.blockClip, pos, 1f);
    }

    public static void PlayCastleHit(Vector3 pos, float size)
    {
        if (Instance == null) return;
        Instance.Burst(pos, new Color(0.95f, 0.5f, 0.2f, 1f), size * 1.3f, 40);
        Instance.Burst(pos, new Color(0.45f, 0.42f, 0.4f, 0.9f), size * 1.6f, 20);
        Instance.Sfx(Instance.castleHitClip, pos, 1f);
        if (Instance.rumbleOnCastleHit) Instance.RumbleAll(0.4f, 0.25f);
    }

    public static void PlayGroundHit(Vector3 pos, float size)
    {
        if (Instance == null) return;
        Instance.Burst(pos, new Color(0.45f, 0.33f, 0.2f, 0.9f), size, 16);
        Instance.Sfx(Instance.groundHitClip, pos, 0.6f);
    }

    public static void PlayLaunch(Vector3 pos, float size)
    {
        if (Instance == null) return;
        Instance.Burst(pos, new Color(0.85f, 0.85f, 0.85f, 0.7f), Mathf.Max(0.5f, size) * 0.8f, 10);
        Instance.Sfx(Instance.launchClip, pos, 0.5f);
    }

    public static void PlayWave() { if (Instance != null) Instance.Sfx2D(Instance.waveClip); }
    public static void PlayWin() { if (Instance != null) Instance.Sfx2D(Instance.winClip); }
    public static void PlayLose() { if (Instance != null) Instance.Sfx2D(Instance.loseClip); }

    // --- zdolności (AbilityManager)

    /// Dźwięk użycia zdolności.
    public static void PlayAbilityUse() { if (Instance != null) Instance.Sfx2D(Instance.abilityClip); }

    /// Dźwięk "jeszcze nie gotowe".
    public static void PlayDeny() { if (Instance != null) Instance.Sfx2D(Instance.denyClip); }

    /// Zielone iskry i dzwonek przy leczeniu zamku.
    public static void PlayHeal(Vector3 pos, float size)
    {
        if (Instance == null) return;
        Instance.Burst(pos, new Color(0.35f, 1f, 0.5f, 1f), size, 60);
        Instance.Burst(pos, new Color(0.8f, 1f, 0.85f, 0.8f), size * 0.6f, 25);
        Instance.Sfx2D(Instance.healClip);
    }

    /// Wybuch zniszczonego wroga (bez wibracji kontrolerów).
    public static void PlayEnemyDestroyed(Vector3 pos, float size)
    {
        if (Instance == null) return;
        Instance.Burst(pos, new Color(0.95f, 0.5f, 0.2f, 1f), size * 2f, 35);
        Instance.Burst(pos, new Color(0.4f, 0.38f, 0.36f, 0.9f), size * 2.4f, 18);
        Instance.Sfx(Instance.castleHitClip, pos, 0.7f);
    }

    /// Smuga ognia za obiektem (np. meteorytem).
    public static void AttachTrail(GameObject target, Color color, float size)
    {
        if (Instance == null || target == null) return;
        Instance.CreateTrail(target.transform, color, size);
    }

    // ------------------------------------------------------------ cząsteczki

    Material GetMaterial()
    {
        if (particleMaterial != null) return particleMaterial;
        if (runtimeMaterial == null)
        {
            var shader = Shader.Find("Sprites/Default");
            runtimeMaterial = new Material(shader);
            runtimeMaterial.mainTexture = MakeSoftCircle();
        }
        return runtimeMaterial;
    }

    static Texture2D MakeSoftCircle()
    {
        const int n = 32;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f;
                float dy = (y + 0.5f) / n * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    static Gradient FadeOut()
    {
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        return g;
    }

    void Burst(Vector3 pos, Color color, float size, int count)
    {
        size *= effectScale;

        var go = new GameObject("FX Burst");
        go.transform.position = pos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.5f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 1.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(size * 1.5f, size * 4f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.15f, size * 0.45f);
        main.startColor = color;
        main.gravityModifier = 0.6f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = size * 0.2f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(FadeOut());

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.material = GetMaterial();

        ps.Play();
    }

    void CreateTrail(Transform parent, Color color, float size)
    {
        size *= effectScale;

        var go = new GameObject("FX Trail");
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.4f, size * 0.9f);
        main.startColor = color;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Local;

        var emission = ps.emission;
        emission.rateOverTime = 40f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = size * 0.25f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(FadeOut());

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.1f));

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.material = GetMaterial();

        ps.Play();
    }

    // ------------------------------------------------------------ dźwięk

    void Sfx(AudioClip clip, Vector3 pos, float vol)
    {
        if (clip == null) return;
        var go = new GameObject("SFX");
        go.transform.position = pos;
        var s = go.AddComponent<AudioSource>();
        s.clip = clip;
        s.spatialBlend = 1f;
        s.minDistance = minAudioDistance;
        s.maxDistance = maxAudioDistance;
        s.rolloffMode = AudioRolloffMode.Logarithmic;
        s.volume = volume * vol;
        s.pitch = Random.Range(0.9f, 1.1f);
        s.Play();
        Destroy(go, clip.length / s.pitch + 0.2f);
    }

    void Sfx2D(AudioClip clip)
    {
        if (clip != null && uiSource != null) uiSource.PlayOneShot(clip, volume);
    }

    // ------------------------------------------------------------ wibracje

    void RumbleAll(float amplitude, float duration)
    {
        if (players == null || players.Length == 0)
            players = FindObjectsByType<HapticImpulsePlayer>(FindObjectsSortMode.None);

        foreach (var p in players)
            if (p != null) p.SendHapticImpulse(amplitude, duration);
    }

    // ------------------------------------------------------------ generowanie dźwięków

    static AudioClip Make(string name, float duration, System.Func<float, float> gen)
    {
        int n = Mathf.CeilToInt(SampleRate * duration);
        var data = new float[n];
        for (int i = 0; i < n; i++)
            data[i] = Mathf.Clamp(gen(i / (float)SampleRate), -1f, 1f) * 0.8f;
        var clip = AudioClip.Create(name, n, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip MakeChime()
    {
        float[] notes = { 659f, 784f, 988f, 1319f };
        const float step = 0.09f;
        return Make("chime", 0.9f, t =>
        {
            int k = Mathf.Min(notes.Length - 1, (int)(t / step));
            float tt = t - k * step;
            float decay = k == notes.Length - 1 ? 4f : 9f;
            return Mathf.Sin(Mathf.PI * 2f * notes[k] * t) * Mathf.Exp(-tt * decay) * 0.8f;
        });
    }

    static AudioClip MakePowerUp()
    {
        float phase = 0f;
        const float dur = 0.45f;
        return Make("powerUp", dur, t =>
        {
            float f = Mathf.Lerp(180f, 720f, t / dur);
            phase += Mathf.PI * 2f * f / SampleRate;
            float env = Mathf.Clamp01(t / 0.03f) * Mathf.Exp(-Mathf.Max(0f, t - 0.25f) * 10f);
            return (Mathf.Sin(phase) * 0.7f + Mathf.Sin(phase * 2f) * 0.25f) * env;
        });
    }

    static AudioClip MakeDeny()
    {
        float phase = 0f;
        return Make("deny", 0.18f, t =>
        {
            phase += Mathf.PI * 2f * 140f / SampleRate;
            float sq = Mathf.Sin(phase) >= 0f ? 0.5f : -0.5f;
            return sq * Mathf.Exp(-t * 14f);
        });
    }

    static AudioClip MakeClang()
    {
        const float tau = Mathf.PI * 2f;
        return Make("clang", 0.7f, t =>
        {
            float tone = 0.5f * Mathf.Sin(tau * 420f * t) + 0.3f * Mathf.Sin(tau * 903f * t) + 0.2f * Mathf.Sin(tau * 1470f * t);
            float click = t < 0.02f ? (Random.value * 2f - 1f) * 0.5f : 0f;
            return Mathf.Exp(-t * 9f) * tone + click;
        });
    }

    static AudioClip MakeBoom(string name, float duration, float f0, float f1, float noise, float decay)
    {
        float phase = 0f, lp = 0f;
        return Make(name, duration, t =>
        {
            float f = Mathf.Lerp(f0, f1, t / duration);
            phase += Mathf.PI * 2f * f / SampleRate;
            lp += 0.15f * ((Random.value * 2f - 1f) - lp);
            return Mathf.Exp(-t * decay) * (Mathf.Sin(phase) * 0.9f + lp * noise * 3f);
        });
    }

    static AudioClip MakeWhoosh()
    {
        float lp = 0f;
        const float dur = 0.5f;
        return Make("whoosh", dur, t =>
        {
            lp += 0.25f * ((Random.value * 2f - 1f) - lp);
            return lp * Mathf.Sin(Mathf.PI * t / dur) * 1.6f;
        });
    }

    static AudioClip MakeHorn()
    {
        const float tau = Mathf.PI * 2f;
        return Make("wave", 1.0f, t =>
        {
            float env = Mathf.Clamp01(t / 0.05f) * Mathf.Exp(-t * 2.5f);
            return env * (0.5f * Mathf.Sin(tau * 220f * t) + 0.35f * Mathf.Sin(tau * 330f * t) + 0.15f * Mathf.Sin(tau * 440f * t));
        });
    }

    static AudioClip MakeWin()
    {
        float[] notes = { 392f, 494f, 587f, 784f };
        const float step = 0.18f;
        return Make("win", 1.3f, t =>
        {
            int k = Mathf.Min(notes.Length - 1, (int)(t / step));
            float tt = t - k * step;
            float decay = k == notes.Length - 1 ? 2.5f : 7f;
            return Mathf.Sin(Mathf.PI * 2f * notes[k] * t) * Mathf.Exp(-tt * decay);
        });
    }

    static AudioClip MakeLose()
    {
        float phase = 0f;
        const float dur = 1.4f;
        return Make("lose", dur, t =>
        {
            float f = Mathf.Lerp(330f, 80f, t / dur);
            phase += Mathf.PI * 2f * f / SampleRate;
            return Mathf.Sin(phase) * Mathf.Exp(-t * 1.2f);
        });
    }
}
