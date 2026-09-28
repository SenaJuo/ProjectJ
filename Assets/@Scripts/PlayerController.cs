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
        // [변경] 5 -> 7.4
        // 5는 캐릭터 키의 46%밖에 못 뛰는 낮은 점프였고, 체공이 0.67초뿐이라
        // 1.9초짜리 점프 클립을 2배속 이상으로 욱여넣어야 했다.
        // 7.4면 자기 키만큼(101%) 뛰고 체공이 0.99초라, 배속이 1.64로 내려가
        // 원본 모션에 훨씬 가까워진다.
        //   높이   = jumpSpeed^2 / (2 * gravity)
        //   체공시간 = 2 * jumpSpeed / gravity
        public float jumpSpeed = 7.4f;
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

        [Header("공격 중 이동")]
        // 0으로 두면 완전 정지라 예전처럼 뚝 끊기는 느낌이 난다.
        // 살짝 남겨두면 공격하면서 적 쪽으로 미세하게 파고들 수 있어 조작감이 좋아진다.
        [Tooltip("공격 중 이동 속도 배율. 0이면 완전 정지, 1이면 제한 없음.")]
        [Range(0f, 1f)]
        [SerializeField] private float attackMoveSpeedMultiplier = 0.25f;

        [Tooltip("공격에 들어갈 때의 감속 속도. 평소 가감속(sprintAcceleration)보다 커야 질질 끌리지 않는다.")]
        [SerializeField] private float attackDecelRate = 30f;

        [Header("회피 (마우스 우클릭)")]
        // 0.95초는 회피치고 길었다. 그 시간이면 그냥 걷는 게 더 멀리 가서
        // 구르기가 제자리걸음처럼 보였다. 짧고 빠른 도약으로 바꾼다.
        // ※ 이 값을 바꾸면 Animator의 Roll 상태 speed도 같이 맞춰야 한다.
        //   (클립 원본 2.37초 / dodgeDuration = 필요한 speed 배율)
        [Tooltip("회피 지속 시간. Animator의 Roll 상태 재생 시간과 맞춰야 자연스럽다.")]
        [SerializeField] private float dodgeDuration = 0.7f;

        // 회피는 게임에서 가장 빠른 이동이어야 한다.
        // 걷기 5 / 달리기 10 이므로 최고 속도는 그보다 위여야 '도약'으로 읽힌다.
        [Tooltip("회피 최대 이동 속도")]
        [SerializeField] private float dodgeSpeed = 11f;

        // [추가] 회피 구간별 속도 배율.
        // "Stand To Roll"은 서기 -> 웅크리기 -> 구르기 -> 일어서기 구조라
        // 실제로 굴러서 나아가는 건 중간 일부다.
        // 전 구간에 같은 속도를 주면 웅크리고 일어서는 동안 몸이 미끄러져서
        // 구르는 게 아니라 떠서 날아가는 것처럼 보인다.
        // 모션이 실제로 나아가는 구간에만 속도를 몰아준다.
        [Tooltip("회피 진행도(가로)에 따른 속도 배율(세로). 모션이 나아가는 구간에만 속도를 준다.")]
        [SerializeField]
        private AnimationCurve dodgeSpeedCurve = new AnimationCurve(
            new Keyframe(0f, 0.35f),   // 시작 즉시 어느 정도 움직여야 반응이 빠르게 느껴진다
            new Keyframe(0.15f, 1f),   // 곧바로 최고 속도 - 순간적인 도약
            new Keyframe(0.5f, 0.9f),  // 구르는 중
            new Keyframe(1f, 0f)       // 일어서는 중 - 정지
        );

        [Tooltip("회피 후 다시 회피할 수 있게 되기까지의 시간")]
        [SerializeField] private float dodgeCooldown = 0.6f;

        [Tooltip("무적 시간. 회피 시작부터 이 시간 동안 피해를 받지 않는다.")]
        [SerializeField] private float invincibleDuration = 0.5f;

        // 회피 상태
        private bool isDodging = false;
        private Vector3 dodgeDirection = Vector3.zero;
        private float dodgeEndTime = 0f;
        private float lastDodgeTime = -999f;
        private float invincibleEndTime = 0f;

        // 회피 중에는 이동/회전을 회피가 전담한다.
        public bool IsDodging { get { return isDodging; } }

        // Player.cs가 피해 처리 전에 확인한다.
        public bool IsInvincible { get { return Time.time < invincibleEndTime; } }

        void Awake()
        {
            lockOnSystem = GetComponent<LockOnSystem>();
            playerAnimation = GetComponentInChildren<PlayerAnimation>();
        }

        void Update()
        {
            Move();
        }

        // [추가] 회피 시도. Player.cs가 우클릭을 감지해 호출한다.
        // 성공하면 true.
        public bool TryDodge()
        {
            if (isDodging || Time.time < lastDodgeTime + dodgeCooldown)
            {
                return false;
            }

            // 공중에서는 회피 불가 (점프와 겹쳐 이상해진다)
            if (!characterController.isGrounded)
            {
                return false;
            }

            // 방향 결정: 이동 입력이 있으면 그쪽, 없으면 캐릭터 정면.
            // 입력이 없을 때 뒤로 빼는 게임도 많지만, 정면이 카메라 기준과 일치해 덜 헷갈린다.
            float h = Input.GetAxis("Horizontal");
            float v = Input.GetAxis("Vertical");
            Vector3 input = new Vector3(h, 0f, v);

            if (input.sqrMagnitude > 0.01f)
            {
                dodgeDirection = cameraTransform.TransformDirection(input.normalized);
                dodgeDirection.y = 0f;
                dodgeDirection.Normalize();
            }
            else
            {
                dodgeDirection = transform.forward;
            }

            // 구르는 방향을 바라보게 즉시 회전시킨다.
            // 옆으로 구르는데 정면을 보고 있으면 어색하다.
            transform.rotation = Quaternion.LookRotation(dodgeDirection);

            isDodging = true;
            dodgeEndTime = Time.time + dodgeDuration;
            lastDodgeTime = Time.time;
            invincibleEndTime = Time.time + invincibleDuration;

            // 공격 중이었다면 콤보를 끊고 빠져나간다 (dodge cancel).
            if (playerAnimation != null)
            {
                playerAnimation.Roll();
            }

            return true;
        }

        // 회피 중 이동 처리. Move()가 일반 이동 대신 이걸 탄다.
        private void DodgeMove()
        {
            if (Time.time >= dodgeEndTime)
            {
                isDodging = false;
                if (playerAnimation != null)
                {
                    playerAnimation.EndRoll();
                }
                return;
            }

            // 회피 중에도 중력은 적용한다. 안 그러면 절벽에서 공중을 가로지른다.
            yVelocity = characterController.isGrounded ? -2f : yVelocity + gravity * Time.deltaTime;

            // 진행도에 따라 속도를 조절한다.
            // 1에서 0으로 가는 남은 시간을 0에서 1로 뒤집어 진행도로 쓴다.
            float progress = 1f - Mathf.Clamp01((dodgeEndTime - Time.time) / dodgeDuration);
            float speedScale = dodgeSpeedCurve.Evaluate(progress);

            Vector3 motion = dodgeDirection * dodgeSpeed * speedScale;
            motion.y = yVelocity;
            characterController.Move(motion * Time.deltaTime);

            // 구르는 동안 애니메이터는 Roll 상태가 재생되므로 이동 블렌드는 0으로 둔다.
            MoveBlend = 0f;
        }

        void Move()
        {
            // [추가] 회피 중에는 회피가 이동을 전담한다.
            // 일반 이동 로직이 같이 돌면 방향이 섞여 구르기가 휘어진다.
            if (isDodging)
            {
                DodgeMove();
                return;
            }

            float h = Input.GetAxis("Horizontal");
            float v = Input.GetAxis("Vertical");

            float inputMagnitude = Mathf.Clamp01(new Vector2(h, v).magnitude);

            // [변경] 우클릭을 달리기에서 제외했다. 회피에 할당됐기 때문.
            // 둘 다 두면 회피할 때마다 달리기가 같이 켜진다.
            bool sprintHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            IsRunning = sprintHeld && inputMagnitude > 0.1f;

            float targetMoveSpeed = inputMagnitude <= 0.1f ? 0f : (IsRunning ? sprintSpeed : moveSpeed);

            // [변경] 공격 중 이동 제한 방식을 바꿨다.
            //
            // 예전에는 h, v를 0으로 만들었는데, 그러면 moveDirection이 영벡터가 되어
            // 아래의 MoveTowards 감속이 통째로 무시된다.
            // 결과적으로 전력질주 중에 공격하면 한 프레임 만에 딱 멈춰서 매우 어색했다.
            //
            // 이제는 방향은 그대로 두고 '목표 속도'만 낮춘다.
            // 관성이 살아있어 자연스럽게 감속하고, 공격 중에도 미세한 위치 조정이 가능하다.
            // (대부분의 액션게임이 쓰는 attack drift 방식)
            bool attackLocked = playerAnimation != null && playerAnimation.IsMovementLocked;
            if (attackLocked)
            {
                targetMoveSpeed *= attackMoveSpeedMultiplier;
            }

            // 공격에 들어갈 때는 평소보다 빠르게 감속해야 질질 끌리지 않는다.
            float accelRate = attackLocked ? attackDecelRate : sprintAcceleration;
            currentMoveSpeed = Mathf.MoveTowards(currentMoveSpeed, targetMoveSpeed, accelRate * Time.deltaTime);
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

