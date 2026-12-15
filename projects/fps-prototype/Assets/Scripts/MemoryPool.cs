using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MemoryPool
{
    // 메모리 풀에서 관리되는 오브젝트 정보
    private class PoolItem
    {
        public bool isActive;               // gameObject의 활성화 여부
        public GameObject gameObject;       // 실제 게임 오브젝트
    }

    private int increaseCount = 5;          // 풀이 부족할 때 추가 생성할 오브젝트 수
    private int maxCount;                   // 현재 풀에 등록된 전체 오브젝트 수
    private int activeCount;                // 현재 활성화된 오브젝트 수

    private GameObject poolObject;          // 풀에서 생성할 원본 프리팹
    private List<PoolItem> poolItemList;    // 풀에 등록된 오브젝트 목록

    public int MaxCount => maxCount;        // 현재 풀에 등록된 오브젝트 수
    public int ActiveCount => activeCount;  // 현재 활성화된 오브젝트 수

    public MemoryPool(GameObject poolObject)
    {
        maxCount = 0;
        activeCount = 0;
        this.poolObject = poolObject;

        poolItemList = new List<PoolItem>();

        InstantiateObjects();
    }

    // increaseCount만큼 오브젝트를 생성한다.
    public void InstantiateObjects()
    {
        maxCount += increaseCount;

        for(int i=0;i<increaseCount;i++)
        {
            PoolItem poolItem=new PoolItem();

            poolItem.isActive = false;
            poolItem.gameObject=GameObject.Instantiate(poolObject);
            poolItem.gameObject.SetActive(false);

            poolItemList.Add(poolItem);
        }
    }

    // 풀에 등록된 모든 오브젝트를 제거한다.
    public void DestroyObjects()
    {
        if (poolItemList == null) return;

        int count=poolItemList.Count;
        for(int i=0;i<count;i++)
        {
            GameObject.Destroy(poolItemList[i].gameObject);
        }

        poolItemList.Clear();
    }

    // 비활성화된 오브젝트를 활성화해서 반환한다.
    // 모든 오브젝트가 사용 중이면 새 오브젝트를 추가 생성한다.
    public GameObject ActivatePoolItem()
    {
        if(poolItemList== null) return null;

        // 사용 가능한 오브젝트가 없으면 풀 크기를 늘린다.
        if(maxCount==activeCount)
        {
            InstantiateObjects();
        }

        int count=poolItemList.Count;
        for(int i=0;i<count;i++)
        {
            PoolItem poolItem = poolItemList[i];

            if(poolItem.isActive==false)
            {
                activeCount++;

                poolItem.isActive=true;
                poolItem.gameObject.SetActive(true);

                return poolItem.gameObject;
            }
        }
        return null;
    }

    // 사용이 끝난 오브젝트를 비활성화 상태로 되돌린다.
    public void DeactivatePoolItem(GameObject removeObject)
    {
        if (poolItemList == null || removeObject == null) return;

        int count=poolItemList.Count;
        for(int i=0;i<count;i++)
        {
            PoolItem poolItem=poolItemList[i];

            if(poolItem.gameObject==removeObject)
            {
                activeCount--;

                poolItem.isActive = false;
                poolItem.gameObject.SetActive(false);

                return;
            }
        }
    }

    // 게임에서 사용 중인 모든 오브젝트를 비활성화 상태로 되돌린다.
    public void DeactivateAllPoolItems()
    {
        if(poolItemList == null) return;

        int count = poolItemList.Count;
        for(int i=0;i<count;i++)
        {
            PoolItem poolItem= poolItemList[i];

            if(poolItem.gameObject != null && poolItem.isActive==true)
            {
                poolItem.isActive = false;
                poolItem.gameObject.SetActive(false);
            }
        }

        activeCount = 0;
    }
}
