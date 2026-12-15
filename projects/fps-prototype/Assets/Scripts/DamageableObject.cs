using UnityEngine;

public abstract class DamageableObject : MonoBehaviour, IDamageable
{
    [Header("Health")]
    [SerializeField]
    protected int maxHealth = 100;
    [SerializeField]
    protected int currentHealth;
    [SerializeField]
    private bool resetHealthOnEnable = true;

    private bool isDestroyed;

    public int MaxHealth => maxHealth;
    public int CurrentHealth => currentHealth;
    public bool IsDestroyed => isDestroyed;

    protected virtual void OnEnable()
    {
        if(resetHealthOnEnable)
        {
            ResetHealth();
        }
    }

    public virtual void TakeDamage(int damage)
    {
        if(isDestroyed || damage <= 0) return;

        currentHealth = Mathf.Max(currentHealth - damage, 0);
        OnDamaged(damage);

        if(currentHealth <= 0)
        {
            Die();
        }
    }

    public virtual void ResetHealth()
    {
        maxHealth = Mathf.Max(1, maxHealth);
        currentHealth = maxHealth;
        isDestroyed = false;
    }

    public void InitializeHealth(int health)
    {
        maxHealth = Mathf.Max(1, health);
        currentHealth = maxHealth;
        isDestroyed = false;
    }

    protected virtual void OnDamaged(int damage) { }

    protected void Die()
    {
        if(isDestroyed) return;

        isDestroyed = true;
        OnDestroyed();
    }

    protected abstract void OnDestroyed();

    protected virtual void OnValidate()
    {
        maxHealth = Mathf.Max(1, maxHealth);
        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
    }
}
