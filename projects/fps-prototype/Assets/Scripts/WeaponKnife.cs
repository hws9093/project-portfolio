using System.Collections;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine;

public class WeaponKnife : WeaponBase
{
    [Header("Weapon Model")]
    [SerializeField]
    private GameObject weaponModelPrefab;
    [SerializeField]
    private Transform weaponModelRoot;
    [SerializeField]
    private string modelInstanceName = "arms_combatKnife";
    [SerializeField]
    private Vector3 modelLocalPosition = new Vector3(0, -0.06f, 0);
    [SerializeField]
    private Vector3 modelLocalEulerAngles = Vector3.zero;
    [SerializeField]
    private Vector3 modelLocalScale = Vector3.one;
    [SerializeField]
    private bool hideGunAndMagazineRenderers = true;

    [Header("Animator")]
    [SerializeField]
    private RuntimeAnimatorController animatorController;

    [Header("Fallback Collider")]
    [SerializeField]
    private bool createColliderWhenMissing = true;
    [SerializeField]
    private Vector3 defaultColliderLocalPosition = new Vector3(0, -0.05f, 1.2f);
    [SerializeField]
    private Vector3 defaultColliderSize = new Vector3(1.1f, 1.0f, 1.4f);

    [Header("Knife Attack")]
    [SerializeField]
    private WeaponKnifeCollider knifeCollider;
    [SerializeField]
    private int attackDamage = 50;
    [SerializeField]
    private float attackDuration = 1.25f;
    [SerializeField]
    private float colliderStartDelay = 0.45f;

    [Header("Animation")]
    [SerializeField]
    private string attackAnimationName = "Knife Attack 1";
    [SerializeField]
    private string fallbackAttackAnimationName = "Attack";
    [SerializeField]
    private AnimationClip attackAnimationClip;

    [Header("Idle Pose")]
    [SerializeField]
    private bool holdAnimationPoseWhenIdle = true;
    [SerializeField]
    private bool useCachedDefaultPoseWhenIdle = true;
    [SerializeField]
    private string idlePoseAnimationName = "Knife Attack 1";
    [SerializeField]
    private AnimationClip idlePoseClip;
    [SerializeField]
    [Range(0, 1)]
    private float idlePoseNormalizedTime = 0.12f;
    [SerializeField]
    private float returnToIdleDuration = 0.35f;

    [Header("Procedural Stab Motion")]
    [SerializeField]
    private bool useProceduralStabMotion = true;
    [SerializeField]
    private Vector3 stabPositionOffset = new Vector3(0, 0.04f, 0.35f);
    [SerializeField]
    private Vector3 stabEulerOffset = new Vector3(-25, 0, 8);
    [SerializeField]
    private float stabForwardDuration = 0.08f;
    [SerializeField]
    private float stabReturnDuration = 0.18f;

    private bool isAttack;
    private bool colliderStartedThisAttack;
    private Coroutine attackCoroutine;
    private Coroutine stabMotionCoroutine;
    private Coroutine returnToIdleCoroutine;
    private Vector3 modelDefaultLocalPosition;
    private Quaternion modelDefaultLocalRotation;
    private PlayableGraph animationGraph;
    private AnimationPlayableOutput animationOutput;
    private AnimationClipPlayable currentClipPlayable;
    private AnimationClip currentPlayableClip;
    private bool isReturningToIdlePose;
    private TransformPose[] defaultTransformPose;
    private float damageWindowOpenTime;
    private float currentMoveAnimationSpeed;

    private struct TransformPose
    {
        public Transform transform;
        public Vector3 localPosition;
        public Quaternion localRotation;
        public Vector3 localScale;
    }

    private void Reset()
    {
        weaponType = WeaponType.Melee;
        weaponSetting.weaponName = WeaponName.Knife;
    }

    private void Awake()
    {
        weaponType = WeaponType.Melee;

        CreateWeaponModel();
        CacheDefaultTransformPose();
        Setup();

        if(Animator != null && animatorController != null)
        {
            Animator.runtimeAnimatorController = animatorController;
        }

        CreateAnimationGraph();
        ResolveKnifeCollider();

        CacheModelDefaultPose();
    }

