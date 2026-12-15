using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UI;

public class WeaponAssultRifle : WeaponBase
{
    [Header("Fire Effects")]
    [SerializeField]
    private GameObject muzzleFlashEffect;      // 총구 화염 이펙트

    [Header("Spawn Points")]
    [SerializeField]
    private Transform casingSpawnPoint;         // 탄피 생성 위치
    [SerializeField]
    private Transform bulletSpawnPoint;         // 탄환 발사 위치

    [Header("Audio Clips")]
    [SerializeField]
    private AudioClip audioClipTakeOutWeapon; // 무기 장착 사운드
    [SerializeField]
    private AudioClip audioClipFire;          // 발사 사운드
    [SerializeField]
    private AudioClip audioClipReload;        // 장전 사운드

    [Header("Damage")]
    [SerializeField]
    private int attackDamage = 25;          // Raycast가 IDamageable 대상을 맞혔을 때 줄 피해량

    [Header("Aim UI")]
    [SerializeField]
    private Image imageAim;                 // 기본/조준 모드에 따라 Aim UI를 활성화 또는 비활성화한다.

    private float lastAttackTime = 0;       // 마지막 공격 시간
    private bool isReload = false;          // 장전 중 여부
    private bool isAttack = false;          // 공격 중 여부
    private bool isModeChange = false;      // 조준 모드 전환 중 여부
    private float defaultModeFOV = 60;      // 기본 모드 카메라 FOV
    private float aimModeFov = 30;          // 조준 모드 카메라 FOV

    private AudioSource audioSource;            // 사운드 재생 컴포넌트
    private PlayerAnimatorController animator;  // 애니메이션 재생 제어
    private CasingMemoryPool casingMemoryPool;  // 탄피 풀링 관리
    private ImpactMemoryPool impactMemoryPool;  // 피격 이펙트 풀링 관리
    private Camera mainCamera;                  // Raycast 기준 카메라

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        animator = GetComponentInParent<PlayerAnimatorController>();
        casingMemoryPool = GetComponent<CasingMemoryPool>();
        impactMemoryPool = GetComponent<ImpactMemoryPool>();
        mainCamera = Camera.main;

