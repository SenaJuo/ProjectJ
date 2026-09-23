using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
namespace ProjectJ
{
    [DefaultExecutionOrder(-100)]
    // Player.cs(점프/애니메이션 판단)보다 항상 먼저 실행되도록 순서를 고정
    // (그래야 이번 프레임에 새로 세팅한 JustJumped/IsRunning 값을 Player.cs가 그대로 읽음)
    public class PlayerController : MonoBehaviour
    {
        public Transform cameraTransform;
        // Transform값은 카메라 움직임에 따라 달라지므로,해당 값을 카메라에 넘겨주기 위한
        // CameraTransform 변수 선언

        public CharacterController characterController;
        // CharacterController에 3D 오브젝트를 적용하기 위한 characterController 변수 선언

        public float moveSpeed = 5f;
        // 이동 속도(걷기)
        public float sprintSpeed = 10f;
        // Shift를 누르고 있을 때 도달하는 최대 달리기 속도
        public float sprintAcceleration = 10f;
        // 걷기 속도에서 sprintSpeed까지 가속되는 속도(단위/초^2)
        public float jumpSpeed = 5f;
        // 점프 속도
        public float rotationSpeed = 12f;
        // 이동 입력 방향으로 캐릭터가 회전하는 속도
        public float gravity = -15f;
        // 중력
        public float yVelocity = 0;
        // Y축 움직임

        private float currentMoveSpeed = 0f;

        public bool IsRunning { get; private set; }
        // Shift + 이동 입력이 함께 있을 때 true (점프 모션 선택에 사용)

        public bool JustJumped { get; private set; }
        // 이번 프레임에 실제로 점프가 시작됐는지. isGrounded는 점프 직후 같은 프레임에
        // false로 바뀌어버려서 Player.cs가 나중에 isGrounded로 재판단하면 놓치기 때문에,
        // 점프를 실행하는 바로 그 순간에 별도 플래그로 남겨둔다.

        public float MoveBlend { get; private set; }
        // 애니메이터 Blend Tree용 값: 0=Idle, 1=Walking, 2=Running(sprintSpeed 도달 시)

        // [추가] 락온 중인지 확인용.
        // 아래 Move()의 캐릭터 회전과 LockOnSystem의 캐릭터 회전이 둘 다 매 프레임
        // transform.rotation을 덮어써서 서로 싸우고 있었다. 락온 중에는 회전 주체를
        // LockOnSystem 하나로 넘긴다.
        private LockOnSystem lockOnSystem = null;

        // [추가] 공격 경직 판단용.
        private PlayerAnimation playerAnimation = null;

        void Awake()
        {
            lockOnSystem = GetComponent<LockOnSystem>();
            playerAnimation = GetComponentInChildren<PlayerAnimation>();
        }

        void Update()
        {
            Move();
        }

        void Move()
        {
            float h = Input.GetAxis("Horizontal");
            float v = Input.GetAxis("Vertical");

            // [추가] 공격 중에는 이동 입력을 막는다 (공격 경직).
            // 명조를 포함한 액션게임의 기본 규칙이다. 이게 없으면
            // 공격하면서 뒤로 걸어갈 수 있고, 그 와중에 소프트 락온이 캐릭터를
            // 적 쪽으로 돌리기까지 해서 화면이 정신없이 흔들린다.
            // 중력/점프 처리는 아래에서 그대로 돌아가므로 공중에서 떠 있지는 않는다.
            if (playerAnimation != null && playerAnimation.IsAttacking)
            {
                h = 0f;
                v = 0f;
            }

            float inputMagnitude = Mathf.Clamp01(new Vector2(h, v).magnitude);

            bool sprintHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) || Input.GetMouseButton(1);
            IsRunning = sprintHeld && inputMagnitude > 0.1f;