    private void OnEnable()
    {
        NotifyWeaponState();
        ApplyIdlePose();
    }

    private void LateUpdate()
    {
        if(isAttack || isReturningToIdlePose) return;
        if(currentMoveAnimationSpeed > 0) return;

        ApplyIdlePose();
    }

    private void OnDisable()
    {
        if(attackCoroutine != null)
        {
            StopCoroutine(attackCoroutine);
            attackCoroutine = null;
        }

        isAttack = false;
        colliderStartedThisAttack = false;
        currentMoveAnimationSpeed = 0;

        if(stabMotionCoroutine != null)
        {
            StopCoroutine(stabMotionCoroutine);
            stabMotionCoroutine = null;
        }

        if(returnToIdleCoroutine != null)
        {
            StopCoroutine(returnToIdleCoroutine);
            returnToIdleCoroutine = null;
        }

        isReturningToIdlePose = false;

        if(knifeCollider != null)
        {
            knifeCollider.StopWeaponKnifeCollider();
        }

        SetAnimatorSpeed(1);
        ResetModelPose();
    }

    public override void SetMoveSpeed(float moveSpeed)
    {
        currentMoveAnimationSpeed = Mathf.Clamp01(moveSpeed);
        base.SetMoveSpeed(moveSpeed);

        if(isAttack || isReturningToIdlePose) return;

        if(currentMoveAnimationSpeed <= 0)
        {
            ResetMovementAnimationState();
            return;
        }

        StopClipPlayback();
        SetAnimatorSpeed(1);
        PlayMovementAnimationState(currentMoveAnimationSpeed);
    }

    private void OnDestroy()
    {
        DestroyAnimationGraph();
    }

    public override void StartWeaponAction(int type = 0)
    {
        if(type != 0 || isAttack) return;

        attackCoroutine = StartCoroutine(OnAttack());
    }

    public override void StopWeaponAction(int type = 0)
    {
        // The knife attack is a single swing, so button release needs no action.
    }

    public override void StartReload()
    {
        // Melee weapons do not reload.
    }

    public void StartWeaponKnifeCollider()
    {
        if(isAttack == false) return;
        if(colliderStartedThisAttack) return;
        if(Time.time < damageWindowOpenTime) return;

        colliderStartedThisAttack = true;

        if(knifeCollider != null)
        {
            knifeCollider.StartWeaponKnifeCollider(attackDamage);
        }
    }

    private IEnumerator OnAttack()
    {
        isAttack = true;
        colliderStartedThisAttack = false;
        StopReturnToIdlePose();
        SetAnimatorSpeed(1);

        bool animationPlayed = PlayAttackAnimation();
        if(useProceduralStabMotion || animationPlayed == false)
        {
            PlayStabMotion();
        }

        float currentAttackDuration = GetAttackDuration(animationPlayed);
        float delay = Mathf.Clamp(colliderStartDelay, 0, currentAttackDuration);
        damageWindowOpenTime = Time.time + delay;
        if(delay > 0)
        {
            yield return new WaitForSeconds(delay);
        }

        StartWeaponKnifeCollider();

        float remainTime = Mathf.Max(0.01f, currentAttackDuration - delay);
        yield return new WaitForSeconds(remainTime);

        isAttack = false;
        colliderStartedThisAttack = false;
        attackCoroutine = null;
        StartReturnToIdlePose();
    }

    private bool PlayAttackAnimation()
    {
        if(PlayAttackClipDirectly())
        {
            return true;
        }

        if(PlayAnimation(attackAnimationName)) return true;

        return PlayAnimation(fallbackAttackAnimationName);
    }

    private bool PlayAttackClipDirectly()
    {
        if(attackAnimationClip == null) return false;
        if(PrepareClipPlayable(attackAnimationClip) == false) return false;

        currentClipPlayable.SetTime(0);
        currentClipPlayable.SetSpeed(1);
        animationGraph.Play();
        return true;
    }

