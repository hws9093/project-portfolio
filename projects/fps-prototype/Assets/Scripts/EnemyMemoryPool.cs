using System.Collections;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

public class EnemyMemoryPool : MonoBehaviour
{
    [SerializeField]
    private GameObject enemySpawnPointPrefab;       // 적이 생성될 위치를 표시하는 프리팹
    [SerializeField]
    private GameObject enemyPrefab;                 // 생성할 적 프리팹
    [SerializeField]
    private float enemySpawnTime = 1;               // 적 생성 주기
    [SerializeField]
    private float enemySpawnLatency = 1;            // 표시 지점 생성 후 실제 적 생성까지의 대기 시간
    [SerializeField]
    private bool buildNavMeshOnAwake = true;        // Bake된 NavMesh가 없으면 Play 시작 시 자동 생성한다.
    [SerializeField]
    private LayerMask navMeshLayerMask = 1;         // 기본적으로 Ground/Wall이 있는 Default 레이어만 NavMesh에 포함한다.

    [Header("Spawn Limit")]
    [SerializeField]
    private int maxActiveEnemies = 20;              // 동시에 활성화될 수 있는 최대 적 수
    [SerializeField]
    private int maxEnemiesSpawnedAtOnce = 3;        // 한 번에 생성되는 적 수의 상한

    [Header("Item Drop")]
    [SerializeField]
    private GameObject magazineItemVisualPrefab;    // 탄창 아이템에 사용할 기존 돌격소총 탄창 모델
    [SerializeField]
    private GameObject revolverMagazineItemVisualPrefab; // 리볼버 탄창 아이템에 사용할 권총 탄창 모델
    [SerializeField]
    private GameObject grenadeItemVisualPrefab;     // 수류탄 아이템에 사용할 수류탄 모델
    [SerializeField]
    private Sprite healthItemIcon;                   // 체력 상자 표면에 표시할 기존 Health 아이콘
    [SerializeField]
    private ItemDropManager itemDropManager;        // 적 사망 시 아이템 드롭과 풀링을 관리한다.

    [Header("Debug")]
    [SerializeField]
    private bool logEnemyStateChanges = false;      // Enemy FSM 상태 로그 출력 여부

    private MemoryPool spawnPointMemoryPool;        // 적 생성 위치 표시 오브젝트 풀
    private MemoryPool enemyMemoryPool;             // 적 오브젝트 풀

    private int numberOfEnemiesSpawnedAtOnce = 1;   // 한 번에 생성되는 적 수
    private Vector2Int mapSize = new Vector2Int(100, 100); // 맵 크기
    private bool hasLoggedMissingNavMesh;
    private int pendingEnemySpawnCount;             // 표시 지점 생성 후 실제 적 생성 대기 중인 수

    private void Awake()
    {
        BuildRuntimeNavMeshIfNeeded();
        SetupItemDropManager();

        spawnPointMemoryPool = new MemoryPool(enemySpawnPointPrefab);
        enemyMemoryPool = new MemoryPool(enemyPrefab);

        StartCoroutine("SpawnTile");
    }

    private IEnumerator SpawnTile()
    {
        int currentNumber = 0;
        int maximumNumber = 50;

        while(true)
        {
            int availableSpawnCount = maxActiveEnemies - enemyMemoryPool.ActiveCount - pendingEnemySpawnCount;
            int spawnCount = Mathf.Min(numberOfEnemiesSpawnedAtOnce, availableSpawnCount);

            for(int i=0;i<spawnCount;++i)
            {
                GameObject item = spawnPointMemoryPool.ActivatePoolItem();

                item.transform.position = GetRandomSpawnPosition();

                pendingEnemySpawnCount++;
                StartCoroutine("SpawnEnemy", item);
            }

            currentNumber++;

            if(currentNumber>= maximumNumber)
            {
                currentNumber = 0;
                numberOfEnemiesSpawnedAtOnce = Mathf.Min(numberOfEnemiesSpawnedAtOnce + 1, maxEnemiesSpawnedAtOnce);
            }

            yield return new WaitForSeconds(enemySpawnTime);
        }
    }


    private IEnumerator SpawnEnemy(GameObject point)
    {
        yield return new WaitForSeconds(enemySpawnLatency);

        pendingEnemySpawnCount = Mathf.Max(0, pendingEnemySpawnCount - 1);

        if(enemyMemoryPool.ActiveCount >= maxActiveEnemies)
        {
            spawnPointMemoryPool.DeactivatePoolItem(point);
            yield break;
        }

        // 적 오브젝트를 활성화하고 표시 지점 위치에 배치한다.
        GameObject item=enemyMemoryPool.ActivatePoolItem();
        if(item == null) yield break;

        item.transform.position = point.transform.position;

        EnemyHealth enemyHealth = GetOrAddEnemyHealth(item);
        if(enemyHealth != null)
        {
            enemyHealth.Setup(enemyMemoryPool);
            enemyHealth.ResetHealth();
        }

        EnemyItemDropper itemDropper = GetOrAddEnemyItemDropper(item);
        if(itemDropper != null)
        {
            itemDropper.Setup(enemyHealth, itemDropManager);
        }

        EnemyFSM enemyFSM = GetOrAddEnemyFSM(item);
        if(enemyFSM != null)
        {
            enemyFSM.SetStateChangeLogEnabled(logEnemyStateChanges);
            enemyFSM.ResetStateAtCurrentPosition();
        }

        // 표시 지점 오브젝트를 비활성화한다.
        spawnPointMemoryPool.DeactivatePoolItem(point);
    }

