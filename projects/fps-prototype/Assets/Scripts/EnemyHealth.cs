using System;
using UnityEngine;

public class EnemyHealth : MonoBehaviour, IDamageable
{
    [SerializeField]
    private int maxHealth = 100;
    [SerializeField]
    private int currentHealth;

    private MemoryPool memoryPool;
    private EnemyFSM enemyFSM;
    private EnemyItemDropper itemDropper;
    private bool isDead;

    public event Action<Vector3> OnDied;

    public int MaxHealth => maxHealth;
    public int CurrentHealth => currentHealth;
    public bool IsDead => isDead;

    private void OnEnable()
    {
        ResolveEnemyFSM();
        ResolveItemDropper();
        ResetHealth();
    }

    public void Setup(MemoryPool pool)
    {
        memoryPool = pool;
    }

    public void TakeDamage(int damage)
    {
        if (isDead || damage <= 0) return;

        currentHealth = Mathf.Max(currentHealth - damage, 0);

        if (currentHealth <= 0)
        {
            Die();
            return;
        }

        ResolveEnemyFSM();
        if(enemyFSM != null)
        {
            enemyFSM.AlertByDamage();
        }
    }

    private void ResolveEnemyFSM()
    {
        if(enemyFSM != null) return;

        enemyFSM = GetComponent<EnemyFSM>();
        if(enemyFSM == null)
        {
            enemyFSM = GetComponentInParent<EnemyFSM>();
        }
    }

    private void ResolveItemDropper()
    {
        if(itemDropper != null) return;

        itemDropper = GetComponent<EnemyItemDropper>();
        if(itemDropper == null)
        {
            itemDropper = gameObject.AddComponent<EnemyItemDropper>();
        }

        itemDropper.Setup(this, FindObjectOfType<ItemDropManager>());
    }

    public void ResetHealth()
    {
        maxHealth = Mathf.Max(1, maxHealth);
        currentHealth = maxHealth;
        isDead = false;
    }

    private void Die()
    {
        if (isDead) return;

        isDead = true;
        OnDied?.Invoke(transform.position);

        if (memoryPool != null)
        {
            memoryPool.DeactivatePoolItem(gameObject);
        }
        else
        {
            gameObject.SetActive(false);
        }
    }

    private void OnValidate()
    {
        maxHealth = Mathf.Max(1, maxHealth);
        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
    }
}
