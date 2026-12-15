using UnityEngine;

public class HealthItem : ItemBase
{
    [Header("Health Recovery")]
    [SerializeField]
    private int healAmount = 25;

    protected override bool Use(
        PlayerHealth playerHealth,
        WeaponBase currentWeapon,
        WeaponSwitchingSystem weaponSwitchingSystem)
    {
        if(playerHealth == null) return false;

        return playerHealth.Heal(healAmount) > 0;
    }

    protected override void OnValidate()
    {
        base.OnValidate();
        healAmount = Mathf.Max(1, healAmount);
    }
}
