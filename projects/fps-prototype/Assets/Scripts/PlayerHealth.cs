using System;
using UnityEngine;

public class PlayerHealth : MonoBehaviour, IDamageable
{
    [SerializeField]
    private int maxHealth = 100;
    [SerializeField]
    private int currentHealth;
    [SerializeField]
    private MonoBehaviour[] disableOnDeath;

    private bool isDead;

    public event Action<int, int> OnHealthChanged;
    public event Action<int> OnDamaged;

    public int MaxHealth => maxHealth;
    public int CurrentHealth => currentHealth;
    public bool IsDead => isDead;

    private void Awake()
    {
        EnsureItemCollector();
        ResetHealth();
    }

    public void TakeDamage(int damage)
    {
        if (isDead || damage <= 0) return;

        currentHealth = Mathf.Max(currentHealth - damage, 0);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        OnDamaged?.Invoke(damage);

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    public int Heal(int amount)
    {
        if (isDead || amount <= 0 || currentHealth >= maxHealth) return 0;

        int previousHealth = currentHealth;
        currentHealth = Mathf.Min(currentHealth + amount, maxHealth);
        int healedAmount = currentHealth - previousHealth;

        if (healedAmount > 0)
        {
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        return healedAmount;
    }

    public void ResetHealth()
    {
        maxHealth = Mathf.Max(1, maxHealth);
        currentHealth = maxHealth;
        isDead = false;

        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    private void Die()
    {
        if (isDead) return;

        isDead = true;
        Debug.Log("Player Dead", this);
        DisablePlayerControl();
    }

    private void DisablePlayerControl()
    {
        if (disableOnDeath != null && disableOnDeath.Length > 0)
        {
            for (int i = 0; i < disableOnDeath.Length; i++)
            {
                if (disableOnDeath[i] != null)
                {
                    disableOnDeath[i].enabled = false;
                }
            }

            return;
        }

        PlayerController playerController = GetComponent<PlayerController>();
        if (playerController != null)
        {
            playerController.enabled = false;
        }

        WeaponAssultRifle weapon = GetComponentInChildren<WeaponAssultRifle>();
        if (weapon != null)
        {
            weapon.enabled = false;
        }
    }

    private void EnsureItemCollector()
    {
        if(TryGetComponent(out PlayerItemCollector _)) return;

        gameObject.AddComponent<PlayerItemCollector>();
    }

    private void OnValidate()
    {
        maxHealth = Mathf.Max(1, maxHealth);
        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
    }
}