    private float GetAttackDuration(bool animationPlayed)
    {
        if(animationPlayed && attackAnimationClip != null)
        {
            return Mathf.Max(0.01f, attackAnimationClip.length);
        }

        return Mathf.Max(0.01f, attackDuration);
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

    private void ApplyIdlePose()
    {
        if(holdAnimationPoseWhenIdle == false) return;

        if(useCachedDefaultPoseWhenIdle && HasCachedDefaultPose())
        {
            StopClipPlayback();
            ApplyCachedDefaultPose();
            return;
        }

        if(ApplyIdleClipPose())
        {
            return;
        }

        Animator currentAnimator = Animator;
        if(currentAnimator == null || string.IsNullOrWhiteSpace(idlePoseAnimationName)) return;

        int stateHash = Animator.StringToHash(idlePoseAnimationName);
        if(currentAnimator.HasState(0, stateHash) == false) return;

        ResetMovementParameters(currentAnimator);
        currentAnimator.speed = 0;
        currentAnimator.Play(stateHash, 0, Mathf.Clamp01(idlePoseNormalizedTime));
        currentAnimator.Update(0);
    }

    private bool ApplyIdleClipPose()
    {
        AnimationClip targetClip = idlePoseClip != null ? idlePoseClip : attackAnimationClip;
        if(targetClip == null) return false;
        if(PrepareClipPlayable(targetClip) == false) return false;

        currentClipPlayable.SetSpeed(0);
        currentClipPlayable.SetTime(targetClip.length * Mathf.Clamp01(idlePoseNormalizedTime));
        animationGraph.Play();
        animationGraph.Evaluate(0);
        return true;
    }

    private void StartReturnToIdlePose()
    {
        StopReturnToIdlePose();

        if(useCachedDefaultPoseWhenIdle && HasCachedDefaultPose())
        {
            returnToIdleCoroutine = StartCoroutine(OnReturnToCachedDefaultPose());
            return;
        }

        AnimationClip targetClip = idlePoseClip != null ? idlePoseClip : attackAnimationClip;
        if(targetClip != null && animationGraph.IsValid())
        {
            returnToIdleCoroutine = StartCoroutine(OnReturnToIdlePose(targetClip));
            return;
        }

        ApplyIdlePose();
    }

    private void StopReturnToIdlePose()
    {
        if(returnToIdleCoroutine != null)
        {
            StopCoroutine(returnToIdleCoroutine);
            returnToIdleCoroutine = null;
        }

        isReturningToIdlePose = false;
    }

    private IEnumerator OnReturnToCachedDefaultPose()
    {
        isReturningToIdlePose = true;
        StopClipPlayback();

        TransformPose[] startPose = CaptureCurrentTransformPose();
        float duration = Mathf.Max(0.01f, returnToIdleDuration);
        float elapsedTime = 0;

        while(elapsedTime < duration)
        {
            elapsedTime += Time.deltaTime;
            float percent = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsedTime / duration));
            BlendTransformPose(startPose, defaultTransformPose, percent);
            yield return null;
        }

