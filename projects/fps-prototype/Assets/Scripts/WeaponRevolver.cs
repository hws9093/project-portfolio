using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class WeaponRevolver : WeaponBase
{
    [Header("Weapon Model")]
    [SerializeField]
    private GameObject weaponModelPrefab;
    [SerializeField]
    private Vector3 modelLocalPosition = new Vector3(0, -0.1f, 0.1f);
    [SerializeField]
    private Vector3 modelLocalEulerAngles = Vector3.zero;
    [SerializeField]
    private Vector3 modelLocalScale = Vector3.one;

    [Header("Spawn Point")]
    [SerializeField]
    private Transform bulletSpawnPoint;

    [Header("Fire Effect")]
    [SerializeField]
    private GameObject muzzleFlash;
    [SerializeField]
    private GameObject muzzleFlashPrefab;
    [SerializeField]
    private Vector3 muzzleFlashLocalEulerAngles = new Vector3(0, 270, 33);
    [SerializeField]
    private Vector3 muzzleFlashLocalScale = Vector3.one * 0.05f;
    [SerializeField]
    private float muzzleFlashDuration = 0.05f;

    [Header("Recoil Motion")]
    [SerializeField]
    private Vector3 recoilPositionOffset = new Vector3(0, 0, -0.04f);
    [SerializeField]
    private Vector3 recoilEulerOffset = new Vector3(-4, 0, 0);
    [SerializeField]
    private float recoilDuration = 0.12f;

    [Header("Audio")]
    [SerializeField]
    private AudioSource audioSource;
    [SerializeField]
    private AudioClip audioClipFire;
    [SerializeField]
    private AudioClip audioClipReload;
    [SerializeField]
    private AudioClip audioClipAim;

    [Header("Animation")]
    [SerializeField]
    private RuntimeAnimatorController animatorController;
    [SerializeField]
    private string fireTriggerName = "Fire";
    [SerializeField]
    private string reloadTriggerName = "Reload";

    [Header("Damage")]
    [SerializeField]
    private int attackDamage = 35;

    [Header("Reload")]
    [SerializeField]
    private float reloadDuration = 1.2f;

    [Header("Aim")]
    [SerializeField]
    private Image imageAim;
    [SerializeField]
    private float defaultModeFov = 60f;
    [SerializeField]
    private float aimModeFov = 35f;
    [SerializeField]
    private float aimModeChangeDuration = 0.15f;
    [SerializeField]
    private string aimAnimatorBoolName = "Aim";
    [SerializeField]
    private string aimFireStateName = "Aim Fire";

    [Header("Optional Components")]
    [SerializeField]
    private Camera mainCamera;
    [SerializeField]
    private ImpactMemoryPool impactMemoryPool;

    private bool isAttack;
    private bool isReload;
    private bool isAiming;
    private bool isModeChange;
    private float currentMoveAnimationSpeed;
    private Coroutine attackCoroutine;
    private Coroutine reloadCoroutine;
    private Coroutine muzzleFlashCoroutine;
    private Coroutine recoilCoroutine;
    private Coroutine aimCoroutine;
    private Transform weaponModelTransform;
    private Vector3 modelDefaultLocalPosition;
    private Quaternion modelDefaultLocalRotation;

    private void Reset()
    {
        weaponType = WeaponType.Sub;
        weaponSetting.weaponName = WeaponName.Revolver;
    }

    private void Awake()
    {
        weaponType = WeaponType.Sub;

        CreateWeaponModel();
        Setup();
        CreateMuzzleFlash();

        if(audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }

        if(audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }

        audioSource.playOnAwake = false;

        if(Animator != null && animatorController != null)
        {
            Animator.runtimeAnimatorController = animatorController;
        }

        if(impactMemoryPool == null)
        {
            impactMemoryPool = GetComponent<ImpactMemoryPool>();
        }

        if(mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        if(mainCamera != null)
        {
            defaultModeFov = mainCamera.fieldOfView;
        }

        ResolveAimImage();
    }

    private void OnEnable()
    {
        SetMuzzleFlashActive(false);
        ResetAimMode();
        NotifyWeaponState();
    }

    private void OnDisable()
    {
        StopAllCoroutines();

        isAttack = false;
        isReload = false;
        isAiming = false;
        isModeChange = false;
        attackCoroutine = null;
        reloadCoroutine = null;
        muzzleFlashCoroutine = null;
        recoilCoroutine = null;
        aimCoroutine = null;

        SetMuzzleFlashActive(false);
        ResetModelPose();
        ResetAimMode();

        if(audioSource != null)
        {
            audioSource.Stop();
        }
    }

    public override void SetMoveSpeed(float moveSpeed)
    {
        currentMoveAnimationSpeed = Mathf.Clamp01(moveSpeed);
        base.SetMoveSpeed(moveSpeed);

        if(isAttack || isReload || isAiming || isModeChange) return;

        PlayMovementAnimationState(currentMoveAnimationSpeed);
    }

    public override void StartWeaponAction(int type = 0)
    {
        if(type == 1)
        {
            StartAimMode();
            return;
        }

        if(type != 0 || isAttack || isReload || isModeChange) return;
        if(currentMoveAnimationSpeed > 0.5f) return;

        if(weaponSetting.currentAmmo <= 0)
        {
            Debug.Log("Revolver needs to reload.", this);
            return;
        }

        if(mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        if(mainCamera == null
            || bulletSpawnPoint == null
            || weaponSetting.attackDistance <= 0)
        {
            Debug.LogWarning(
                "Revolver requires Main Camera, Bullet Spawn Point, and a positive Attack Distance.",
                this);
            return;
        }

        attackCoroutine = StartCoroutine(OnAttack());
    }

    public override void StopWeaponAction(int type = 0)
    {
        if(type == 1)
        {
            StopAimMode();
            return;
        }

        // The revolver fires once per click, so releasing the button needs no action.
    }

    public override void StartReload()
    {
        if(isReload || weaponSetting.maxAmmo <= 0) return;
        if(weaponSetting.currentAmmo >= weaponSetting.maxAmmo) return;

        if(weaponSetting.currentMagazine <= 0)
        {
            Debug.Log("Revolver has no magazines remaining.", this);
            return;
        }

        StopAttack();
        SetAimMode(false, true);
        reloadCoroutine = StartCoroutine(OnReload());
    }

    private IEnumerator OnAttack()
    {
        isAttack = true;

        weaponSetting.currentAmmo--;
        onAmmoEvent.Invoke(weaponSetting.currentAmmo, weaponSetting.maxAmmo);

        PlayAnimation(isAiming ? aimFireStateName : fireTriggerName);
        PlaySound(audioClipFire);
        PlayMuzzleFlash();
        PlayRecoilMotion();
        TwoStepRaycast();

        yield return new WaitForSeconds(Mathf.Max(0.01f, weaponSetting.attackRate));

        isAttack = false;
        attackCoroutine = null;
    }

    private IEnumerator OnReload()
    {
        isReload = true;

        PlayAnimation(reloadTriggerName);
        PlaySound(audioClipReload);

        yield return new WaitForSeconds(Mathf.Max(0.01f, reloadDuration));

        weaponSetting.currentMagazine--;
        weaponSetting.currentAmmo = weaponSetting.maxAmmo;

        onMagazineEvent.Invoke(weaponSetting.currentMagazine);
        onAmmoEvent.Invoke(weaponSetting.currentAmmo, weaponSetting.maxAmmo);

        isReload = false;
        reloadCoroutine = null;
    }

    private void StopAttack()
    {
        if(attackCoroutine != null)
        {
            StopCoroutine(attackCoroutine);
            attackCoroutine = null;
        }

        if(muzzleFlashCoroutine != null)
        {
            StopCoroutine(muzzleFlashCoroutine);
            muzzleFlashCoroutine = null;
        }

        if(recoilCoroutine != null)
        {
            StopCoroutine(recoilCoroutine);
            recoilCoroutine = null;
        }

        isAttack = false;
        SetMuzzleFlashActive(false);
        ResetModelPose();
    }

    private void StartAimMode()
    {
        if(isReload || isAttack || isModeChange) return;

        SetAimMode(true);
    }

    private void StopAimMode()
    {
        SetAimMode(false);
    }

    private void SetAimMode(bool aimMode, bool immediate = false)
    {
        if(isAiming == aimMode && aimCoroutine == null) return;

        isAiming = aimMode;
        SetAnimatorBool(aimAnimatorBoolName, aimMode);

        if(imageAim != null)
        {
            imageAim.enabled = !aimMode;
        }

        if(aimMode)
        {
            PlaySound(audioClipAim);
        }

        if(aimCoroutine != null)
        {
            StopCoroutine(aimCoroutine);
            aimCoroutine = null;
        }

        if(mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        if(mainCamera == null)
        {
            isModeChange = false;
            return;
        }

        if(immediate)
        {
            mainCamera.fieldOfView = aimMode ? aimModeFov : defaultModeFov;
            isModeChange = false;
            return;
        }

        aimCoroutine = StartCoroutine(OnAimModeChange(aimMode));
    }

    private IEnumerator OnAimModeChange(bool aimMode)
    {
        isModeChange = true;

        float current = 0;
        float duration = Mathf.Max(0.01f, aimModeChangeDuration);
        float start = mainCamera.fieldOfView;
        float end = aimMode ? aimModeFov : defaultModeFov;

        while(current < duration)
        {
            current += Time.deltaTime;
            float percent = Mathf.Clamp01(current / duration);
            mainCamera.fieldOfView = Mathf.Lerp(start, end, percent);

            yield return null;
        }

        mainCamera.fieldOfView = end;
        isModeChange = false;
        aimCoroutine = null;
    }

    private void ResetAimMode()
    {
        isAiming = false;
        isModeChange = false;

        SetAnimatorBool(aimAnimatorBoolName, false);

        if(mainCamera != null)
        {
            mainCamera.fieldOfView = defaultModeFov;
        }

        if(imageAim != null)
        {
            imageAim.enabled = true;
        }
    }

    private void TwoStepRaycast()
    {
        float attackDistance = Mathf.Max(0, weaponSetting.attackDistance);
        if(attackDistance <= 0) return;

        Ray cameraRay = mainCamera.ViewportPointToRay(Vector2.one * 0.5f);
        Vector3 targetPoint;

        if(Physics.Raycast(cameraRay, out RaycastHit cameraHit, attackDistance))
        {
            targetPoint = cameraHit.point;
        }
        else
        {
            targetPoint = cameraRay.origin + cameraRay.direction * attackDistance;
        }

        Vector3 attackDirection = targetPoint - bulletSpawnPoint.position;
        if(attackDirection.sqrMagnitude <= Mathf.Epsilon) return;

        attackDirection.Normalize();
        if(Physics.Raycast(
            bulletSpawnPoint.position,
            attackDirection,
            out RaycastHit weaponHit,
            attackDistance) == false)
        {
            return;
        }

        IDamageable damageable = weaponHit.collider.GetComponentInParent<IDamageable>();
        if(damageable != null)
        {
            damageable.TakeDamage(attackDamage);

            if(impactMemoryPool != null)
            {
                impactMemoryPool.OnSpawnImpact(
                    ImpactType.Normal,
                    weaponHit.point,
                    Quaternion.LookRotation(weaponHit.normal));
            }

            return;
        }

        if(impactMemoryPool != null)
        {
            impactMemoryPool.SpawnImpact(weaponHit);
        }
    }

    private void PlayMuzzleFlash()
    {
        if(muzzleFlash == null) return;

        if(muzzleFlashCoroutine != null)
        {
            StopCoroutine(muzzleFlashCoroutine);
        }

        muzzleFlashCoroutine = StartCoroutine(OnMuzzleFlash());
    }

    private IEnumerator OnMuzzleFlash()
    {
        SetMuzzleFlashActive(true);

        yield return new WaitForSeconds(Mathf.Max(0.01f, muzzleFlashDuration));

        SetMuzzleFlashActive(false);
        muzzleFlashCoroutine = null;
    }

    private void SetMuzzleFlashActive(bool isActive)
    {
        if(muzzleFlash != null)
        {
            muzzleFlash.SetActive(isActive);
        }
    }

    private void PlayRecoilMotion()
    {
        if(weaponModelTransform == null) return;

        if(recoilCoroutine != null)
        {
            StopCoroutine(recoilCoroutine);
            ResetModelPose();
        }

        recoilCoroutine = StartCoroutine(OnRecoilMotion());
    }

    private IEnumerator OnRecoilMotion()
    {
        float duration = Mathf.Max(0.02f, recoilDuration);
        float kickDuration = duration * 0.35f;
        float returnDuration = duration - kickDuration;
        Vector3 recoilPosition = modelDefaultLocalPosition + recoilPositionOffset;
        Quaternion recoilRotation = modelDefaultLocalRotation * Quaternion.Euler(recoilEulerOffset);

        float elapsedTime = 0;
        while(elapsedTime < kickDuration)
        {
            elapsedTime += Time.deltaTime;
            float percent = Mathf.Clamp01(elapsedTime / kickDuration);
            weaponModelTransform.localPosition = Vector3.Lerp(
                modelDefaultLocalPosition,
                recoilPosition,
                percent);
            weaponModelTransform.localRotation = Quaternion.Slerp(
                modelDefaultLocalRotation,
                recoilRotation,
                percent);

            yield return null;
        }

        elapsedTime = 0;
        while(elapsedTime < returnDuration)
        {
            elapsedTime += Time.deltaTime;
            float percent = Mathf.Clamp01(elapsedTime / returnDuration);
            weaponModelTransform.localPosition = Vector3.Lerp(
                recoilPosition,
                modelDefaultLocalPosition,
                percent);
            weaponModelTransform.localRotation = Quaternion.Slerp(
                recoilRotation,
                modelDefaultLocalRotation,
                percent);

            yield return null;
        }

        ResetModelPose();
        recoilCoroutine = null;
    }

    private void ResetModelPose()
    {
        if(weaponModelTransform == null) return;

        weaponModelTransform.localPosition = modelDefaultLocalPosition;
        weaponModelTransform.localRotation = modelDefaultLocalRotation;
    }

    private void PlaySound(AudioClip audioClip)
    {
        if(audioSource == null || audioClip == null) return;

        audioSource.PlayOneShot(audioClip);
    }

    private void PlayAnimation(string triggerName)
    {
        Animator currentAnimator = Animator;
        if(currentAnimator == null || string.IsNullOrWhiteSpace(triggerName)) return;

        AnimatorControllerParameter[] parameters = currentAnimator.parameters;
        for(int i = 0; i < parameters.Length; i++)
        {
            if(parameters[i].type == AnimatorControllerParameterType.Trigger
                && parameters[i].name == triggerName)
            {
                currentAnimator.SetTrigger(triggerName);
                return;
            }
        }

        int stateHash = Animator.StringToHash(triggerName);
        if(currentAnimator.HasState(0, stateHash))
        {
            currentAnimator.Play(stateHash, 0, 0);
        }
    }

    private void SetAnimatorBool(string parameterName, bool value)
    {
        Animator currentAnimator = Animator;
        if(currentAnimator == null || string.IsNullOrWhiteSpace(parameterName)) return;

        AnimatorControllerParameter[] parameters = currentAnimator.parameters;
        for(int i = 0; i < parameters.Length; i++)
        {
            if(parameters[i].type == AnimatorControllerParameterType.Bool
                && parameters[i].name == parameterName)
            {
                currentAnimator.SetBool(parameterName, value);
                return;
            }
        }
    }

    private void CreateWeaponModel()
    {
        if(weaponModelPrefab == null) return;

        GameObject modelInstance = Instantiate(weaponModelPrefab, transform);
        modelInstance.name = "Arms_Handgun_01";
        weaponModelTransform = modelInstance.transform;
        weaponModelTransform.localPosition = modelLocalPosition;
        weaponModelTransform.localRotation = Quaternion.Euler(modelLocalEulerAngles);
        weaponModelTransform.localScale = modelLocalScale;

        modelDefaultLocalPosition = weaponModelTransform.localPosition;
        modelDefaultLocalRotation = weaponModelTransform.localRotation;

        SetLayerRecursively(modelInstance, gameObject.layer);
    }

    private void ResolveAimImage()
    {
        if(imageAim != null) return;

        GameObject aimObject = GameObject.Find("ImageAim");
        if(aimObject != null)
        {
            imageAim = aimObject.GetComponent<Image>();
        }
    }

    private void CreateMuzzleFlash()
    {
        if(muzzleFlash != null || muzzleFlashPrefab == null || bulletSpawnPoint == null) return;

        UnityEngine.Object spawnedObject;
        try
        {
            spawnedObject = UnityEngine.Object.Instantiate(
                (UnityEngine.Object)muzzleFlashPrefab,
                bulletSpawnPoint);
        }
        catch(System.Exception exception)
        {
            Debug.LogWarning($"Failed to create revolver muzzle flash: {exception.Message}");
            return;
        }

        muzzleFlash = spawnedObject as GameObject;
        if(muzzleFlash == null)
        {
            Debug.LogWarning("Revolver muzzle flash prefab must be a GameObject.");
            return;
        }

        muzzleFlash.name = "RevolverMuzzleFlash";
        muzzleFlash.transform.localPosition = Vector3.zero;
        muzzleFlash.transform.localRotation = Quaternion.Euler(muzzleFlashLocalEulerAngles);
        muzzleFlash.transform.localScale = muzzleFlashLocalScale;
        SetLayerRecursively(muzzleFlash, gameObject.layer);
        muzzleFlash.SetActive(false);
    }

    private void SetLayerRecursively(GameObject target, int layer)
    {
        target.layer = layer;

        Transform targetTransform = target.transform;
        for(int i = 0; i < targetTransform.childCount; i++)
        {
            SetLayerRecursively(targetTransform.GetChild(i).gameObject, layer);
        }
    }

    private void OnValidate()
    {
        attackDamage = Mathf.Max(0, attackDamage);
        muzzleFlashDuration = Mathf.Max(0.01f, muzzleFlashDuration);
        recoilDuration = Mathf.Max(0.02f, recoilDuration);
        reloadDuration = Mathf.Max(0.01f, reloadDuration);
        defaultModeFov = Mathf.Max(1, defaultModeFov);
        aimModeFov = Mathf.Max(1, aimModeFov);
        aimModeChangeDuration = Mathf.Max(0.01f, aimModeChangeDuration);
    }
}
