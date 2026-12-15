using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerController : MonoBehaviour
{
    [Header("Input keyCodes")]
    [SerializeField]
    private KeyCode KeyCodeRun = KeyCode.LeftShift; // 달리기 키
    [SerializeField]
    private KeyCode keyCodeJump = KeyCode.Space;    // 점프 키
    [SerializeField]
    private KeyCode keyCodeReload = KeyCode.R;      // 재장전 키

    [Header("Audio Clips")]
    [SerializeField]
    private AudioClip audioClipWalk;    // 걷기 사운드
    [SerializeField]
    private AudioClip audioClipRun;     // 달리기 사운드


    private RotateToMouse rotateToMouse;            // 마우스 이동에 따른 카메라 회전
    private MovementCharacterController movement;   // 키보드 입력 기반 플레이어 이동과 점프
    private Status status;                          // 이동 속도 등 플레이어 상태
    private AudioSource audioSource;                // 사운드 재생 컴포넌트
    private WeaponBase currentWeapon;               // 현재 무기 공격 제어
    private float currentMoveAnimationSpeed;

    private void Awake()
    {
        // 마우스 커서를 숨기고 화면 중앙에 고정한다.
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;

        rotateToMouse=GetComponent<RotateToMouse>();
        movement=GetComponent<MovementCharacterController>();
        status=GetComponent<Status>();
        audioSource=GetComponent<AudioSource>();
        currentWeapon=GetComponentInChildren<WeaponBase>();
    }

    private void Update()
    {
        UpdateRotate();
        UpdateMove();
        UpdateJump();
        UpdateWeaponAction();
    }

    private void UpdateRotate()
    {
        float mouseX = Input.GetAxis("Mouse X");
        float mouseY = Input.GetAxis("Mouse Y");

        rotateToMouse.UpdateRotate(mouseX, mouseY);
    }

    private void UpdateMove()
    {
        float x = Input.GetAxisRaw("Horizontal");
        float z = Input.GetAxisRaw("Vertical");

        // 이동 중이면 걷기 또는 달리기 상태를 적용한다.
        if(x != 0 || z != 0)
        {
            bool isRun = false;

            // 앞으로 이동할 때만 달리기를 허용한다.
            if (z > 0) isRun = Input.GetKey(KeyCodeRun);

            movement.MoveSpeed = isRun == true ? status.RunSpeed : status.WalkSpeed;
            currentMoveAnimationSpeed = isRun == true ? 1 : 0.5f;
            audioSource.clip = isRun == true ? audioClipRun : audioClipWalk;

            // 이동 사운드가 이미 재생 중이면 다시 재생하지 않는다.
            if(audioSource.isPlaying == false)
            {
                audioSource.loop = true;
                audioSource.Play();
            }
        }
        // 제자리 상태일 때
        else
        {
            movement.MoveSpeed = 0;
            currentMoveAnimationSpeed = 0;

            // 이동 사운드가 재생 중이면 정지한다.
            if(audioSource.isPlaying == true)
            {
                audioSource.Stop();
            }
        }

        currentWeapon?.SetMoveSpeed(currentMoveAnimationSpeed);
        movement.MoveTo(new Vector3(x, 0, z));
    }

    private void UpdateJump()
    {
        if(Input.GetKeyDown(keyCodeJump))
        {
            movement.Jump();
        }
    }

    private void UpdateWeaponAction()
    {
        if(currentWeapon == null) return;

        if(Input.GetMouseButtonDown(0))
        {
            currentWeapon.StartWeaponAction();
        }
        else if(Input.GetMouseButtonUp(0))
        {
            currentWeapon.StopWeaponAction();
        }

        if (Input.GetMouseButtonDown(1))
        {
            currentWeapon.StartWeaponAction(1);
        }
        else if (Input.GetMouseButtonUp(1))
        {
            currentWeapon.StopWeaponAction(1);
        }

        if (Input.GetKeyDown(keyCodeReload))
        {
            currentWeapon.StartReload();
        }
    }

    public void SwitchingWeapon(WeaponBase newWeapon)
    {
        currentWeapon = newWeapon;
        currentWeapon?.SetMoveSpeed(currentMoveAnimationSpeed);
    }
}
