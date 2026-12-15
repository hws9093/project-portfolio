using System.Collections;
using UnityEngine;

public class WeaponGrenade : WeaponBase
{
    [Header("Arm View Model")]
    [SerializeField]
    private GameObject armsModelPrefab;
    [SerializeField]
    private Transform armsModelRoot;
    [SerializeField]
    private string armsInstanceName = "arms_hand_grenade";
    [SerializeField]
    private Vector3 armsModelLocalPosition = new Vector3(0, -0.06f, 0);
    [SerializeField]
    private Vector3 armsModelLocalEulerAngles = Vector3.zero;
    [SerializeField]
    private Vector3 armsModelLocalScale = Vector3.one;
    [SerializeField]
    private bool hideGunAndMagazineRenderers = true;

    [Header("View Model")]
    [SerializeField]
    private GameObject heldGrenadeModelPrefab;
    [SerializeField]
    private Transform heldModelRoot;
    [SerializeField]
    private string heldModelParentName = "weapon";
    [SerializeField]
    private Vector3 heldModelLocalPosition = Vector3.zero;
    [SerializeField]
    private Vector3 heldModelLocalEulerAngles = Vector3.zero;
    [SerializeField]
    private Vector3 heldModelLocalScale = Vector3.one;

    [Header("Grenade")]
    [SerializeField]
    private GameObject grenadeProjectilePrefab;
    [SerializeField]
    private Transform spawnPoint;
    [SerializeField]
    private GameObject explosionPrefab;
    [SerializeField]
    private Vector3 projectileLocalScale = new Vector3(3, 3, 3);

    [Header("Sound")]
    [SerializeField]
    private AudioSource audioSource;
    [SerializeField]
    private AudioClip throwAudioClip;

    [Header("Ammo")]
    [SerializeField]
    private int initialGrenadeCount = 3;
    [SerializeField]
    private float throwAimDistance = 50f;
    [SerializeField]
    private LayerMask aimLayers = ~0;

    [Header("Attack")]
    [SerializeField]
    private float throwDuration = 0.8f;
    [SerializeField]
    private float projectileSpawnDelay = 0.35f;

    [Header("Animation")]
    [SerializeField]
    private RuntimeAnimatorController animatorController;
    [SerializeField]
    private string throwAnimationName = "GrenadeThrow";
    [SerializeField]
    private string fallbackThrowAnimationName = "Fire";
    [SerializeField]
    private string secondFallbackThrowAnimationName = "Throw";

    private Camera mainCamera;
    private PlayerController ownerController;
    private Coroutine throwCoroutine;
    private bool isAttack;
    private bool projectileSpawned;

    private void Reset()
    {
        weaponType = WeaponType.Throw;
        weaponSetting.weaponName = WeaponName.Grenade;
        weaponSetting.maxAmmo = initialGrenadeCount;
        weaponSetting.currentAmmo = initialGrenadeCount;
        weaponSetting.maxMagazine = 0;
        weaponSetting.currentMagazine = 0;
    }

    private void Awake()
    {
        weaponType = WeaponType.Throw;
        PrepareWeaponSetting();
        CreateArmsModel();
        Setup();
        if(Animator != null && animatorController != null)
        {
            Animator.runtimeAnimatorController = animatorController;
        }

        ResolveReferences();
        CreateDefaultSpawnPointIfMissing();
        CreateHeldGrenadeModelIfMissing();
        if(heldModelRoot != null)
        {
            heldModelRoot.gameObject.SetActive(isActiveAndEnabled);
        }
    }

    private void OnEnable()
    {
        if(heldModelRoot == null)
        {
            ResolveReferences();
            CreateHeldGrenadeModelIfMissing();
        }

        if(heldModelRoot != null)
        {
            SetHeldGrenadeVisible(weaponSetting.currentAmmo > 0);
        }

        NotifyWeaponState();
    }

    public override void SetMoveSpeed(float moveSpeed)
    {
        base.SetMoveSpeed(moveSpeed);

        if(isAttack) return;

        PlayMovementAnimationState(moveSpeed);
    }