        Setup();
    }

    private void OnEnable()
    {
        // 무기 장착 사운드를 재생한다.
        PlaySound(audioClipTakeOutWeapon);
        // 총구 화염 이펙트를 비활성화한다.
        muzzleFlashEffect.SetActive(false);

        NotifyWeaponState();

        ResetVariables();
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        ResetVariables();

        if(muzzleFlashEffect != null)
        {
            muzzleFlashEffect.SetActive(false);
        }

        if(audioSource != null)
        {
            audioSource.Stop();
        }

        if(animator != null)
        {
            animator.AimModeIs = false;
        }

        if(mainCamera != null)
        {
            mainCamera.fieldOfView = defaultModeFOV;
        }

        if(imageAim != null)
        {
            imageAim.enabled = true;
        }
    }

    public override void StartWeaponAction(int type=0)
    {
        // 장전 중에는 무기 액션을 실행하지 않는다.
        if (isReload == true) return;

        // 모드 전환 중에는 무기 액션을 실행하지 않는다.
        if (isModeChange == true) return;

        // 마우스 왼쪽 버튼: 공격
        if(type==0)
        {
            // 자동 공격
            if(weaponSetting.isAutomaticAttack==true)
            {
                isAttack = true;
                StartCoroutine("OnAttackLoop");
            }
            // 단발 공격
            else
            {
                OnAttack();
            }
        }
        // 마우스 오른쪽 버튼: 조준 모드 전환
        else
        {
            // 공격 중에는 조준 모드를 전환하지 않는다.
            if (isAttack == true) return;
            StartCoroutine("OnModeChange");
        }
    }

    public override void StopWeaponAction(int type=0)
    {
        // 마우스 왼쪽 버튼: 공격 중지
        if(type==0)
        {
            isAttack=false;
            StopCoroutine("OnAttackLoop");
        }
        else
        {
            if (isModeChange == true) return;
            StartCoroutine("OnModeChange");
        }
    }

    public override void StartReload()
    {
        // 장전 중이거나 탄창이 없으면 장전할 수 없다.
        if (isReload == true || weaponSetting.currentMagazine <= 0) return;

        // 공격 중 장전을 시도하면 공격을 먼저 중지한다.
        StopWeaponAction();

        StartCoroutine("OnReload");
    }

    private IEnumerator OnAttackLoop()
    {
        while (true)
        {
            OnAttack();

            yield return null;
        }
    }

    public void OnAttack()
    {
        if(Time.time - lastAttackTime > weaponSetting.attackRate )
        {
            // 달리는 중에는 공격할 수 없다.
            if( animator.MoveSpeed > 0.5f )
            {
                return;
            }

            // 공격 주기 제한을 위해 마지막 공격 시간을 갱신한다.
            lastAttackTime = Time.time;

            // 탄약이 없으면 공격할 수 없다.
            if(weaponSetting.currentAmmo <= 0)
            {
                return;
            }
            // 공격 시 현재 탄약을 1 감소시킨다.
            weaponSetting.currentAmmo--;
            onAmmoEvent.Invoke(weaponSetting.currentAmmo, weaponSetting.maxAmmo);

            // 현재 모드에 맞는 발사 애니메이션을 재생한다.
            // animator.Play("Fire",-1.0);
            string animation = animator.AimModeIs == true ? "AimFire" : "Fire";
            animator.Play(animation, -1,0);

            // 기본 모드에서만 총구 화염 이펙트를 재생한다.
            if(animator.AimModeIs == false) StartCoroutine("OnMuzzleFlashEffect");

            // 발사 사운드를 재생한다.
            PlaySound(audioClipFire);
            // 탄피를 생성한다.
            casingMemoryPool.SpawnCasing(casingSpawnPoint.position, transform.right);

            // Raycast로 피격 위치를 계산하고 이펙트를 생성한다.
            TwoStepRaycast();
        }
    }

    private IEnumerator OnMuzzleFlashEffect()
    {
        muzzleFlashEffect.SetActive(true);

        yield return new WaitForSeconds(weaponSetting.attackRate * 0.3f);

        muzzleFlashEffect.SetActive(false);
    }

    private IEnumerator OnReload()
    {
        isReload= true;

        // 장전 애니메이션과 장전 사운드를 재생한다.
        animator.OnReload();
        PlaySound(audioClipReload);

        while(true)
        {
            // 사운드 재생이 끝나고 기본 또는 조준 대기 상태로 돌아오면 장전 완료로 처리한다.
            if(audioSource.isPlaying==false&&(animator.CurrentAnimationIs("Movement")||animator.CurrentAnimationIs("aim_fire_pose@assault_rifle_01")))
            {
                isReload = false;

                // 탄창을 1개 소모하고 UI를 갱신한다.
                weaponSetting.currentMagazine--;
                onMagazineEvent.Invoke(weaponSetting.currentMagazine);

                // 탄약을 최대로 채우고 UI를 갱신한다.
                weaponSetting.currentAmmo = weaponSetting.maxAmmo;
                onAmmoEvent.Invoke(weaponSetting.currentAmmo, weaponSetting.maxAmmo);

                yield break;
            }

            yield return null;
        }
    }

    private void TwoStepRaycast()
    {
        Ray ray;
        RaycastHit hit;
        Vector3 targetPoint = Vector3.zero;

        // 화면 중앙 좌표를 기준으로 Raycast를 실행한다.
        ray = mainCamera.ViewportPointToRay(Vector2.one * 0.5f);
        // 사거리 안에 충돌 지점이 있으면 그 위치를 목표 지점으로 사용한다.
        if(Physics.Raycast(ray,out hit,weaponSetting.attackDistance))
        {
            targetPoint = hit.point;
        }
        // 충돌 지점이 없으면 최대 사거리 위치를 목표 지점으로 사용한다.
        else
        {
            targetPoint = ray.origin + ray.direction * weaponSetting.attackDistance;
        }
        Debug.DrawRay(ray.origin, ray.direction * weaponSetting.attackDistance, Color.red);

        // 카메라 기준 목표 지점을 총구 기준 방향으로 변환해 다시 Raycast한다.
        Vector3 attackDirection = (targetPoint - bulletSpawnPoint.position).normalized;
        if (Physics.Raycast(bulletSpawnPoint.position, attackDirection, out hit, weaponSetting.attackDistance))
        {
            IDamageable damageable = FindDamageableTarget(hit);
            if(damageable != null)
            {
                damageable.TakeDamage(attackDamage);
                impactMemoryPool.OnSpawnImpact(ImpactType.Normal, hit.point, Quaternion.LookRotation(hit.normal));
            }
            else
            {
                impactMemoryPool.SpawnImpact(hit);
            }
        }
        Debug.DrawRay(bulletSpawnPoint.position, attackDirection * weaponSetting.attackDistance, Color.blue);
    }

    private IDamageable FindDamageableTarget(RaycastHit hit)
    {
        if(hit.collider == null) return null;

        MonoBehaviour[] behaviours = hit.collider.GetComponentsInParent<MonoBehaviour>();
        for(int i=0;i<behaviours.Length;i++)
        {
            if(behaviours[i] is IDamageable damageable)
            {
                return damageable;
            }
        }

        return null;
    }

    private IEnumerator OnModeChange()
    {
        float current = 0;
        float percent = 0;
        float time = 0.35f;

        animator.AimModeIs = !animator.AimModeIs;
        imageAim.enabled = !imageAim.enabled;

        float start = mainCamera.fieldOfView;
        float end = animator.AimModeIs == true ? aimModeFov : defaultModeFOV;

        isModeChange = true;

        while(percent<1)
        {
            current += Time.deltaTime;
            percent = current / time;

            // 모드에 맞게 시야각을 보간한다.
            mainCamera.fieldOfView = Mathf.Lerp(start, end, percent);

            yield return null;
        }

        isModeChange = false;
    }

    private void ResetVariables()
    {
        isReload = false;
        isAttack = false;
        isModeChange = false;
    }

    private void PlaySound(AudioClip clip)
    {
        audioSource.Stop();         // 이전에 재생 중인 사운드를 중지한다.
        audioSource.clip = clip;    // 새 사운드 클립으로 교체한다.
        audioSource.Play();          // 사운드를 재생한다.

    }

    private void OnValidate()
    {
        attackDamage = Mathf.Max(0, attackDamage);
    }
}
