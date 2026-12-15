using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CasingMemoryPool : MonoBehaviour
{
    [SerializeField]
    private GameObject casingPrefab;    // 탄피 프리팹
    private MemoryPool memoryPool;      // 탄피 메모리 풀

    private void Awake()
    {
        memoryPool = new MemoryPool(casingPrefab);
    }

    public void SpawnCasing(Vector3 position,Vector3 direction)
    {
        GameObject items = memoryPool.ActivatePoolItem();
        items.transform.position = position;
        items.transform.rotation=Random.rotation;
        items.GetComponent<Casing>().Setup(memoryPool,direction);
    }
}
