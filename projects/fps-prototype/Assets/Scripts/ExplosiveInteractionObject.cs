using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ExplosiveInteractionObject : DamageableObject
{
    [Header("Explosion")]
    [SerializeField]
    private float explosionRadius = 5;
    [SerializeField]
    private int explosionDamage = 50;
    [SerializeField]
    private float explosionForce = 700;
    [SerializeField]
    private float upwardsModifier = 1;
    [SerializeField]
    private LayerMask affectLayers = ~0;
    [SerializeField]
    private QueryTriggerInteraction triggerInteraction = QueryTriggerInteraction.Ignore;
    [SerializeField]
    private int maxOverlapTargets = 32;

    [Header("Optional Effects")]
    [SerializeField]
    private ParticleSystem explosionEffect;
    [SerializeField]
    private ParticleSystem smokeEffect;
    [SerializeField]
    private AudioSource explosionAudio;
    [SerializeField]
    private bool createDefaultParticleWhenMissing = true;
    [SerializeField]
    private bool hideMeshOnExplosion = true;
    [SerializeField]
    private bool disableColliderOnExplosion = true;
    [SerializeField]
    private bool logOnExplosion = true;

    private Collider[] overlapBuffer;
    private bool hasExploded;

    protected override void OnEnable()
    {
        base.OnEnable();

        hasExploded = false;
        EnsureOverlapBuffer();
        EnsureDefaultParticle();
        SetMeshRenderersEnabled(true);
        SetCollidersEnabled(true);

        if(explosionEffect != null)
        {
            explosionEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        if(smokeEffect != null)
        {
            smokeEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    protected override void OnDestroyed()
    {
        if(hasExploded) return;

        hasExploded = true;

        if(logOnExplosion)
        {
            Debug.Log($"{name} exploded", this);
        }

        ApplyExplosionDamageAndForce();
        PlayOptionalEffects();

        if(hideMeshOnExplosion)
        {
            SetMeshRenderersEnabled(false);
        }

        if(disableColliderOnExplosion)
        {
            SetCollidersEnabled(false);
        }

        StartCoroutine(DeactivateAfterEffects());
    }

    private void ApplyExplosionDamageAndForce()
    {
        EnsureOverlapBuffer();

        int count = Physics.OverlapSphereNonAlloc(transform.position, explosionRadius, overlapBuffer, affectLayers, triggerInteraction);
        HashSet<IDamageable> damagedTargets = new HashSet<IDamageable>();

        for(int i=0;i<count;i++)
        {
            Collider targetCollider = overlapBuffer[i];
            if(targetCollider == null) continue;
            if(targetCollider.transform == transform || targetCollider.transform.IsChildOf(transform)) continue;

            Rigidbody targetRigidbody = targetCollider.attachedRigidbody;
            if(targetRigidbody != null)
            {
                targetRigidbody.AddExplosionForce(explosionForce, transform.position, explosionRadius, upwardsModifier, ForceMode.Impulse);
            }

            IDamageable damageable = FindDamageableTarget(targetCollider);
            if(damageable == null || damagedTargets.Contains(damageable)) continue;

            damagedTargets.Add(damageable);
            damageable.TakeDamage(explosionDamage);
        }
    }

    private IDamageable FindDamageableTarget(Collider targetCollider)
    {
        MonoBehaviour[] behaviours = targetCollider.GetComponentsInParent<MonoBehaviour>();
        for(int i=0;i<behaviours.Length;i++)
        {
            if(behaviours[i] is IDamageable damageable)
            {
                return damageable;
            }
        }

        return null;
    }

    private void PlayOptionalEffects()
    {
        EnsureDefaultParticle();

        if(explosionEffect != null)
        {
            explosionEffect.transform.position = transform.position;
            explosionEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            explosionEffect.Play(true);
        }

        if(smokeEffect != null)
        {
            smokeEffect.transform.position = transform.position;
            smokeEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            smokeEffect.Play(true);
        }

        if(explosionAudio != null)
        {
            explosionAudio.Play();
        }
    }

    private void EnsureDefaultParticle()
    {
        if(explosionEffect != null || createDefaultParticleWhenMissing == false) return;

        GameObject fireObject = new GameObject("DefaultExplosionFireParticle");
        fireObject.transform.SetParent(transform, false);
        fireObject.transform.localPosition = Vector3.zero;

        GameObject smokeObject = new GameObject("DefaultExplosionSmokeParticle");
        smokeObject.transform.SetParent(transform, false);
        smokeObject.transform.localPosition = Vector3.zero;

        explosionEffect = fireObject.AddComponent<ParticleSystem>();
        smokeEffect = smokeObject.AddComponent<ParticleSystem>();

        ConfigureDefaultFireParticle(explosionEffect);
        ConfigureDefaultSmokeParticle(smokeEffect);
    }

    private void ConfigureDefaultFireParticle(ParticleSystem particle)
    {
        particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particle.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.22f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(5.5f, 11.0f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.9f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0, 360 * Mathf.Deg2Rad);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.08f, 0.02f), new Color(1.0f, 0.45f, 0.04f));
        main.gravityModifier = -0.05f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 90;

        ParticleSystem.EmissionModule emission = particle.emission;
        emission.enabled = true;
        emission.rateOverTime = 0;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0, 80)
        });

        ParticleSystem.ShapeModule shape = particle.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.25f;

        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particle.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1.0f, 0.04f, 0.0f), 0.0f),
                new GradientColorKey(new Color(1.0f, 0.28f, 0.02f), 0.35f),
                new GradientColorKey(new Color(0.45f, 0.05f, 0.02f), 1.0f)
            },
            new[]
            {
                new GradientAlphaKey(1.0f, 0.0f),
                new GradientAlphaKey(0.9f, 0.25f),
                new GradientAlphaKey(0.0f, 1.0f)
            });
        colorOverLifetime.color = gradient;

        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particle.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve(
            new Keyframe(0, 0.35f),
            new Keyframe(0.2f, 1.3f),
            new Keyframe(1, 0.05f));
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1, sizeCurve);

        ParticleSystemRenderer particleRenderer = particle.GetComponent<ParticleSystemRenderer>();
        particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        particleRenderer.sortingOrder = 10;
        particleRenderer.material = CreateParticleMaterial(new Color(1.0f, 0.12f, 0.02f, 1.0f), "RuntimeExplosionFireMaterial");
    }

    private void ConfigureDefaultSmokeParticle(ParticleSystem particle)
    {
        particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particle.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.45f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.25f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.0f, 3.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 2.4f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0, 360 * Mathf.Deg2Rad);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.35f, 0.35f, 0.35f), new Color(0.12f, 0.12f, 0.12f));
        main.gravityModifier = -0.15f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 80;

        ParticleSystem.EmissionModule emission = particle.emission;
        emission.enabled = true;
        emission.rateOverTime = 0;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0, 45)
        });

        ParticleSystem.ShapeModule shape = particle.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.55f;

        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particle.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.45f, 0.45f, 0.45f), 0.0f),
                new GradientColorKey(new Color(0.24f, 0.24f, 0.24f), 0.55f),
                new GradientColorKey(new Color(0.08f, 0.08f, 0.08f), 1.0f)
            },
            new[]
            {
                new GradientAlphaKey(0.7f, 0.0f),
                new GradientAlphaKey(0.45f, 0.4f),
                new GradientAlphaKey(0.0f, 1.0f)
            });
        colorOverLifetime.color = gradient;

        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particle.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve(
            new Keyframe(0, 0.4f),
            new Keyframe(0.45f, 1.2f),
            new Keyframe(1, 1.9f));
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1, sizeCurve);

        ParticleSystemRenderer particleRenderer = particle.GetComponent<ParticleSystemRenderer>();
        particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        particleRenderer.sortingOrder = 8;
        particleRenderer.material = CreateParticleMaterial(new Color(0.25f, 0.25f, 0.25f, 0.85f), "RuntimeExplosionSmokeMaterial");
    }

    private Material CreateParticleMaterial(Color color, string materialName)
    {
        Shader shader = Shader.Find("Particles/Standard Unlit");
        if(shader == null) shader = Shader.Find("Particles/Alpha Blended");
        if(shader == null) shader = Shader.Find("Sprites/Default");
        if(shader == null) shader = Shader.Find("Unlit/Transparent");

        Material material = new Material(shader);
        material.name = materialName;

        if(material.HasProperty("_Color"))
        {
            material.SetColor("_Color", color);
        }

        if(material.HasProperty("_TintColor"))
        {
            material.SetColor("_TintColor", color);
        }

        if(material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", color);
        }

        return material;
    }

    private IEnumerator DeactivateAfterEffects()
    {
        float waitTime = 0.05f;

        if(explosionEffect != null)
        {
            ParticleSystem.MainModule main = explosionEffect.main;
            waitTime = Mathf.Max(waitTime, main.duration + main.startLifetime.constantMax);
        }

        if(smokeEffect != null)
        {
            ParticleSystem.MainModule main = smokeEffect.main;
            waitTime = Mathf.Max(waitTime, main.duration + main.startLifetime.constantMax);
        }

        if(explosionAudio != null && explosionAudio.clip != null)
        {
            waitTime = Mathf.Max(waitTime, explosionAudio.clip.length);
        }

        yield return new WaitForSeconds(waitTime);

        gameObject.SetActive(false);
    }

    private void EnsureOverlapBuffer()
    {
        maxOverlapTargets = Mathf.Max(1, maxOverlapTargets);

        if(overlapBuffer == null || overlapBuffer.Length != maxOverlapTargets)
        {
            overlapBuffer = new Collider[maxOverlapTargets];
        }
    }

    private void SetMeshRenderersEnabled(bool isEnabled)
    {
        MeshRenderer[] meshRenderers = GetComponentsInChildren<MeshRenderer>();
        for(int i=0;i<meshRenderers.Length;i++)
        {
            meshRenderers[i].enabled = isEnabled;
        }
    }

    private void SetCollidersEnabled(bool isEnabled)
    {
        Collider[] colliders = GetComponentsInChildren<Collider>();
        for(int i=0;i<colliders.Length;i++)
        {
            colliders[i].enabled = isEnabled;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1, 0.35f, 0, 0.35f);
        Gizmos.DrawSphere(transform.position, explosionRadius);

        Gizmos.color = new Color(1, 0.35f, 0, 1);
        Gizmos.DrawWireSphere(transform.position, explosionRadius);
    }

    protected override void OnValidate()
    {
        base.OnValidate();

        explosionRadius = Mathf.Max(0.1f, explosionRadius);
        explosionDamage = Mathf.Max(0, explosionDamage);
        explosionForce = Mathf.Max(0, explosionForce);
        upwardsModifier = Mathf.Max(0, upwardsModifier);
        maxOverlapTargets = Mathf.Max(1, maxOverlapTargets);
    }
}
