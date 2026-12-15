using UnityEngine;

public class EnemyItemDropper : MonoBehaviour
{
    private EnemyHealth enemyHealth;
    private ItemDropManager itemDropManager;
    private bool isSubscribed;

    private void OnEnable()
    {
        Subscribe();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    public void Setup(EnemyHealth health, ItemDropManager dropManager)
    {
        Unsubscribe();

        enemyHealth = health;
        itemDropManager = dropManager;

        Subscribe();
    }

    private void Subscribe()
    {
        if(isSubscribed || enemyHealth == null) return;

        enemyHealth.OnDied += OnEnemyDied;
        isSubscribed = true;
    }

    private void Unsubscribe()
    {
        if(isSubscribed == false || enemyHealth == null) return;

        enemyHealth.OnDied -= OnEnemyDied;
        isSubscribed = false;
    }

    private void OnEnemyDied(Vector3 deathPosition)
    {
        ResolveItemDropManager();
        if(itemDropManager == null) return;

        itemDropManager.TryDropItem(deathPosition);
    }

    private void ResolveItemDropManager()
    {
        if(itemDropManager != null) return;

        itemDropManager = FindObjectOfType<ItemDropManager>();
        if(itemDropManager != null) return;

        GameObject managerObject = new GameObject("ItemDropManager");
        itemDropManager = managerObject.AddComponent<ItemDropManager>();
    }
}
