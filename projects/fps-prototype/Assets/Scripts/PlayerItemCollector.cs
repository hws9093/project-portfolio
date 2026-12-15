using UnityEngine;

public class PlayerItemCollector : MonoBehaviour
{
    [Header("Player Components")]
    [SerializeField]
    private PlayerHealth playerHealth;
    [SerializeField]
    private WeaponBase currentWeapon;
    [SerializeField]
    private WeaponSwitchingSystem weaponSwitchingSystem;

    private void Awake()
    {
        ResolvePlayerComponents();
    }

    private void OnTriggerEnter(Collider other)
    {
        if(other == null) return;

        ItemBase item = other.GetComponentInParent<ItemBase>();
        if(item == null) return;

        if(playerHealth == null || currentWeapon == null || weaponSwitchingSystem == null)
        {
            ResolvePlayerComponents();
        }

        item.TryUse(playerHealth, currentWeapon, weaponSwitchingSystem);
    }

    private void ResolvePlayerComponents()
    {
        if(playerHealth == null)
        {
            playerHealth = GetComponentInParent<PlayerHealth>();
        }

        Transform playerRoot = playerHealth != null
            ? playerHealth.transform
            : transform.root;

        if(weaponSwitchingSystem == null && playerRoot != null)
        {
            weaponSwitchingSystem = playerRoot.GetComponentInChildren<WeaponSwitchingSystem>(true);
        }

        currentWeapon = weaponSwitchingSystem != null
            ? weaponSwitchingSystem.CurrentWeapon
            : currentWeapon;

        if(currentWeapon == null && playerRoot != null)
        {
            currentWeapon = playerRoot.GetComponentInChildren<WeaponBase>(true);
        }
    }
}
