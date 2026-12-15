using UnityEngine;

public class GrenadeItem : ItemBase
{
    [Header("Grenade Recovery")]
    [SerializeField]
    private int grenadeAmount = 1;

    public void Configure(int amount)
    {
        grenadeAmount = Mathf.Max(1, amount);
    }

    protected override bool Use(
        PlayerHealth playerHealth,
        WeaponBase currentWeapon,
        WeaponSwitchingSystem weaponSwitchingSystem)
    {
        WeaponBase grenadeWeapon = FindWeapon(
            WeaponType.Throw,
            currentWeapon,
            weaponSwitchingSystem);
        if(grenadeWeapon == null) return false;

        return grenadeWeapon.IncreaseAmmo(grenadeAmount) > 0;
    }

    protected override void OnValidate()
    {
        base.OnValidate();
        grenadeAmount = Mathf.Max(1, grenadeAmount);
    }
}
