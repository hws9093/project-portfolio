using UnityEngine;

public class MagazineItem : ItemBase
{
    private const WeaponType RecoveryWeaponType = WeaponType.Main;

    [Header("Magazine Recovery")]
    [SerializeField]
    private WeaponType targetWeaponType = WeaponType.Main;
    [SerializeField]
    private int magazineAmount = 1;

    public void Configure(WeaponType weaponType, int amount)
    {
        // This phase treats MagazineItem as Main-weapon magazine recovery.
        // To recover every weapon later, call WeaponSwitchingSystem.IncreaseMagazine(amount) instead.
        targetWeaponType = RecoveryWeaponType;
        magazineAmount = Mathf.Max(1, amount);
    }

    protected override bool Use(
        PlayerHealth playerHealth,
        WeaponBase currentWeapon,
        WeaponSwitchingSystem weaponSwitchingSystem)
    {
        targetWeaponType = RecoveryWeaponType;

        WeaponSwitchingSystem switchingSystem = ResolveWeaponSwitchingSystem(
            playerHealth,
            weaponSwitchingSystem);
        if(switchingSystem == null) return false;
        if(switchingSystem.GetWeapon(targetWeaponType) == null) return false;

        switchingSystem.IncreaseMagazine(targetWeaponType, magazineAmount);
        return true;
    }

    private WeaponSwitchingSystem ResolveWeaponSwitchingSystem(
        PlayerHealth playerHealth,
        WeaponSwitchingSystem weaponSwitchingSystem)
    {
        if(weaponSwitchingSystem != null)
        {
            return weaponSwitchingSystem;
        }

        if(playerHealth == null)
        {
            return null;
        }

        return playerHealth.GetComponentInChildren<WeaponSwitchingSystem>(true);
    }

    protected override void OnValidate()
    {
        base.OnValidate();
        targetWeaponType = RecoveryWeaponType;
        magazineAmount = Mathf.Max(1, magazineAmount);
    }
}