            float targetMoveSpeed = inputMagnitude <= 0.1f ? 0f : (IsRunning ? sprintSpeed : moveSpeed);
            currentMoveSpeed = Mathf.MoveTowards(currentMoveSpeed, targetMoveSpeed, sprintAcceleration * Time.deltaTime);
            // 가속(걷기->달리기)뿐 아니라 감속(달리기->걷기->정지)도 같은 속도로 부드럽게 변하도록 처리
            // (Shift를 뗐을 때 애니메이션이 뚝 끊기듯 바뀌는 문제 해결)

            if (currentMoveSpeed <= 0.05f)
            {
                MoveBlend = 0f;
            }
            else if (currentMoveSpeed <= moveSpeed)
            {
                MoveBlend = Mathf.InverseLerp(0f, moveSpeed, currentMoveSpeed);
            }
            else
            {
                MoveBlend = 1f + Mathf.InverseLerp(moveSpeed, sprintSpeed, currentMoveSpeed);
            }

            Vector3 moveDirection = new Vector3(h, 0, v);
            moveDirection = moveDirection.normalized;
            // (x축, y축, z축 = h 변수, 0, v 변수) 에서 읽어온 값을 Vector3으로 만듦
            // 해당 값을 Vector3 형식의 moveDirection 값으로 넘긴다.

            moveDirection = cameraTransform.TransformDirection(moveDirection);
            // moveDirection 값은 카메라 위치

            // [변경] LockOnSystem이 캐릭터 회전을 쥐고 있는 동안엔 손을 뗀다.
            // 해당 구간은 두 가지다.
            //   1) 하드 락온 중 (계속 적을 바라봄)
            //   2) 소프트 락온이 공격 순간 타겟 쪽으로 돌리는 짧은 순간
            // 이때 같이 회전시키면 서로 덮어쓰면서 방향키를 누를 때마다
            // 카메라까지 휘청이는 되먹임이 생긴다.
            //   이동 방향은 카메라 기준 -> 카메라는 CameraTarget 기준 -> CameraTarget은 Player 자식
            //   -> Player를 회전시키면 다시 이동 방향이 바뀜 (무한 루프)
            bool rotationSuppressed = lockOnSystem != null && lockOnSystem.SuppressMovementRotation;

            if (!rotationSuppressed && inputMagnitude > 0.1f)
            {
                Vector3 facingDirection = new Vector3(moveDirection.x, 0f, moveDirection.z);
                if (facingDirection.sqrMagnitude > 0.0001f)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(facingDirection);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
                }
            }
            // 카메라가 바라보는(=이동하려는) 방향으로 캐릭터 몸통을 부드럽게 회전

            moveDirection *= currentMoveSpeed;
            // 최종적인 moveDirection 값은 moveDirection * currentMoveSpeed(걷기/달리기 가속 반영) 값을 서로 곱한 것.

                JustJumped = false;
                if (characterController.isGrounded)
                // 만약, characterController가 땅에 붙어있다면
                {
                    yVelocity = -2f;
                    // y축 움직임 값을 0이 아닌 약한 음수로 유지해서
                    // 프레임레이트가 높아져도 minMoveDistance 이하로 떨어져 Move()가
                    // 무시되는 일이 없도록 함 (isGrounded가 항상 갱신되게)
                    if (Input.GetKeyDown(KeyCode.Space))
                    // 스페이스 바 키를 통해 점프를 실시하고,
                    {
                        yVelocity = jumpSpeed;
                        // 사용자가 설정한 jumpSpeed 값을 yVelocity 값으로 넘겨서 처리한다.
                        JustJumped = true;
                    }
                }

            yVelocity += (gravity * Time.deltaTime);
           // yVelocity 값은 yVelocity + (중력값 * Time.deltaTime)

           moveDirection.y = yVelocity;
           // 계산한 yVelocity 값을 moveDirection.y (Y축 움직임 방향) 로 넘겨준다.

           characterController.Move(moveDirection * Time.deltaTime);
           // 최종적으로 characterController의 움직임은 방향 * Time.deltaTime 값
        }

        public float GetMoveSpeed()
        {
            return moveSpeed;
        }
    }
 }

