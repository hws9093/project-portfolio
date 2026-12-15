using System;
using UnityEngine;

[DisallowMultipleComponent]
public class WeaponSwitchingSystem : MonoBehaviour
{
    private const int WeaponSlotCount = 4;

    [Header("Weapon Slots: Main, Sub, Melee, Throw")]
    [SerializeField]
    private WeaponBase[] weapons = new WeaponBase[WeaponSlotCount];

    private PlayerController playerController;
    private int currentWeaponIndex = -1;

    public event Action<WeaponBase> OnWeaponChanged;

    public WeaponBase CurrentWeapon => IsValidIndex(currentWeaponIndex)
        ? weapons[currentWeaponIndex]
        : null;

    public WeaponBase GetWeapon(WeaponType weaponType)
    {
        if(weapons == null) return null;

        for(int i = 0; i < weapons.Length; i++)
        {
            WeaponBase weapon = weapons[i];
            if(weapon != null && weapon.WeaponType == weaponType)
            {
                return weapon;
            }
        }

        return null;
    }

    public void IncreaseMagazine(WeaponType weaponType, int count)
    {
        if(count <= 0) return;

        WeaponBase weapon = GetWeapon(weaponType);
        if(weapon == null) return;

        weapon.IncreaseMagazine(count);
    }

    public void IncreaseMagazine(int count)
    {
        if(count <= 0 || weapons == null) return;

        for(int i = 0; i < weapons.Length; i++)
        {
            WeaponBase weapon = weapons[i];
            if(weapon == null) continue;

            weapon.IncreaseMagazine(count);
        }
    }

    private void Awake()
    {
        playerController = GetComponent<PlayerController>();
        InitializeWeapons();
    }

    private void Start()
    {
        NotifyWeaponChanged();
    }

    private void Update()
    {
        if(Input.GetKeyDown(KeyCode.Alpha1)) SwitchWeapon(0);
        else if(Input.GetKeyDown(KeyCode.Alpha2)) SwitchWeapon(1);
        else if(Input.GetKeyDown(KeyCode.Alpha3)) SwitchWeapon(2);
        else if(Input.GetKeyDown(KeyCode.Alpha4)) SwitchWeapon(3);
    }

    public void SwitchWeapon(int weaponIndex)
    {
        if(IsValidIndex(weaponIndex) == false) return;
        if(weaponIndex == currentWeaponIndex) return;

        WeaponBase newWeapon = weapons[weaponIndex];
        if(newWeapon == null) return;

        WeaponBase previousWeapon = CurrentWeapon;
        if(newWeapon == previousWeapon) return;

        if(previousWeapon != null)
        {
            previousWeapon.gameObject.SetActive(false);
        }

        currentWeaponIndex = weaponIndex;
        newWeapon.gameObject.SetActive(true);

        NotifyWeaponChanged();
    }

    private void InitializeWeapons()
    {
        if(weapons == null || weapons.Length == 0)
        {
            playerController?.SwitchingWeapon(null);
            return;
        }

        for(int i = 1; i < weapons.Length; i++)
        {
            if(weapons[i] != null)
            {
                weapons[i].gameObject.SetActive(false);
            }
        }

        WeaponBase mainWeapon = weapons[0];
        if(mainWeapon == null)
        {
            playerController?.SwitchingWeapon(null);
            return;
        }

        currentWeaponIndex = 0;
        mainWeapon.gameObject.SetActive(true);
        playerController?.SwitchingWeapon(mainWeapon);
    }

    private void NotifyWeaponChanged()
    {
        WeaponBase currentWeapon = CurrentWeapon;
        playerController?.SwitchingWeapon(currentWeapon);
        OnWeaponChanged?.Invoke(currentWeapon);
    }

    private bool IsValidIndex(int weaponIndex)
    {
        return weapons != null
            && weaponIndex >= 0
            && weaponIndex < weapons.Length;
    }

    private void OnValidate()
    {
        if(weapons == null)
        {
            weapons = new WeaponBase[WeaponSlotCount];
            return;
        }

        if(weapons.Length != WeaponSlotCount)
        {
            Array.Resize(ref weapons, WeaponSlotCount);
        }
    }
}