    public override void StartWeaponAction(int type = 0)
    {
        if(type != 0 || isAttack) return;
        if(weaponSetting.currentAmmo <= 0)
        {
            SetHeldGrenadeVisible(false);
            NotifyWeaponState();
            return;
        }

        throwCoroutine = StartCoroutine(OnThrow());
    }

    public override void StopWeaponAction(int type = 0)
    {
        // Grenades are thrown by a single click, so release input needs no action.
    }

    public override void StartReload()
    {
        // Throw weapons do not reload.
    }

    public override void IncreaseMagazine(int count)
    {
        IncreaseAmmo(count);
    }

    public override int IncreaseAmmo(int amount)
    {
        int increasedAmount = base.IncreaseAmmo(amount);
        if(increasedAmount > 0 && isActiveAndEnabled)
        {
            SetHeldGrenadeVisible(weaponSetting.currentAmmo > 0);
        }

        return increasedAmount;
    }

    public void SpawnGrenadeProjectile()
    {
        if(projectileSpawned) return;
        if(weaponSetting.currentAmmo <= 0)
        {
            NotifyWeaponState();
            return;
        }

        Transform projectileSpawnPoint = GetProjectileSpawnPoint();
        if(projectileSpawnPoint == null) return;

        projectileSpawned = true;

        GameObject projectileObject = CreateProjectileObject(projectileSpawnPoint);
        WeaponGrenadeProjectile projectile = EnsureProjectileComponent(projectileObject);

        GameObject ownerObject = ownerController != null ? ownerController.gameObject : gameObject;
        projectile.Setup(
            GetThrowDirection(projectileSpawnPoint),
            ownerObject,
            explosionPrefab);
        PlayThrowSound();
        SetHeldGrenadeVisible(false);

        weaponSetting.currentAmmo = Mathf.Max(weaponSetting.currentAmmo - 1, 0);
        onAmmoEvent.Invoke(weaponSetting.currentAmmo, weaponSetting.maxAmmo);
        onMagazineEvent.Invoke(weaponSetting.currentMagazine);
    }

    private IEnumerator OnThrow()
    {
        isAttack = true;
        projectileSpawned = false;

        PlayThrowAnimation();

        float delay = Mathf.Clamp(projectileSpawnDelay, 0, throwDuration);
        if(delay > 0)
        {
            yield return new WaitForSeconds(delay);
        }

        SpawnGrenadeProjectile();

        float remainTime = Mathf.Max(0.01f, throwDuration - delay);
        yield return new WaitForSeconds(remainTime);

        isAttack = false;
        projectileSpawned = false;
        throwCoroutine = null;
        SetHeldGrenadeVisible(weaponSetting.currentAmmo > 0);
    }

    private void PlayThrowAnimation()
    {
        if(PlayAnimation(throwAnimationName)) return;
        if(PlayAnimation(fallbackThrowAnimationName)) return;

        PlayAnimation(secondFallbackThrowAnimationName);
    }

    private bool PlayAnimation(string animationName)
    {
        Animator currentAnimator = Animator;
        if(currentAnimator == null || string.IsNullOrWhiteSpace(animationName)) return false;

        AnimatorControllerParameter[] parameters = currentAnimator.parameters;
        for(int i = 0; i < parameters.Length; i++)
        {
            if(parameters[i].type == AnimatorControllerParameterType.Trigger
                && parameters[i].name == animationName)
            {
                currentAnimator.SetTrigger(animationName);
                return true;
            }
        }

        int stateHash = Animator.StringToHash(animationName);
        if(currentAnimator.HasState(0, stateHash))
        {
            currentAnimator.Play(stateHash, 0, 0);
            return true;
        }

        return false;
    }

    private Vector3 GetThrowDirection(Transform projectileSpawnPoint)
    {
        ResolveReferences();

        if(mainCamera == null)
        {
            return projectileSpawnPoint.forward.sqrMagnitude > 0.001f
                ? projectileSpawnPoint.forward.normalized
                : transform.forward;
        }

        Ray aimRay = new Ray(mainCamera.transform.position, mainCamera.transform.forward);
        Vector3 targetPoint = aimRay.origin + aimRay.direction * Mathf.Max(1, throwAimDistance);
        if(Physics.Raycast(
            aimRay,
            out RaycastHit hit,
            throwAimDistance,
            aimLayers,
            QueryTriggerInteraction.Ignore))
        {
            targetPoint = hit.point;
        }

        Vector3 direction = targetPoint - projectileSpawnPoint.position;
        if(direction.sqrMagnitude <= 0.001f
            || Vector3.Dot(direction.normalized, mainCamera.transform.forward) <= 0.1f)
        {
            direction = mainCamera.transform.forward;
        }

        return direction.normalized;
    }

