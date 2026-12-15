using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CharacterController))] // 이 스크립트가 붙은 오브젝트에 CharacterController가 없으면 자동으로 추가한다.

public class MovementCharacterController : MonoBehaviour
{
    [SerializeField]
    private float moveSpeed;    // 이동 속도
    private Vector3 moveForce;  // 이동 힘. x, z는 이동에 사용하고 y는 점프와 중력에 사용한다.

    [SerializeField]
    private float jumpForce;    // 점프 힘
    [SerializeField]
    private float gravity;      // 중력 값

    public float MoveSpeed
    {
        set => moveSpeed = Mathf.Max(value, 0);
        get => moveSpeed;
    }

    private CharacterController characterController;    // 플레이어 이동 제어 컴포넌트

    private void Awake()
    {
        characterController=GetComponent<CharacterController>();
    }

    private void Update()
    {
        // 공중에 있으면 중력만큼 y축 이동 속도를 누적한다.
        if (!characterController.isGrounded)
        {
            moveForce.y += gravity * Time.deltaTime;
        }

        // 1초 기준 moveForce 속도로 이동한다.
        characterController.Move(moveForce * Time.deltaTime);
    }

    public void MoveTo(Vector3 direction)
    {
        // 입력 방향을 캐릭터 회전 기준 방향으로 변환한다.
        direction = transform.rotation * new Vector3(direction.x, 0, direction.z);

        // 이동 방향에 현재 속도를 곱한다.
        moveForce = new Vector3(direction.x * moveSpeed, moveForce.y, direction.z * moveSpeed);
    }

    public void Jump()
    {
        // 플레이어가 바닥에 있을 때만 점프한다.
        if (characterController.isGrounded)
        {
            moveForce.y = jumpForce;
        }
    }
}
