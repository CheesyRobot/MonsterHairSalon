using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Particle based shower water.
public class ShowerWater : MonoBehaviour
{
    [Header("Switch")]

    [SerializeField] private XRBaseInteractable shower;
    [SerializeField] private GameObject[] alsoSwitch;

    [Header("Water")]
    [SerializeField] private ParticleSystem stream;
    [SerializeField] private ParticleSystem splash;
    [SerializeField] private LayerMask collideWith = ~0;

    [Header("Wet Hair")]
    [SerializeField] private bool wetHair = true;
    [SerializeField] private LayerMask hairLayers = ~0;
    [SerializeField] private float wetRadius = 0.05f;
    [SerializeField] private int knotRadius = 3;
    [SerializeField] private float wetSpeed = 0.5f;
    [SerializeField] private int sampleStride = 4;



    private ParticleSystem.Particle[] particles;
    private readonly Collider[] wetHits = new Collider[64];
    private bool flowing;
    private AudioSource audioSource;



    void Awake()
    {
        if (stream == null) stream = GetComponent<ParticleSystem>();
        if (stream == null)
        {
            Debug.LogError("[ShowerWater] No particle system found on this object.", this);
            enabled = false;
            return;
        }

        // Applied from the field so changing the mask in the Inspector always counts
        var collision = stream.collision;
        collision.collidesWith = collideWith;

        particles = new ParticleSystem.Particle[stream.main.maxParticles];
        audioSource = GetComponent<AudioSource>();
        if (audioSource != null)
        {
            audioSource.playOnAwake = false;
            audioSource.Stop();
        }

        if (shower == null) shower = GetComponentInParent<XRBaseInteractable>();
        if (shower != null)
        {
            shower.selectEntered.AddListener(OnGrabbed);
            shower.selectExited.AddListener(OnReleased);
            SetFlowing(shower.isSelected);
        }
        else
        {
            Debug.LogWarning("[ShowerWater] No grab interactable found, the water stays on. Assign the shower in the Shower field.", this);
            SetFlowing(true);
        }
    }

    void Start()
    {
        if (audioSource != null && !flowing) audioSource.Stop();
    }

    void OnDestroy()
    {
        if (shower != null)
        {
            shower.selectEntered.RemoveListener(OnGrabbed);
            shower.selectExited.RemoveListener(OnReleased);
        }
    }

    void OnGrabbed(SelectEnterEventArgs args) { SetFlowing(true); }

    void OnReleased(SelectExitEventArgs args) { SetFlowing(shower.isSelected); }

    private void SetFlowing(bool on)
    {
        bool wasFlowing = flowing;
        flowing = on;

        foreach (var go in alsoSwitch) if (go != null) go.SetActive(on);

        // Stop only stops new drops, the ones already in the air finish falling
        if (on) stream.Play(false);
        else stream.Stop(false, ParticleSystemStopBehavior.StopEmitting);

        if (on && !wasFlowing) EnableSound();
        else if (!on && wasFlowing) DisableSound();
    }

    // LateUpdate so it runs after the shower was moved
    void LateUpdate()
    {
        if (flowing && wetHair) WetHair();
    }

    // Every hair knot a drop flies through (or lands next to) gets a bit wetter, the hair script decides how wet it can get
    private void WetHair()
    {
        int count = stream.GetParticles(particles);
        if (count == 0) return;

        bool local = stream.main.simulationSpace == ParticleSystemSimulationSpace.Local;
        float amount = wetSpeed * Time.deltaTime;
        int stride = Mathf.Max(1, sampleStride);

        for (int i = 0; i < count; i += stride)
        {
            Vector3 position = particles[i].position;
            if (local) position = transform.TransformPoint(position);

            int hitCount = Physics.OverlapSphereNonAlloc(position, wetRadius, wetHits, hairLayers, QueryTriggerInteraction.Collide);
            for (int j = 0; j < hitCount; j++)
            {
                if (!wetHits[j].TryGetComponent(out HairKnotConnector knot) || knot.Strand == null) continue;
                knot.Strand.WetAtKnot(knot.KnotIndex, knotRadius, amount);
            }
        }
    }

    public void EnableSound()
    {
        if (audioSource != null && audioSource.generator != null)
        {
            audioSource.pitch = Random.Range(0.75f, 1.25f);
            audioSource.Play();
        }
    }

    public void DisableSound()
    {
        if (audioSource != null && audioSource.generator != null)
        {
            audioSource.Stop();
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawRay(transform.position, transform.forward * 0.3f);
    }

#if UNITY_EDITOR
    // Runs when the script is added, builds the water and the splash with sensible values
    void Reset()
    {
        BuildDefaults();
    }

    [ContextMenu("Build default water and splash")]
    private void BuildDefaults()
    {
        stream = GetComponent<ParticleSystem>();
        if (stream == null) stream = gameObject.AddComponent<ParticleSystem>();

        if (splash == null)
        {
            var child = new GameObject("Splash");
            child.transform.SetParent(transform, false);
            splash = child.AddComponent<ParticleSystem>();
        }

        ConfigureStream(stream);
        ConfigureSplash(splash);

        var subEmitters = stream.subEmitters;
        subEmitters.enabled = true;
        if (subEmitters.subEmittersCount == 0)
        {
            subEmitters.AddSubEmitter(splash, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing);
        }
    }

    private void ConfigureStream(ParticleSystem ps)
    {
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = 1f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 3.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.015f);
        main.startColor = new Color(0.65f, 0.85f, 1f, 0.7f);
        main.gravityModifier = 0.35f;
        main.maxParticles = 600;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 200f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 3f;
        shape.radius = 0.03f;

        // The important part from the tutorial: the drops collide with the world
        var collision = ps.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.mode = ParticleSystemCollisionMode.Collision3D;
        collision.collidesWith = collideWith;
        collision.bounce = 0f;
        collision.dampen = 0f;
        collision.lifetimeLoss = 1f; // a drop dies when it hits something, that also fires the splash sub-emitter

        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.lengthScale = 2f;
        r.velocityScale = 0.04f;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.sharedMaterial = UnityEditor.AssetDatabase.GetBuiltinExtraResource<Material>("Default-ParticleSystem.mat");
    }

    private void ConfigureSplash(ParticleSystem ps)
    {
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.5f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.01f, 0.02f);
        main.startColor = new Color(0.8f, 0.92f, 1f, 0.8f);
        main.gravityModifier = 1f;
        main.maxParticles = 300;

        // A sub-emitter spawns its bursts every time the parent drop collides
        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)2, (short)4) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.005f;

        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.sharedMaterial = UnityEditor.AssetDatabase.GetBuiltinExtraResource<Material>("Default-ParticleSystem.mat");
    }
#endif
}