    private void PrepareWeaponSetting()
    {
        initialGrenadeCount = Mathf.Max(0, initialGrenadeCount);
        if(weaponSetting.maxAmmo <= 0)
        {
            weaponSetting.maxAmmo = initialGrenadeCount;
        }

        weaponSetting.currentAmmo = Mathf.Clamp(
            weaponSetting.currentAmmo > 0 ? weaponSetting.currentAmmo : weaponSetting.maxAmmo,
            0,
            weaponSetting.maxAmmo);
        weaponSetting.maxMagazine = 0;
        weaponSetting.currentMagazine = 0;
    }

    private void ResolveReferences()
    {
        if(ownerController == null)
        {
            ownerController = GetComponentInParent<PlayerController>();
        }

        if(mainCamera == null)
        {
            mainCamera = GetComponentInParent<Camera>();
        }

        if(mainCamera == null && ownerController != null)
        {
            mainCamera = ownerController.GetComponentInChildren<Camera>(true);
        }

        if(mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        if(audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }

        if(audioSource == null && throwAudioClip != null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0;
        }
    }

    private Transform GetProjectileSpawnPoint()
    {
        if(spawnPoint == null)
        {
            CreateDefaultSpawnPointIfMissing();
        }

        return spawnPoint != null ? spawnPoint : transform;
    }

    private void CreateDefaultSpawnPointIfMissing()
    {
        if(spawnPoint != null) return;

        ResolveReferences();

        Transform parent = mainCamera != null ? mainCamera.transform : transform;
        GameObject spawnObject = new GameObject("GrenadeSpawnPoint");
        spawnObject.transform.SetParent(parent, false);
        spawnObject.transform.localPosition = new Vector3(0.22f, -0.16f, 0.35f);
        spawnObject.transform.localRotation = Quaternion.identity;
        spawnObject.transform.localScale = Vector3.one;
        spawnPoint = spawnObject.transform;
    }

    private void CreateHeldGrenadeModelIfMissing()
    {
        if(heldModelRoot != null) return;

        Transform modelParent = GetHeldModelParent();
        GameObject modelObject;
        if(heldGrenadeModelPrefab != null)
        {
            modelObject = Instantiate(heldGrenadeModelPrefab, modelParent);
            RemovePhysicsComponents(modelObject);
        }
        else
        {
            modelObject = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            modelObject.transform.SetParent(modelParent, false);
            Collider modelCollider = modelObject.GetComponent<Collider>();
            if(modelCollider != null)
            {
                Destroy(modelCollider);
            }

            Renderer renderer = modelObject.GetComponent<Renderer>();
            if(renderer != null)
            {
                renderer.material.color = new Color(0.25f, 0.38f, 0.12f, 1);
            }
        }

        modelObject.name = "HeldGrenadeModel";
        SetLayerRecursively(modelObject, gameObject.layer);
        heldModelRoot = modelObject.transform;
        heldModelRoot.localPosition = heldModelLocalPosition;
        heldModelRoot.localRotation = Quaternion.Euler(heldModelLocalEulerAngles);
        heldModelRoot.localScale = heldModelLocalScale;
    }

    private Transform GetHeldModelParent()
    {
        if(armsModelRoot != null && string.IsNullOrWhiteSpace(heldModelParentName) == false)
        {
            Transform namedParent = FindChildByName(armsModelRoot, heldModelParentName);
            if(namedParent != null)
            {
                return namedParent;
            }
        }

        if(armsModelRoot != null)
        {
            Transform weaponParent = FindChildByName(armsModelRoot, "weapon");
            if(weaponParent != null)
            {
                return weaponParent;
            }
        }

        return mainCamera != null ? mainCamera.transform : transform;
    }

    private void CreateArmsModel()
    {
        if(armsModelRoot != null) return;
        if(armsModelPrefab == null) return;

        GameObject armsModel = Instantiate(armsModelPrefab, transform);
        armsModel.name = string.IsNullOrWhiteSpace(armsInstanceName)
            ? "arms_hand_grenade"
            : armsInstanceName;

        armsModelRoot = armsModel.transform;
        armsModelRoot.localPosition = armsModelLocalPosition;
        armsModelRoot.localRotation = Quaternion.Euler(armsModelLocalEulerAngles);
        armsModelRoot.localScale = armsModelLocalScale;

        SetLayerRecursively(armsModel, gameObject.layer);
        ConfigureGrenadeArmsModel(armsModel);
    }

    private void ConfigureGrenadeArmsModel(GameObject armsModel)
    {
        if(armsModel == null) return;

        Camera[] cameras = armsModel.GetComponentsInChildren<Camera>(true);
        for(int i = 0; i < cameras.Length; i++)
        {
            cameras[i].enabled = false;
        }

        AudioListener[] audioListeners = armsModel.GetComponentsInChildren<AudioListener>(true);
        for(int i = 0; i < audioListeners.Length; i++)
        {
            audioListeners[i].enabled = false;
        }

        if(hideGunAndMagazineRenderers == false) return;

        Renderer[] renderers = armsModel.GetComponentsInChildren<Renderer>(true);
        for(int i = 0; i < renderers.Length; i++)
        {
            string path = GetHierarchyPath(renderers[i].transform, armsModel.transform);
            string rendererName = renderers[i].name.ToLowerInvariant();
            bool isArmPart = ContainsAny(path, "arm", "hand", "finger", "thumb");
            bool isWeaponPart = ContainsAny(
                rendererName,
                "weapon",
                "mag",
                "handgun",
                "gun",
                "rifle",
                "assault",
                "bullet",
                "scope",
                "silencer",
                "slider",
                "barrel",
                "stock",
                "grip",
                "trigger",
                "knife");

            renderers[i].enabled = isArmPart && isWeaponPart == false;
        }
    }

    private Transform FindChildByName(Transform root, string childName)
    {
        if(root == null || string.IsNullOrWhiteSpace(childName)) return null;

        string targetName = childName.ToLowerInvariant();
        Transform[] children = root.GetComponentsInChildren<Transform>(true);
        for(int i = 0; i < children.Length; i++)
        {
            if(children[i].name.ToLowerInvariant() == targetName)
            {
                return children[i];
            }
        }

        return null;
    }

    private void RemovePhysicsComponents(GameObject target)
    {
        if(target == null) return;

        Rigidbody[] rigidbodies = target.GetComponentsInChildren<Rigidbody>(true);
        for(int i = 0; i < rigidbodies.Length; i++)
        {
            Destroy(rigidbodies[i]);
        }

        Collider[] colliders = target.GetComponentsInChildren<Collider>(true);
        for(int i = 0; i < colliders.Length; i++)
        {
            Destroy(colliders[i]);
        }
    }

    private string GetHierarchyPath(Transform target, Transform root)
    {
        string path = target.name.ToLowerInvariant();
        Transform current = target.parent;

        while(current != null && current != root)
        {
            path = $"{current.name.ToLowerInvariant()}/{path}";
            current = current.parent;
        }

        return path;
    }

    private bool ContainsAny(string text, params string[] values)
    {
        for(int i = 0; i < values.Length; i++)
        {
            if(text.Contains(values[i]))
            {
                return true;
            }
        }

        return false;
    }

    private void SetLayerRecursively(GameObject target, int layer)
    {
        if(target == null) return;

        target.layer = layer;
        Transform targetTransform = target.transform;
        for(int i = 0; i < targetTransform.childCount; i++)
        {
            SetLayerRecursively(targetTransform.GetChild(i).gameObject, layer);
        }
    }

    private GameObject CreateProjectileObject(Transform projectileSpawnPoint)
    {
        if(grenadeProjectilePrefab != null)
        {
            GameObject instantiatedProjectile = Instantiate(
                grenadeProjectilePrefab,
                projectileSpawnPoint.position,
                projectileSpawnPoint.rotation);
            instantiatedProjectile.transform.localScale = projectileLocalScale;
            return instantiatedProjectile;
        }

        GameObject runtimeProjectile = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        runtimeProjectile.name = "RuntimeGrenadeProjectile";
        runtimeProjectile.transform.position = projectileSpawnPoint.position;
        runtimeProjectile.transform.rotation = projectileSpawnPoint.rotation;
        runtimeProjectile.transform.localScale = new Vector3(0.22f, 0.22f, 0.22f);

        Renderer renderer = runtimeProjectile.GetComponent<Renderer>();
        if(renderer != null)
        {
            renderer.material.color = new Color(0.25f, 0.38f, 0.12f, 1);
        }

        return runtimeProjectile;
    }

    private void PlayThrowSound()
    {
        ResolveReferences();
        if(audioSource == null || throwAudioClip == null) return;

        audioSource.PlayOneShot(throwAudioClip);
    }

    private void SetHeldGrenadeVisible(bool isVisible)
    {
        if(heldModelRoot == null) return;

        heldModelRoot.gameObject.SetActive(isVisible);
    }

    private WeaponGrenadeProjectile EnsureProjectileComponent(GameObject projectileObject)
    {
        DisableExternalGrenadeScript(projectileObject);

        Rigidbody projectileRigidbody = projectileObject.GetComponent<Rigidbody>();
        if(projectileRigidbody == null)
        {
            projectileRigidbody = projectileObject.AddComponent<Rigidbody>();
        }

        projectileRigidbody.useGravity = true;
        projectileRigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        projectileRigidbody.interpolation = RigidbodyInterpolation.Interpolate;

        Collider projectileCollider = projectileObject.GetComponent<Collider>();
        if(projectileCollider == null)
        {
            SphereCollider sphereCollider = projectileObject.AddComponent<SphereCollider>();
            sphereCollider.radius = 0.12f;
        }

        WeaponGrenadeProjectile projectile =
            projectileObject.GetComponent<WeaponGrenadeProjectile>();
        if(projectile == null)
        {
            projectile = projectileObject.AddComponent<WeaponGrenadeProjectile>();
        }

        return projectile;
    }

    private void DisableExternalGrenadeScript(GameObject projectileObject)
    {
        MonoBehaviour[] behaviours = projectileObject.GetComponents<MonoBehaviour>();
        for(int i = 0; i < behaviours.Length; i++)
        {
            MonoBehaviour behaviour = behaviours[i];
            if(behaviour != null && behaviour.GetType().Name == "GrenadeScript")
            {
                behaviour.enabled = false;
            }
        }
    }

    private void OnDisable()
    {
        if(throwCoroutine != null)
        {
            StopCoroutine(throwCoroutine);
            throwCoroutine = null;
        }

        if(heldModelRoot != null)
        {
            heldModelRoot.gameObject.SetActive(false);
        }

        isAttack = false;
        projectileSpawned = false;
    }

    private void OnDestroy()
    {
        if(heldModelRoot != null && heldModelRoot.parent != transform)
        {
            Destroy(heldModelRoot.gameObject);
        }
    }

    private void OnValidate()
    {
        initialGrenadeCount = Mathf.Max(0, initialGrenadeCount);
        throwAimDistance = Mathf.Max(1, throwAimDistance);
        throwDuration = Mathf.Max(0.01f, throwDuration);
        projectileSpawnDelay = Mathf.Clamp(projectileSpawnDelay, 0, throwDuration);
        heldModelLocalScale = new Vector3(
            Mathf.Max(0.01f, heldModelLocalScale.x),
            Mathf.Max(0.01f, heldModelLocalScale.y),
            Mathf.Max(0.01f, heldModelLocalScale.z));
        projectileLocalScale = new Vector3(
            Mathf.Max(0.01f, projectileLocalScale.x),
            Mathf.Max(0.01f, projectileLocalScale.y),
            Mathf.Max(0.01f, projectileLocalScale.z));
        armsModelLocalScale = new Vector3(
            Mathf.Max(0.01f, armsModelLocalScale.x),
            Mathf.Max(0.01f, armsModelLocalScale.y),
            Mathf.Max(0.01f, armsModelLocalScale.z));
    }
}
