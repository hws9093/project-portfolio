using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Impact : MonoBehaviour
{
    private ParticleSystem particle;
    private MemoryPool memoryPool;

    private void Awake()
    {
        particle = GetComponent<ParticleSystem>();
    }

    public void Setup(MemoryPool pool)
    {
        memoryPool = pool;

    }

    private void Update()
    {
        if (particle == null || memoryPool == null) return;

        // 파티클 재생이 끝나면 풀로 반환한다.
        if(particle.isPlaying==false)
        {
            memoryPool.DeactivatePoolItem(gameObject);
        }
    }
}