        ApplyCachedDefaultPose();
        isReturningToIdlePose = false;
        returnToIdleCoroutine = null;
    }

    private IEnumerator OnReturnToIdlePose(AnimationClip targetClip)
    {
        isReturningToIdlePose = true;

        if(PrepareClipPlayable(targetClip) == false)
        {
            isReturningToIdlePose = false;
            returnToIdleCoroutine = null;
            ApplyIdlePose();
            yield break;
        }

        currentClipPlayable.SetSpeed(0);

        double startTime = currentClipPlayable.GetTime();
        double targetTime = targetClip.length * Mathf.Clamp01(idlePoseNormalizedTime);
        float duration = Mathf.Max(0.01f, returnToIdleDuration);
        float elapsedTime = 0;

        while(elapsedTime < duration)
        {
            elapsedTime += Time.deltaTime;
            float percent = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsedTime / duration));
            currentClipPlayable.SetTime(Mathf.Lerp((float)startTime, (float)targetTime, percent));
            animationGraph.Evaluate(0);
            yield return null;
        }

        currentClipPlayable.SetTime(targetTime);
        currentClipPlayable.SetSpeed(0);
        animationGraph.Evaluate(0);

        isReturningToIdlePose = false;
        returnToIdleCoroutine = null;
    }

    private void ResetMovementParameters(Animator currentAnimator)
    {
        AnimatorControllerParameter[] parameters = currentAnimator.parameters;
        for(int i = 0; i < parameters.Length; i++)
        {
            AnimatorControllerParameter parameter = parameters[i];
            if(parameter.type == AnimatorControllerParameterType.Bool
                && (parameter.name == "Walk"
                    || parameter.name == "Run"
                    || parameter.name == "IsWalk"
                    || parameter.name == "IsRun"))
            {
                currentAnimator.SetBool(parameter.name, false);
            }
            else if(parameter.type == AnimatorControllerParameterType.Float
                && parameter.name == "movementSpeed")
            {
                currentAnimator.SetFloat(parameter.name, 0);
            }
        }
    }

    private void SetAnimatorSpeed(float speed)
    {
        Animator currentAnimator = Animator;
        if(currentAnimator != null)
        {
            currentAnimator.speed = speed;
        }
    }

    private void StopClipPlayback()
    {
        if(currentClipPlayable.IsValid())
        {
            currentClipPlayable.SetSpeed(0);
        }

        if(animationGraph.IsValid())
        {
            animationGraph.Stop();
        }
    }

    private void CreateAnimationGraph()
    {
        if(Animator == null) return;
        if(animationGraph.IsValid()) return;

        animationGraph = PlayableGraph.Create($"{name}_KnifeAnimationGraph");
        animationGraph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        animationOutput = AnimationPlayableOutput.Create(
            animationGraph,
            "KnifeAnimation",
            Animator);
    }

    private bool PrepareClipPlayable(AnimationClip clip)
    {
        if(clip == null) return false;

        CreateAnimationGraph();
        if(animationGraph.IsValid() == false) return false;

        if(currentClipPlayable.IsValid() && currentPlayableClip == clip)
        {
            return true;
        }

        if(currentClipPlayable.IsValid())
        {
            currentClipPlayable.Destroy();
        }

        currentClipPlayable = AnimationClipPlayable.Create(animationGraph, clip);
        currentClipPlayable.SetApplyFootIK(false);
        currentClipPlayable.SetSpeed(0);
        currentPlayableClip = clip;
        animationOutput.SetSourcePlayable(currentClipPlayable);
        return true;
    }

    private void DestroyAnimationGraph()
    {
        if(animationGraph.IsValid())
        {
            animationGraph.Destroy();
        }

        currentPlayableClip = null;
    }

    private void CreateWeaponModel()
    {
        if(weaponModelRoot != null) return;
        if(weaponModelPrefab == null) return;

        GameObject modelInstance = Instantiate(weaponModelPrefab, transform);
        modelInstance.name = string.IsNullOrWhiteSpace(modelInstanceName)
            ? "arms_combatKnife"
            : modelInstanceName;

        weaponModelRoot = modelInstance.transform;
        weaponModelRoot.localPosition = modelLocalPosition;
        weaponModelRoot.localRotation = Quaternion.Euler(modelLocalEulerAngles);
        weaponModelRoot.localScale = modelLocalScale;

        SetLayerRecursively(modelInstance, gameObject.layer);
        ConfigureAnimationEventReceiver(modelInstance);
        ConfigureKnifeArmsModel(modelInstance);
    }

    private void CacheDefaultTransformPose()
    {
        if(weaponModelRoot == null) return;

        Transform[] transforms = weaponModelRoot.GetComponentsInChildren<Transform>(true);
        defaultTransformPose = new TransformPose[transforms.Length];

        for(int i = 0; i < transforms.Length; i++)
        {
            Transform currentTransform = transforms[i];
            defaultTransformPose[i] = new TransformPose
            {
                transform = currentTransform,
                localPosition = currentTransform.localPosition,
                localRotation = currentTransform.localRotation,
                localScale = currentTransform.localScale
            };
        }
    }

    private bool HasCachedDefaultPose()
    {
        return defaultTransformPose != null && defaultTransformPose.Length > 0;
    }

    private TransformPose[] CaptureCurrentTransformPose()
    {
        if(HasCachedDefaultPose() == false) return null;

        TransformPose[] pose = new TransformPose[defaultTransformPose.Length];
        for(int i = 0; i < defaultTransformPose.Length; i++)
        {
            Transform currentTransform = defaultTransformPose[i].transform;
            if(currentTransform == null) continue;

            pose[i] = new TransformPose
            {
                transform = currentTransform,
                localPosition = currentTransform.localPosition,
                localRotation = currentTransform.localRotation,
                localScale = currentTransform.localScale
            };
        }

        return pose;
    }

    private void BlendTransformPose(
        TransformPose[] startPose,
        TransformPose[] targetPose,
        float percent)
    {
        if(startPose == null || targetPose == null) return;

        int poseCount = Mathf.Min(startPose.Length, targetPose.Length);
        for(int i = 0; i < poseCount; i++)
        {
            Transform currentTransform = targetPose[i].transform;
            if(currentTransform == null) continue;

            currentTransform.localPosition = Vector3.Lerp(
                startPose[i].localPosition,
                targetPose[i].localPosition,
                percent);
            currentTransform.localRotation = Quaternion.Slerp(
                startPose[i].localRotation,
                targetPose[i].localRotation,
                percent);
            currentTransform.localScale = Vector3.Lerp(
                startPose[i].localScale,
                targetPose[i].localScale,
                percent);
        }
    }

    private void ApplyCachedDefaultPose()
    {
        if(HasCachedDefaultPose() == false) return;

        for(int i = 0; i < defaultTransformPose.Length; i++)
        {
            Transform currentTransform = defaultTransformPose[i].transform;
            if(currentTransform == null) continue;

            currentTransform.localPosition = defaultTransformPose[i].localPosition;
            currentTransform.localRotation = defaultTransformPose[i].localRotation;
            currentTransform.localScale = defaultTransformPose[i].localScale;
        }
    }

    private void ConfigureAnimationEventReceiver(GameObject modelInstance)
    {
        Animator modelAnimator = modelInstance.GetComponentInChildren<Animator>(true);
        if(modelAnimator == null) return;

        WeaponKnifeAnimationEventReceiver eventReceiver =
            modelAnimator.GetComponent<WeaponKnifeAnimationEventReceiver>();
        if(eventReceiver == null)
        {
            eventReceiver = modelAnimator.gameObject.AddComponent<WeaponKnifeAnimationEventReceiver>();
        }

        eventReceiver.Setup(this);
    }

    private void ConfigureKnifeArmsModel(GameObject modelInstance)
    {
        if(modelInstance == null) return;

        Camera[] cameras = modelInstance.GetComponentsInChildren<Camera>(true);
        for(int i = 0; i < cameras.Length; i++)
        {
            cameras[i].enabled = false;
        }

        AudioListener[] audioListeners = modelInstance.GetComponentsInChildren<AudioListener>(true);
        for(int i = 0; i < audioListeners.Length; i++)
        {
            audioListeners[i].enabled = false;
        }

        if(hideGunAndMagazineRenderers == false) return;

        Renderer[] renderers = modelInstance.GetComponentsInChildren<Renderer>(true);
        for(int i = 0; i < renderers.Length; i++)
        {
            string path = GetHierarchyPath(renderers[i].transform, modelInstance.transform);
            string rendererName = renderers[i].name.ToLowerInvariant();
            bool isKnifePart = ContainsAny(path, "knife");
            bool isArmPart = ContainsAny(path, "arm", "hand", "finger", "thumb");
            bool isGunPart = ContainsAny(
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
                "trigger");

            renderers[i].enabled = isKnifePart || (isArmPart && isGunPart == false);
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

    private void ResolveKnifeCollider()
    {
        if(knifeCollider == null)
        {
            knifeCollider = GetComponentInChildren<WeaponKnifeCollider>(true);
        }

        if(knifeCollider == null && createColliderWhenMissing)
        {
            knifeCollider = CreateDefaultKnifeCollider();
        }
    }

    private WeaponKnifeCollider CreateDefaultKnifeCollider()
    {
        GameObject colliderObject = new GameObject("KnifeCollider");
        colliderObject.transform.SetParent(transform, false);
        colliderObject.transform.localPosition = defaultColliderLocalPosition;
        colliderObject.transform.localRotation = Quaternion.identity;
        colliderObject.transform.localScale = Vector3.one;
        colliderObject.layer = gameObject.layer;

        BoxCollider boxCollider = colliderObject.AddComponent<BoxCollider>();
        boxCollider.isTrigger = true;
        boxCollider.size = defaultColliderSize;

        Rigidbody rigidbody = colliderObject.AddComponent<Rigidbody>();
        rigidbody.isKinematic = true;
        rigidbody.useGravity = false;

        return colliderObject.AddComponent<WeaponKnifeCollider>();
    }

    private void PlayStabMotion()
    {
        if(weaponModelRoot == null) return;

        if(stabMotionCoroutine != null)
        {
            StopCoroutine(stabMotionCoroutine);
            ResetModelPose();
        }

        stabMotionCoroutine = StartCoroutine(OnStabMotion());
    }

    private IEnumerator OnStabMotion()
    {
        float forwardDuration = Mathf.Max(0.01f, stabForwardDuration);
        float returnDuration = Mathf.Max(0.01f, stabReturnDuration);
        Vector3 stabPosition = modelDefaultLocalPosition + stabPositionOffset;
        Quaternion stabRotation = modelDefaultLocalRotation * Quaternion.Euler(stabEulerOffset);

        float elapsedTime = 0;
        while(elapsedTime < forwardDuration)
        {
            elapsedTime += Time.deltaTime;
            float percent = Mathf.Clamp01(elapsedTime / forwardDuration);
            weaponModelRoot.localPosition = Vector3.Lerp(
                modelDefaultLocalPosition,
                stabPosition,
                percent);
            weaponModelRoot.localRotation = Quaternion.Slerp(
                modelDefaultLocalRotation,
                stabRotation,
                percent);

            yield return null;
        }

        elapsedTime = 0;
        while(elapsedTime < returnDuration)
        {
            elapsedTime += Time.deltaTime;
            float percent = Mathf.Clamp01(elapsedTime / returnDuration);
            weaponModelRoot.localPosition = Vector3.Lerp(
                stabPosition,
                modelDefaultLocalPosition,
                percent);
            weaponModelRoot.localRotation = Quaternion.Slerp(
                stabRotation,
                modelDefaultLocalRotation,
                percent);

            yield return null;
        }

        ResetModelPose();
        stabMotionCoroutine = null;
    }

    private void CacheModelDefaultPose()
    {
        if(weaponModelRoot == null) return;

        modelDefaultLocalPosition = weaponModelRoot.localPosition;
        modelDefaultLocalRotation = weaponModelRoot.localRotation;
    }

    private void ResetModelPose()
    {
        if(weaponModelRoot == null) return;

        weaponModelRoot.localPosition = modelDefaultLocalPosition;
        weaponModelRoot.localRotation = modelDefaultLocalRotation;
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
        attackDuration = Mathf.Max(0.01f, attackDuration);
        colliderStartDelay = Mathf.Clamp(colliderStartDelay, 0, attackDuration);
        modelLocalScale = new Vector3(
            Mathf.Max(0.01f, modelLocalScale.x),
            Mathf.Max(0.01f, modelLocalScale.y),
            Mathf.Max(0.01f, modelLocalScale.z));
        defaultColliderSize = new Vector3(
            Mathf.Max(0.01f, defaultColliderSize.x),
            Mathf.Max(0.01f, defaultColliderSize.y),
            Mathf.Max(0.01f, defaultColliderSize.z));
        stabForwardDuration = Mathf.Max(0.01f, stabForwardDuration);
        stabReturnDuration = Mathf.Max(0.01f, stabReturnDuration);
        idlePoseNormalizedTime = Mathf.Clamp01(idlePoseNormalizedTime);
        returnToIdleDuration = Mathf.Max(0.01f, returnToIdleDuration);
    }
}

public class WeaponKnifeAnimationEventReceiver : MonoBehaviour
{
    private WeaponKnife weaponKnife;

    public void Setup(WeaponKnife owner)
    {
        weaponKnife = owner;
    }

    private void Awake()
    {
        ResolveOwner();
    }

    public void StartWeaponKnifeCollider()
    {
        ResolveOwner();

        if(weaponKnife != null)
        {
            weaponKnife.StartWeaponKnifeCollider();
        }
    }

    private void ResolveOwner()
    {
        if(weaponKnife == null)
        {
            weaponKnife = GetComponentInParent<WeaponKnife>();
        }
    }
}
