using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum ImpactType { Normal = 0, Obstacle, }

public class ImpactMemoryPool : MonoBehaviour
{
    [SerializeField]
    private GameObject[] impactPrefab;  // 피격 이펙트 프리팹
    private MemoryPool[] memoryPool;    // 피격 이펙트 메모리 풀

    private void Awake()
    {
        if(impactPrefab == null)
        {
            memoryPool = new MemoryPool[0];
            return;
        }

        // 피격 이펙트 종류 수만큼 메모리 풀을 생성한다.
        memoryPool = new MemoryPool[impactPrefab.Length];
        for(int i=0;i<impactPrefab.Length;i++)
        {
            if(impactPrefab[i] != null)
            {
                memoryPool[i]=new MemoryPool(impactPrefab[i]);
            }
        }
    }

    public void SpawnImpact(RaycastHit hit)
    {
        if(hit.transform == null) return;

        // 충돌한 오브젝트의 Tag에 따라 다른 이펙트를 출력한다.
        if(hit.transform.CompareTag("ImpactNormal"))
        {
            OnSpawnImpact(ImpactType.Normal, hit.point, Quaternion.LookRotation(hit.normal));
        }
        else if(hit.transform.CompareTag("ImpactObstacle"))
        {
            OnSpawnImpact(ImpactType.Obstacle, hit.point, Quaternion.LookRotation(hit.normal));
        }
    }

    public void SpawnImpact(Collider other, Transform attackTransform)
    {
        if(other == null || attackTransform == null) return;

        Vector3 position = other.ClosestPoint(attackTransform.position);
        Vector3 direction = position - attackTransform.position;
        if(direction.sqrMagnitude <= Mathf.Epsilon)
        {
            position = other.bounds.center;
            direction = attackTransform.forward;
        }

        ImpactType impactType = other.CompareTag("ImpactObstacle")
            ? ImpactType.Obstacle
            : ImpactType.Normal;

        OnSpawnImpact(impactType, position, Quaternion.LookRotation(direction.normalized));
    }

    public void OnSpawnImpact(ImpactType type, Vector3 position, Quaternion rotation)
    {
        int typeIndex = (int)type;
        if(memoryPool == null
            || typeIndex < 0
            || typeIndex >= memoryPool.Length
            || memoryPool[typeIndex] == null)
        {
            return;
        }

        GameObject item = memoryPool[(int)type].ActivatePoolItem();
        if(item == null) return;

        item.transform.position = position;
        item.transform.rotation = rotation;

        Impact impact = item.GetComponent<Impact>();
        if(impact != null)
        {
            impact.Setup(memoryPool[typeIndex]);
        }

        ParticleSystem particle = item.GetComponent<ParticleSystem>();
        if(particle != null)
        {
            particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            particle.Play(true);
        }
    }
}
