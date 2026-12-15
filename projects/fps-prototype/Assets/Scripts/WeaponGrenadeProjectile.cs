using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class WeaponGrenadeProjectile : MonoBehaviour
{
    [Header("Throw")]
    [SerializeField]
    private float throwForce = 12f;
    [SerializeField]
    private float upwardForce = 2.5f;
    [SerializeField]
    private float torqueForce = 8f;
    [SerializeField]
    private float collisionIgnoreDuration = 0.35f;

    [Header("Explosion")]
    [SerializeField]
    private GameObject explosionPrefab;
    [SerializeField]
    private float explosionRadius = 6f;
    [SerializeField]
    private int explosionDamage = 100;
    [SerializeField]
    private int minimumExplosionDamage = 30;
    [SerializeField]
    [Range(0, 1)]
    private float selfDamageMultiplier = 0.35f;
    [SerializeField]
    private float explosionForce = 650f;
    [SerializeField]
    private float explosionUpwardModifier = 0.5f;
    [SerializeField]
    private LayerMask damageLayers = ~0;
    [SerializeField]
    private float explosionEffectDestroyDelay = 3f;

    private Rigidbody rigidbodyComponent;
    private GameObject owner;
    private bool hasExploded;

    private void Awake()
    {
        ResolveRigidbody();
    }

    public void Setup(Vector3 direction)
    {
        Setup(direction, null);
    }

    public void Setup(Vector3 direction, GameObject thrower)
    {
        Setup(direction, thrower, null);
    }

    public void Setup(Vector3 direction, GameObject thrower, GameObject explosionPrefabOverride)
    {
        ResolveRigidbody();

        owner = thrower;
        if(explosionPrefab == null && explosionPrefabOverride != null)
        {
            explosionPrefab = explosionPrefabOverride;
        }

        IgnoreOwnerCollision();

        Vector3 throwDirection = direction.sqrMagnitude > 0.001f
            ? direction.normalized
            : transform.forward;

        rigidbodyComponent.velocity = Vector3.zero;
        rigidbodyComponent.angularVelocity = Vector3.zero;
        rigidbodyComponent.AddForce(
            throwDirection * Mathf.Max(0, throwForce) + Vector3.up * upwardForce,
            ForceMode.Impulse);
        rigidbodyComponent.AddTorque(
            Random.insideUnitSphere * Mathf.Max(0, torqueForce),
            ForceMode.Impulse);
    }

    private void OnCollisionEnter(Collision collision)
    {
        Explode();
    }

    private void Explode()
    {
        if(hasExploded) return;

        hasExploded = true;
        Vector3 explosionPosition = transform.position;

        SpawnExplosionEffect(explosionPosition);
        DamageTargets(explosionPosition);
        AddExplosionForce(explosionPosition);

        Destroy(gameObject);
    }

    private void SpawnExplosionEffect(Vector3 position)
    {
        if(explosionPrefab == null)
        {
            SpawnFallbackExplosionEffect(position);
            return;
        }

        GameObject effect = Instantiate(explosionPrefab, position, Quaternion.identity);
        Destroy(effect, Mathf.Max(0.1f, explosionEffectDestroyDelay));
    }

    private void SpawnFallbackExplosionEffect(Vector3 position)
    {
        GameObject effect = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        effect.name = "FallbackExplosionEffect";
        effect.transform.position = position;
        effect.transform.localScale = Vector3.one * Mathf.Max(0.1f, explosionRadius * 0.35f);

        Collider effectCollider = effect.GetComponent<Collider>();
        if(effectCollider != null)
        {
            Destroy(effectCollider);
        }

        Renderer renderer = effect.GetComponent<Renderer>();
        if(renderer != null)
        {
            renderer.material.color = new Color(1, 0.45f, 0, 0.75f);
        }

        Destroy(effect, 0.25f);
    }

    private void DamageTargets(Vector3 explosionPosition)
    {
        Collider[] colliders = Physics.OverlapSphere(
            explosionPosition,
            Mathf.Max(0.01f, explosionRadius),
            damageLayers,
            QueryTriggerInteraction.Collide);
        Dictionary<IDamageable, float> closestDistances = new Dictionary<IDamageable, float>();
        Dictionary<IDamageable, PlayerHealth> playerTargets = new Dictionary<IDamageable, PlayerHealth>();

        for(int i = 0; i < colliders.Length; i++)
        {
            Collider targetCollider = colliders[i];
            if(targetCollider == null) continue;

            IDamageable damageable = targetCollider.GetComponentInParent<IDamageable>();
            if(damageable == null) continue;

            Vector3 closestPoint = targetCollider.ClosestPoint(explosionPosition);
            float distance = Vector3.Distance(explosionPosition, closestPoint);
            if(closestDistances.TryGetValue(damageable, out float previousDistance)
                && previousDistance <= distance)
            {
                continue;
            }

            closestDistances[damageable] = distance;

            PlayerHealth playerHealth = targetCollider.GetComponentInParent<PlayerHealth>();
            if(playerHealth != null)
            {
                playerTargets[damageable] = playerHealth;
            }
        }

        foreach(KeyValuePair<IDamageable, float> target in closestDistances)
        {
            int damage = CalculateDamageByDistance(target.Value);
            if(playerTargets.ContainsKey(target.Key))
            {
                damage = Mathf.RoundToInt(damage * selfDamageMultiplier);
            }

            if(damage > 0)
            {
                target.Key.TakeDamage(damage);
            }
        }
    }

    private int CalculateDamageByDistance(float distance)
    {
        float radius = Mathf.Max(0.01f, explosionRadius);
        float distancePercent = Mathf.Clamp01(distance / radius);
        int maxDamage = Mathf.Max(0, explosionDamage);
        int minDamage = Mathf.Clamp(minimumExplosionDamage, 0, maxDamage);

        return Mathf.RoundToInt(Mathf.Lerp(maxDamage, minDamage, distancePercent));
    }

    private void AddExplosionForce(Vector3 explosionPosition)
    {
        Collider[] colliders = Physics.OverlapSphere(
            explosionPosition,
            Mathf.Max(0.01f, explosionRadius),
            damageLayers,
            QueryTriggerInteraction.Collide);
        HashSet<Rigidbody> affectedRigidbodies = new HashSet<Rigidbody>();

        for(int i = 0; i < colliders.Length; i++)
        {
            Rigidbody targetRigidbody = colliders[i].attachedRigidbody;
            if(targetRigidbody == null
                || targetRigidbody == rigidbodyComponent
                || affectedRigidbodies.Contains(targetRigidbody))
            {
                continue;
            }

            affectedRigidbodies.Add(targetRigidbody);
            targetRigidbody.AddExplosionForce(
                Mathf.Max(0, explosionForce),
                explosionPosition,
                Mathf.Max(0.01f, explosionRadius),
                explosionUpwardModifier,
                ForceMode.Impulse);
        }
    }

    private void IgnoreOwnerCollision()
    {
        if(owner == null) return;

        Collider[] ownerColliders = owner.GetComponentsInChildren<Collider>(true);
        Collider[] projectileColliders = GetComponentsInChildren<Collider>(true);

        for(int i = 0; i < ownerColliders.Length; i++)
        {
            for(int j = 0; j < projectileColliders.Length; j++)
            {
                if(ownerColliders[i] != null && projectileColliders[j] != null)
                {
                    Physics.IgnoreCollision(ownerColliders[i], projectileColliders[j], true);
                }
            }
        }

        if(gameObject.activeInHierarchy)
        {
            StartCoroutine(RestoreOwnerCollision(ownerColliders, projectileColliders));
        }
    }

    private IEnumerator RestoreOwnerCollision(
        Collider[] ownerColliders,
        Collider[] projectileColliders)
    {
        yield return new WaitForSeconds(Mathf.Max(0.01f, collisionIgnoreDuration));

        for(int i = 0; i < ownerColliders.Length; i++)
        {
            for(int j = 0; j < projectileColliders.Length; j++)
            {
                if(ownerColliders[i] != null && projectileColliders[j] != null)
                {
                    Physics.IgnoreCollision(ownerColliders[i], projectileColliders[j], false);
                }
            }
        }
    }

    private void ResolveRigidbody()
    {
        if(rigidbodyComponent == null)
        {
            rigidbodyComponent = GetComponent<Rigidbody>();
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1, 0.45f, 0, 0.35f);
        Gizmos.DrawSphere(transform.position, Mathf.Max(0.01f, explosionRadius));
        Gizmos.color = new Color(1, 0.2f, 0, 1);
        Gizmos.DrawWireSphere(transform.position, Mathf.Max(0.01f, explosionRadius));
    }

    private void OnValidate()
    {
        throwForce = Mathf.Max(0, throwForce);
        upwardForce = Mathf.Max(0, upwardForce);
        torqueForce = Mathf.Max(0, torqueForce);
        collisionIgnoreDuration = Mathf.Max(0.01f, collisionIgnoreDuration);
        explosionRadius = Mathf.Max(0.01f, explosionRadius);
        explosionDamage = Mathf.Max(0, explosionDamage);
        minimumExplosionDamage = Mathf.Clamp(minimumExplosionDamage, 0, explosionDamage);
        explosionForce = Mathf.Max(0, explosionForce);
        explosionEffectDestroyDelay = Mathf.Max(0.1f, explosionEffectDestroyDelay);
    }
}