    private Vector3 GetRandomSpawnPosition()
    {
        Vector3 randomPosition = new Vector3(Random.Range(-mapSize.x * 0.49f, mapSize.x * 0.49f), 1,
                                             Random.Range(-mapSize.y * 0.49f, mapSize.y * 0.49f));

        if(NavMesh.SamplePosition(randomPosition, out NavMeshHit hit, 5, NavMesh.AllAreas))
        {
            return hit.position;
        }

        return randomPosition;
    }

    private EnemyFSM GetOrAddEnemyFSM(GameObject enemy)
    {
        if(enemy == null) return null;

        if(enemy.TryGetComponent(out EnemyFSM enemyFSM))
        {
            return enemyFSM;
        }

        if(TryMoveToNearestNavMesh(enemy.transform) == false)
        {
            LogMissingNavMesh();
            return null;
        }

        if(enemy.TryGetComponent(out NavMeshAgent _) == false)
        {
            enemy.AddComponent<NavMeshAgent>();
        }

        return enemy.AddComponent<EnemyFSM>();
    }

    private EnemyHealth GetOrAddEnemyHealth(GameObject enemy)
    {
        if(enemy == null) return null;

        if(enemy.TryGetComponent(out EnemyHealth enemyHealth))
        {
            return enemyHealth;
        }

        return enemy.AddComponent<EnemyHealth>();
    }

    private EnemyItemDropper GetOrAddEnemyItemDropper(GameObject enemy)
    {
        if(enemy == null) return null;

        if(enemy.TryGetComponent(out EnemyItemDropper itemDropper))
        {
            return itemDropper;
        }

        return enemy.AddComponent<EnemyItemDropper>();
    }

    private void SetupItemDropManager()
    {
        if(itemDropManager == null && TryGetComponent(out itemDropManager) == false)
        {
            itemDropManager = gameObject.AddComponent<ItemDropManager>();
        }

        if(itemDropManager != null)
        {
            itemDropManager.ConfigureVisualAssets(
                magazineItemVisualPrefab,
                revolverMagazineItemVisualPrefab,
                grenadeItemVisualPrefab,
                healthItemIcon);
        }
    }

    private void BuildRuntimeNavMeshIfNeeded()
    {
        if(buildNavMeshOnAwake == false) return;
        if(HasValidNavMesh()) return;

        NavMeshSurface surface = GetComponent<NavMeshSurface>();
        if(surface == null)
        {
            surface = gameObject.AddComponent<NavMeshSurface>();
        }

        surface.collectObjects = CollectObjects.Volume;
        surface.size = new Vector3(mapSize.x, 20, mapSize.y);
        surface.center = new Vector3(0, 2, 0);
        surface.layerMask = navMeshLayerMask;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.defaultArea = 0;
        surface.BuildNavMesh();

        if(HasValidNavMesh() == false)
        {
            LogMissingNavMesh();
        }
    }

    private bool HasValidNavMesh()
    {
        float searchRadius = Mathf.Max(mapSize.x, mapSize.y);
        return NavMesh.SamplePosition(Vector3.zero, out NavMeshHit _, searchRadius, NavMesh.AllAreas);
    }

    private bool TryMoveToNearestNavMesh(Transform target)
    {
        if(target == null) return false;

        if(NavMesh.SamplePosition(target.position, out NavMeshHit hit, 10, NavMesh.AllAreas) == false)
        {
            return false;
        }

        target.position = hit.position;
        return true;
    }

    private void LogMissingNavMesh()
    {
        if(hasLoggedMissingNavMesh) return;

        hasLoggedMissingNavMesh = true;
        Debug.LogWarning("EnemyMemoryPool: 유효한 NavMesh를 찾거나 생성하지 못했습니다. Ground/Wall Collider가 Default 레이어에 있는지 확인하고 Navigation Bake를 다시 실행하세요.", this);
    }

    private void OnValidate()
    {
        enemySpawnTime = Mathf.Max(0.1f, enemySpawnTime);
        enemySpawnLatency = Mathf.Max(0, enemySpawnLatency);
        maxActiveEnemies = Mathf.Max(1, maxActiveEnemies);
        maxEnemiesSpawnedAtOnce = Mathf.Max(1, maxEnemiesSpawnedAtOnce);
        numberOfEnemiesSpawnedAtOnce = Mathf.Clamp(numberOfEnemiesSpawnedAtOnce, 1, maxEnemiesSpawnedAtOnce);
        mapSize.x = Mathf.Max(1, mapSize.x);
        mapSize.y = Mathf.Max(1, mapSize.y);
    }
}


