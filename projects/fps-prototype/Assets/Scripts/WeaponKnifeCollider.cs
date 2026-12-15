using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WeaponKnifeCollider : MonoBehaviour
{
    [Header("Collider")]
    [SerializeField]
    private Collider triggerCollider;
    [SerializeField]
    private float activeDuration = 0.22f;
    [SerializeField]
    private LayerMask hitLayers = ~0;

    [Header("Optional Impact")]
    [SerializeField]
    private ImpactMemoryPool impactMemoryPool;
    [SerializeField]
    private Transform attackTransform;

    private readonly HashSet<IDamageable> damagedTargets = new HashSet<IDamageable>();
    private Coroutine colliderCoroutine;
    private Transform ownerRoot;
    private int currentDamage;

    private void Awake()
    {
        if(triggerCollider == null)
        {
            triggerCollider = GetComponent<Collider>();
        }

        if(triggerCollider != null)
        {
            triggerCollider.isTrigger = true;
            triggerCollider.enabled = false;
        }

        if(impactMemoryPool == null)
        {
            impactMemoryPool = GetComponentInParent<ImpactMemoryPool>();
        }

        if(impactMemoryPool == null)
        {
            impactMemoryPool = FindObjectOfType<ImpactMemoryPool>(true);
        }

        if(attackTransform == null)
        {
            attackTransform = transform;
        }

        PlayerController owner = GetComponentInParent<PlayerController>();
        ownerRoot = owner != null ? owner.transform : transform.root;
    }

    private void OnDisable()
    {
        StopWeaponKnifeCollider();
    }

    public void StartCollider(int damage)
    {
        StartWeaponKnifeCollider(damage);
    }

    public void StartWeaponKnifeCollider(int damage)
    {
        if(triggerCollider == null)
        {
            Debug.LogWarning("WeaponKnifeCollider requires a SphereCollider or BoxCollider.", this);
            return;
        }

        currentDamage = Mathf.Max(0, damage);

        StopWeaponKnifeCollider();
        colliderCoroutine = StartCoroutine(EnableColliderForDuration());
    }

    public void StopWeaponKnifeCollider()
    {
        if(colliderCoroutine != null)
        {
            StopCoroutine(colliderCoroutine);
            colliderCoroutine = null;
        }

        if(triggerCollider != null)
        {
            triggerCollider.enabled = false;
        }

        damagedTargets.Clear();
    }

    private IEnumerator EnableColliderForDuration()
    {
        damagedTargets.Clear();
        triggerCollider.enabled = true;
        DamageOverlappingTargets();

        float elapsedTime = 0;
        float duration = Mathf.Max(0.01f, activeDuration);
        while(elapsedTime < duration)
        {
            elapsedTime += Time.fixedDeltaTime;
            yield return new WaitForFixedUpdate();
            DamageOverlappingTargets();
        }

        triggerCollider.enabled = false;
        damagedTargets.Clear();
        colliderCoroutine = null;
    }

    private void OnTriggerEnter(Collider other)
    {
        TryDamage(other);
    }

    private void DamageOverlappingTargets()
    {
        Collider[] hits = GetOverlappingColliders();
        for(int i = 0; i < hits.Length; i++)
        {
            TryDamage(hits[i]);
        }
    }

    private Collider[] GetOverlappingColliders()
    {
        if(triggerCollider is BoxCollider boxCollider)
        {
            Vector3 center = boxCollider.transform.TransformPoint(boxCollider.center);
            Vector3 halfExtents = Vector3.Scale(
                boxCollider.size * 0.5f,
                Abs(boxCollider.transform.lossyScale));

            return Physics.OverlapBox(
                center,
                halfExtents,
                boxCollider.transform.rotation,
                hitLayers,
                QueryTriggerInteraction.Collide);
        }

        if(triggerCollider is SphereCollider sphereCollider)
        {
            Vector3 center = sphereCollider.transform.TransformPoint(sphereCollider.center);
            float radius = sphereCollider.radius * GetMaxAbsScale(sphereCollider.transform.lossyScale);

            return Physics.OverlapSphere(
                center,
                radius,
                hitLayers,
                QueryTriggerInteraction.Collide);
        }

        Bounds bounds = triggerCollider.bounds;
        return Physics.OverlapBox(
            bounds.center,
            bounds.extents,
            triggerCollider.transform.rotation,
            hitLayers,
            QueryTriggerInteraction.Collide);
    }

    private void TryDamage(Collider other)
    {
        if(other == null) return;
        if(ownerRoot != null && other.transform.IsChildOf(ownerRoot)) return;

        IDamageable damageable = other.GetComponentInParent<IDamageable>();
        if(damageable == null) return;
        if(damagedTargets.Contains(damageable)) return;

        damagedTargets.Add(damageable);
        damageable.TakeDamage(currentDamage);

        if(impactMemoryPool != null)
        {
            impactMemoryPool.SpawnImpact(other, attackTransform);
        }
    }

    private Vector3 Abs(Vector3 value)
    {
        return new Vector3(
            Mathf.Abs(value.x),
            Mathf.Abs(value.y),
            Mathf.Abs(value.z));
    }

    private float GetMaxAbsScale(Vector3 value)
    {
        return Mathf.Max(
            Mathf.Abs(value.x),
            Mathf.Abs(value.y),
            Mathf.Abs(value.z));
    }

    private void OnValidate()
    {
        activeDuration = Mathf.Max(0.01f, activeDuration);
    }
}
