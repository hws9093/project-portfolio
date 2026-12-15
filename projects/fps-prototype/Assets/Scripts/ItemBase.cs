using System;
using UnityEngine;

public abstract class ItemBase : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField]
    private float rotationSpeed = 90;
    [SerializeField]
    private float floatHeight = 0.2f;
    [SerializeField]
    private float floatSpeed = 2;

    private Vector3 initialLocalPosition;
    private float floatStartTime;
    private bool hasInitialPosition;
    private bool isBeingUsed;
    private Action<ItemBase> releaseHandler;

    protected virtual void OnEnable()
    {
        initialLocalPosition = transform.localPosition;
        floatStartTime = Time.time;
        hasInitialPosition = true;
        isBeingUsed = false;
    }

    protected virtual void Update()
    {
        transform.Rotate(Vector3.up, rotationSpeed * Time.deltaTime, Space.World);

        float elapsedTime = Time.time - floatStartTime;
        float heightOffset = Mathf.Sin(elapsedTime * floatSpeed) * floatHeight;
        transform.localPosition = initialLocalPosition + Vector3.up * heightOffset;
    }

    protected virtual void OnDisable()
    {
        if(hasInitialPosition)
        {
            transform.localPosition = initialLocalPosition;
        }

        isBeingUsed = false;
    }

    public bool TryUse(
        PlayerHealth playerHealth,
        WeaponBase currentWeapon,
        WeaponSwitchingSystem weaponSwitchingSystem)
    {
        if(isBeingUsed || gameObject.activeInHierarchy == false) return false;

        isBeingUsed = true;
        bool wasUsed = Use(playerHealth, currentWeapon, weaponSwitchingSystem);

        if(wasUsed)
        {
            gameObject.SetActive(false);
            releaseHandler?.Invoke(this);
            return true;
        }

        isBeingUsed = false;
        return false;
    }

    public void SetReleaseHandler(Action<ItemBase> handler)
    {
        releaseHandler = handler;
    }

    protected WeaponBase FindWeapon(
        WeaponType targetWeaponType,
        WeaponBase currentWeapon,
        WeaponSwitchingSystem weaponSwitchingSystem)
    {
        if(weaponSwitchingSystem != null)
        {
            WeaponBase targetWeapon = weaponSwitchingSystem.GetWeapon(targetWeaponType);
            if(targetWeapon != null)
            {
                return targetWeapon;
            }
        }

        if(currentWeapon != null && currentWeapon.WeaponType == targetWeaponType)
        {
            return currentWeapon;
        }

        return null;
    }

    protected abstract bool Use(
        PlayerHealth playerHealth,
        WeaponBase currentWeapon,
        WeaponSwitchingSystem weaponSwitchingSystem);

    protected virtual void OnValidate()
    {
        floatHeight = Mathf.Max(0, floatHeight);
        floatSpeed = Mathf.Max(0, floatSpeed);
    }
}
