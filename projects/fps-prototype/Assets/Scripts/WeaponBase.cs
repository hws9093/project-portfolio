using UnityEngine;

[System.Serializable]
public class AmmoEvent : UnityEngine.Events.UnityEvent<int, int> { }

[System.Serializable]
public class MagazineEvent : UnityEngine.Events.UnityEvent<int> { }

public enum WeaponType
{
    Main,
    Sub,
    Melee,
    Throw
}

public abstract class WeaponBase : MonoBehaviour
{
    private int currentMovementStateHash;

    [HideInInspector]
    public AmmoEvent onAmmoEvent = new AmmoEvent();
    [HideInInspector]
    public MagazineEvent onMagazineEvent = new MagazineEvent();

    [Header("Weapon Base")]
    [SerializeField]
    protected WeaponType weaponType = WeaponType.Main;

    [Header("Weapon Animation")]
    [SerializeField]
    protected Animator weaponAnimator;

    [Header("Weapon UI")]
    [SerializeField]
    private Sprite weaponIcon;
    [SerializeField]
    private Vector2 iconSize = new Vector2(200, 57);

    [Header("Weapon Setting")]
    [SerializeField]
    protected WeaponSetting weaponSetting;

    public WeaponType WeaponType => weaponType;
    public WeaponName WeaponName => weaponSetting.weaponName;
    public Animator Animator => weaponAnimator;
    public Sprite WeaponIcon => weaponIcon;
    public Vector2 IconSize => new Vector2(
        Mathf.Max(0, iconSize.x),
        Mathf.Max(0, iconSize.y));
    public bool UsesAmmo => weaponSetting.maxAmmo > 0;
    public int CurrentAmmo => weaponSetting.currentAmmo;
    public int MaxAmmo => weaponSetting.maxAmmo;
    public int CurrentMagazine => weaponSetting.currentMagazine;
    public int MaxMagazine => weaponSetting.maxMagazine;

    protected void Setup()
    {
        ResolveWeaponAnimator();
        weaponSetting.currentMagazine = weaponSetting.maxMagazine;
        weaponSetting.currentAmmo = weaponSetting.maxAmmo;
    }

    public virtual void SetMoveSpeed(float moveSpeed)
    {
        if(weaponAnimator == null) return;

        float normalizedMoveSpeed = Mathf.Clamp01(moveSpeed);
        bool isWalk = normalizedMoveSpeed > 0 && normalizedMoveSpeed <= 0.5f;
        bool isRun = normalizedMoveSpeed > 0.5f;

        SetFloatParameter("movementSpeed", normalizedMoveSpeed);
        SetBoolParameter("Walk", isWalk);
        SetBoolParameter("Run", isRun);
        SetBoolParameter("IsWalk", isWalk);
        SetBoolParameter("IsRun", isRun);
    }

    protected void PlayMovementAnimationState(float moveSpeed)
    {
        if(weaponAnimator == null) return;

        float normalizedMoveSpeed = Mathf.Clamp01(moveSpeed);
        string stateName = normalizedMoveSpeed > 0.5f
            ? "Run"
            : normalizedMoveSpeed > 0
                ? "Walk"
                : "Idle";
        int stateHash = Animator.StringToHash(stateName);

        if(weaponAnimator.HasState(0, stateHash) == false) return;
        if(currentMovementStateHash == stateHash
            && weaponAnimator.GetCurrentAnimatorStateInfo(0).shortNameHash == stateHash)
        {
            return;
        }

        currentMovementStateHash = stateHash;
        weaponAnimator.speed = 1;
        weaponAnimator.Play(stateHash, 0, 0);
    }

    protected void ResetMovementAnimationState()
    {
        currentMovementStateHash = 0;
    }

    protected void ResolveWeaponAnimator()
    {
        if(weaponAnimator == null)
        {
            weaponAnimator = GetComponentInChildren<Animator>(true);
        }
    }

    private void SetFloatParameter(string parameterName, float value)
    {
        if(HasAnimatorParameter(parameterName, AnimatorControllerParameterType.Float))
        {
            weaponAnimator.SetFloat(parameterName, value);
        }
    }

    private void SetBoolParameter(string parameterName, bool value)
    {
        if(HasAnimatorParameter(parameterName, AnimatorControllerParameterType.Bool))
        {
            weaponAnimator.SetBool(parameterName, value);
        }
    }

    private bool HasAnimatorParameter(
        string parameterName,
        AnimatorControllerParameterType parameterType)
    {
        AnimatorControllerParameter[] parameters = weaponAnimator.parameters;
        for(int i = 0; i < parameters.Length; i++)
        {
            if(parameters[i].type == parameterType
                && parameters[i].name == parameterName)
            {
                return true;
            }
        }

        return false;
    }

    protected void NotifyWeaponState()
    {
        onMagazineEvent.Invoke(weaponSetting.currentMagazine);
        onAmmoEvent.Invoke(weaponSetting.currentAmmo, weaponSetting.maxAmmo);
    }

    public virtual void IncreaseMagazine(int count)
    {
        if(count <= 0 || weaponSetting.maxMagazine <= 0) return;
        if(weaponSetting.currentMagazine >= weaponSetting.maxMagazine) return;

        int previousMagazine = weaponSetting.currentMagazine;
        weaponSetting.currentMagazine = Mathf.Min(
            weaponSetting.currentMagazine + count,
            weaponSetting.maxMagazine);

        int increasedAmount = weaponSetting.currentMagazine - previousMagazine;
        if(increasedAmount > 0)
        {
            onMagazineEvent.Invoke(weaponSetting.currentMagazine);
        }
    }

    public virtual int IncreaseAmmo(int amount)
    {
        if(amount <= 0 || weaponSetting.currentAmmo >= weaponSetting.maxAmmo) return 0;

        int previousAmmo = weaponSetting.currentAmmo;
        weaponSetting.currentAmmo = Mathf.Min(
            weaponSetting.currentAmmo + amount,
            weaponSetting.maxAmmo);

        int increasedAmount = weaponSetting.currentAmmo - previousAmmo;
        if(increasedAmount > 0)
        {
            onAmmoEvent.Invoke(weaponSetting.currentAmmo, weaponSetting.maxAmmo);
        }

        return increasedAmount;
    }

    public abstract void StartWeaponAction(int type = 0);
    public abstract void StopWeaponAction(int type = 0);
    public abstract void StartReload();
}
