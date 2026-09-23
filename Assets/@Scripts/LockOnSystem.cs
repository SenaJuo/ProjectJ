using System.Collections;
using System.Collections.Generic;
using ProjectJ;
using Unity.Cinemachine;
using UnityEngine;

[DisallowMultipleComponent]
public class LockOnSystem : MonoBehaviour
{
    // 명조의 타겟 선정 방식 3종을 그대로 옮겼다.
    public enum TargetPriority
    {
        MoveDirection,     // 이동 방향 우선
        CameraDirection,   // 카메라 방향 우선
        Distance,          // 거리 우선
    }

    [Header("입력")]
    [Tooltip("하드 락온 켜기/끄기 (보스전용)")]
    [SerializeField] private KeyCode lockOnKey = KeyCode.Mouse2;      // 마우스 휠 클릭
    [Tooltip("다음 타겟으로 전환")]
    [SerializeField] private KeyCode switchTargetKey = KeyCode.Tab;

    [Header("소프트 락온 (명조식 반자동 조준 · 기본 동작)")]
    [Tooltip("공격할 때 근처 적에게 자동으로 유도할지")]
    [SerializeField] private bool softLockEnabled = true;

    [Tooltip("공격이 유도되는 범위. 하드 락온 범위보다 좁게 잡아야 엉뚱한 적을 안 친다.")]
    [SerializeField] private float softLockRadius = 6f;

    [Tooltip("타겟 선정 기준")]
    [SerializeField] private TargetPriority targetPriority = TargetPriority.CameraDirection;

    [Tooltip("캐릭터 보정이 유지되는 최대 시간(초)")]
    [SerializeField] private float softTurnDuration = 0.25f;

    [Tooltip("캐릭터 회전의 부드러움. 작을수록 빠르게 꺾인다. (SmoothDamp)")]
    [SerializeField] private float softTurnSmoothTime = 0.06f;

    // SmoothDamp는 회전량과 무관하게 같은 시간이 걸린다.
    // 그래서 45도는 285도/초인데 180도는 1140도/초가 나와 '휙' 순간이동처럼 보였다.
    // 각속도에 상한을 걸어 큰 회전만 선택적으로 느리게 만든다.
    // (일반적인 액션게임 캐릭터 회전 속도는 400~720도/초)
    [Tooltip("캐릭터 회전 최대 각속도(도/초). 큰 각도를 돌 때 '휙' 하는 걸 막는다.")]
    [SerializeField] private float maxTurnSpeed = 540f;

    // 소프트 락온은 조준을 '거드는' 기능이지 시점을 뒤집는 기능이 아니다.
    // 뒤에 있는 적까지 잡아주면 등 뒤로 순간이동하듯 돌아가 조작감이 망가진다.
    [Tooltip("이 각도 밖의 적은 유도하지 않는다. 전방 기준 좌우 각도.")]
    [SerializeField] private float maxAssistAngle = 100f;

    [Tooltip("명조의 '전투 카메라 수정'. 공격 시 카메라도 타겟을 향해 돌려준다.")]
    [SerializeField] private bool rotateCameraOnAttack = true;

    [Tooltip("카메라 보정이 유지되는 최대 시간(초)")]
    [SerializeField] private float softCameraTurnDuration = 0.5f;

    [Tooltip("카메라 회전의 부드러움. 캐릭터보다 커야 화면이 덜 흔들린다. (SmoothDamp)")]
    [SerializeField] private float softCameraSmoothTime = 0.25f;

    [Tooltip("이 이상 마우스를 움직이면 카메라 자동 보정을 중단한다. 플레이어 의도가 우선.")]
    [SerializeField] private float manualOverrideThreshold = 0.6f;

    [Header("전투 카메라 거리 (명조식 전투 시야)")]
    [Tooltip("전투 중 카메라를 뒤로 빼서 시야를 넓힐지")]
    [SerializeField] private bool useCombatCameraDistance = true;

    [Tooltip("기본 카메라의 ThirdPersonFollow. 전투 중 거리를 조절한다.")]
    [SerializeField] private CinemachineThirdPersonFollow followRig;

    [Tooltip("전투 중 추가로 벌어지는 거리")]
    [SerializeField] private float combatDistanceBonus = 1.2f;

    [Tooltip("마지막 공격 후 이 시간이 지나면 평상시 거리로 복귀")]
    [SerializeField] private float combatExitDelay = 2.5f;

    [Tooltip("거리 변화의 부드러움 (SmoothDamp)")]
    [SerializeField] private float distanceSmoothTime = 0.4f;

    [Header("탐지")]
    [SerializeField] private float lockOnRadius = 15f;
    [SerializeField] private LayerMask enemyLayer;
    [SerializeField] private LayerMask obstacleLayer;
    [Tooltip("시야 판정을 쏘는 눈높이")]
    [SerializeField] private float eyeHeight = 1.0f;

    [Header("회전")]
    [SerializeField] private float rotationSpeed = 10f;

    // [추가] 카메라가 따라다니는 기준 트랜스폼(PlayerLook이 조작하는 것과 동일).
    // 락온 중에는 PlayerLook이 꺼지는데, 그러면 CameraTarget은 부모(Player)를 따라
    // 회전만 할 뿐 타겟을 바라보지 않는다. 그 상태로 ThirdPersonFollow가 카메라를 배치하면
    // 엉뚱한 각도에서 적을 억지로 쳐다보는 그림이 나온다. 그래서 직접 돌려준다.
    [SerializeField] private Transform cameraTarget;

    [Tooltip("락온 중 카메라가 내려다보는 각도(음수가 위에서 아래)")]
    [SerializeField] private float lockOnCameraPitch = -8f;

    [Tooltip("카메라가 플레이어 뒤로 정렬되는 속도. 캐릭터 회전보다 느려야 카메라가 덜 흔들린다.")]
    [SerializeField] private float cameraAlignSpeed = 4f;

    [Header("Cinemachine")]
    [SerializeField] private CinemachineCamera lockOnCam;
    [SerializeField] private CinemachineTargetGroup targetGroup;
    [SerializeField] private int activePriority = 20;
    [SerializeField] private int inactivePriority = -1;
    [SerializeField] private float targetGroupWeight = 1f;
    [SerializeField] private float targetGroupRadius = 2f;

    [Header("UI")]
    [SerializeField] private RectTransform lockOnMarker;
    [SerializeField] private Vector3 markerOffset = new Vector3(0f, 1.5f, 0f);

    [Header("시점 조작")]
    [Tooltip("마우스 시점 스크립트(PlayerLook). 하드 락온 중에는 비활성화되고, 소프트 락온은 이걸 통해 시점을 보정한다.")]
    [SerializeField] private PlayerLook freeLookScript;

    // 다른 스크립트(PlayerAttack 등)가 현재 타겟을 조회하는 통로.
    // 예전에는 currentTarget이 private이라 공격 방향 보정이 불가능했다.
    public Transform CurrentTarget { get; private set; }
    public bool IsLockedOn => CurrentTarget != null;

    // [추가] 마지막 공격 때 소프트 락온이 잡은 적.
    public Transform SoftTarget { get; private set; }

    // [추가] 공격 판정이 실제로 조준해야 할 대상.
    // 하드 락온 중이면 고정 타겟, 아니면 방금 공격으로 잡힌 소프트 타겟.
    public Transform AimTarget
    {
        get { return IsLockedOn ? CurrentTarget : SoftTarget; }
    }

    // [추가] PlayerController가 이동 방향 회전을 건너뛰어야 하는 구간인지.
    // 하드 락온 중이거나, 소프트 락온이 캐릭터를 돌리고 있는 짧은 순간에는
    // 회전 주체를 이쪽으로 넘겨야 서로 덮어쓰지 않는다.
    public bool SuppressMovementRotation
    {
        get { return IsLockedOn || softTurnRoutine != null; }
    }

    private Coroutine softTurnRoutine = null;
    private Coroutine softCameraRoutine = null;

    // 전투 카메라 거리용 상태
    private float baseCameraDistance = 0f;
    private float distanceVelocity = 0f;
    private float lastCombatTime = -999f;

    // --- 최적화 ---
    // OverlapSphere는 호출할 때마다 새 배열을 할당해 GC를 유발한다.
    // NonAlloc 버전에 재사용 버퍼를 넘겨 탐색 1회당 할당을 0으로 만든다.
    private const int MaxDetected = 32;
    private readonly Collider[] detectBuffer = new Collider[MaxDetected];
    private readonly List<Transform> candidates = new List<Transform>(MaxDetected);

    private Camera mainCam;
    private Transform selfTransform;
    private float lockOnRadiusSqr;

    private void Awake()
    {
        // transform 프로퍼티 접근도 네이티브 호출이라 루프에서 반복하면 손해다.
        selfTransform = transform;
        lockOnRadiusSqr = lockOnRadius * lockOnRadius;
    }

    private void Start()
    {
        mainCam = Camera.main;
        ShowMarker(false);

        // 시작 시 락온 카메라는 반드시 비활성 우선순위여야 한다.
        if (lockOnCam != null)
        {
            lockOnCam.Priority = inactivePriority;
        }

        // 평상시 거리를 기억해둔다. 전투가 끝나면 여기로 돌아온다.
        if (followRig != null)
        {
            baseCameraDistance = followRig.CameraDistance;
        }
    }

    private void Update()
    {
        UpdateCombatCameraDistance();

        if (Input.GetKeyDown(lockOnKey))
        {
            if (IsLockedOn)
            {
                ReleaseLockOn();
            }
            else
            {
                AcquireNearestTarget();
            }
        }

        if (!IsLockedOn)
        {
            return;
        }

        // 타겟이 죽었거나(SetActive(false)) 사라졌는지 매 프레임 확인.
        // Enemy는 파괴가 아니라 비활성화되므로 null 검사만으로는 절대 걸러지지 않는다.
        // 이걸 안 하면 보이지도 않는 시체를 계속 바라보며 카메라가 고정된다.
        if (!IsTargetValid(CurrentTarget, lockOnRadiusSqr))
        {
            SwitchToNextTarget();
            if (!IsLockedOn)
            {
                return;
            }
        }

        if (Input.GetKeyDown(switchTargetKey))
        {
            SwitchToNextTarget();
            if (!IsLockedOn)
            {
                return;
            }
        }

        RotateTowardTarget();
        AlignCameraBehindPlayer();
        UpdateMarker();
    }

    // --- 소프트 락온 (명조식 반자동 조준) --------------------------------------

    // 공격 입력이 들어온 순간 Player.cs가 호출한다.
    // 하드 락온과 달리 "그 순간에만" 개입하고 곧바로 손을 뗀다.
    // 그래서 평소 이동/시점 조작과 경쟁하는 구간이 사실상 없다.
    public void OnAttackInput()
    {
        // 하드 락온 중이면 이미 타겟이 고정돼 있으므로 건드릴 필요가 없다.
        if (!softLockEnabled || IsLockedOn)
        {
            return;
        }

        Transform target = FindSoftTarget();
        SoftTarget = target;

        if (target == null)
        {
            return;
        }

        // 전투 카메라 거리 유지 타이머 갱신
        lastCombatTime = Time.time;

        if (softTurnRoutine != null)
        {
            StopCoroutine(softTurnRoutine);
        }
        softTurnRoutine = StartCoroutine(SoftTurnRoutine(target));

        if (rotateCameraOnAttack && freeLookScript != null)
        {
            if (softCameraRoutine != null)
            {
                StopCoroutine(softCameraRoutine);
            }
            softCameraRoutine = StartCoroutine(SoftCameraTurnRoutine(target));
        }
    }

    // 명조는 전투 시야 거리와 일반 시야 거리를 따로 두고, 전투에 들어가면 카메라가 뒤로 빠진다.
    // 좁은 화면에서 여러 적을 상대하기 어렵기 때문이다. 같은 동작을 재현한다.
    // 급격히 바꾸면 멀미가 나므로 SmoothDamp로 서서히 움직인다.
    private void UpdateCombatCameraDistance()
    {
        if (!useCombatCameraDistance || followRig == null)
        {
            return;
        }

        bool inCombat = IsLockedOn || (Time.time - lastCombatTime) < combatExitDelay;
        float desired = inCombat ? baseCameraDistance + combatDistanceBonus : baseCameraDistance;

        followRig.CameraDistance = Mathf.SmoothDamp(
            followRig.CameraDistance, desired, ref distanceVelocity, distanceSmoothTime);
    }

    // 선정 방식에 따라 최적의 적을 하나 고른다.
    private Transform FindSoftTarget()
    {
        if (CollectCandidates(softLockRadius) == 0)
        {
            return null;
        }

        Transform best = null;
        float bestScore = float.MaxValue;
        Vector3 origin = selfTransform.position;

        // 선정 기준이 될 방향. 거리 우선일 땐 쓰지 않는다.
        Vector3 reference = Vector3.zero;
        if (targetPriority == TargetPriority.CameraDirection)
        {
            reference = mainCam.transform.forward;
        }
        else if (targetPriority == TargetPriority.MoveDirection)
        {
            // PlayerController가 이동 방향으로 캐릭터를 돌려두므로
            // 캐릭터 정면이 곧 이동 방향이다. 별도 결합 없이 재사용한다.
            reference = selfTransform.forward;
        }
        reference.y = 0f;
        reference.Normalize();

        // 전방 콘 판정에 쓸 기준 방향.
        // 거리 우선 모드에서도 "등 뒤 적으로 순간이동"은 막아야 하므로 항상 계산한다.
        Vector3 facing = mainCam != null ? mainCam.transform.forward : selfTransform.forward;
        facing.y = 0f;
        facing.Normalize();
        float minDot = Mathf.Cos(maxAssistAngle * Mathf.Deg2Rad);

        for (int i = 0; i < candidates.Count; i++)
        {
            Vector3 toTarget = candidates[i].position - origin;

            // 전방 콘 밖이면 유도하지 않는다.
            // 이게 없으면 등 뒤 적에게 180도 홱 돌아가 '휙' 하는 느낌이 난다.
            Vector3 flatDir = new Vector3(toTarget.x, 0f, toTarget.z);
            if (flatDir.sqrMagnitude > 0.0001f &&
                Vector3.Dot(facing, flatDir.normalized) < minDot)
            {
                continue;
            }

            float score;

            if (targetPriority == TargetPriority.Distance)
            {
                score = toTarget.sqrMagnitude;
            }
            else
            {
                Vector3 flat = new Vector3(toTarget.x, 0f, toTarget.z);
                if (flat.sqrMagnitude < 0.0001f)
                {
                    score = 0f;
                }
                else
                {
                    // 기준 방향과의 각도가 작을수록 좋은 타겟.
                    // Dot이 클수록 정면이므로 부호를 뒤집어 '작을수록 좋음'으로 맞춘다.
                    score = -Vector3.Dot(reference, flat.normalized);
                }
            }

            if (score < bestScore)
            {
                bestScore = score;
                best = candidates[i];
            }
        }

        return best;
    }

    // 캐릭터를 타겟 쪽으로 돌린다.
    //
    // [변경] 예전에는 Slerp(startRotation, desired, elapsed/duration)로 '고정 시작값'에서
    // 선형 보간했다. 두 가지가 부자연스러웠다.
    //   1) 등속이라 기계적으로 꺾였다. 실제 게임 카메라는 빠르게 출발해 부드럽게 멎는다.
    //   2) 10도를 돌든 170도를 돌든 똑같이 duration이 걸려, 큰 회전은 급하고 작은 회전은 굼떴다.
    // SmoothDampAngle은 임계 감쇠 스프링이라 두 문제가 한 번에 해결된다.
    // 회전량이 크면 알아서 오래, 작으면 짧게 걸린다.
    private IEnumerator SoftTurnRoutine(Transform target)
    {
        float elapsed = 0f;
        float yawVelocity = 0f;

        while (elapsed < softTurnDuration)
        {
            if (target == null || !target.gameObject.activeInHierarchy)
            {
                break;
            }

            elapsed += Time.deltaTime;

            Vector3 direction = target.position - selfTransform.position;
            direction.y = 0f;

            if (direction.sqrMagnitude > 0.0001f)
            {
                float desiredYaw = Quaternion.LookRotation(direction).eulerAngles.y;

                // maxTurnSpeed로 각속도에 상한을 건다.
                // 작은 회전은 그대로 빠르고, 큰 회전만 선택적으로 느려진다.
                float newYaw = Mathf.SmoothDampAngle(
                    selfTransform.eulerAngles.y, desiredYaw, ref yawVelocity,
                    softTurnSmoothTime, maxTurnSpeed, Time.deltaTime);

                selfTransform.rotation = Quaternion.Euler(0f, newYaw, 0f);
            }

            yield return null;
        }

        softTurnRoutine = null;
    }

    // 명조의 '전투 카메라 수정'에 해당.
    // cameraTarget을 직접 돌리면 PlayerLook이 다음 프레임에 덮어써버리므로,
    // PlayerLook이 들고 있는 yaw 값 자체를 밀어 넣는다. 그래야 주체가 하나로 유지된다.
    //
    // [변경] 여기에 결정적인 문제가 있었다.
    // 예전 코드는 startYaw를 고정해두고 LerpAngle(startYaw, desired, t)로 덮어썼다.
    // PlayerLook이 yRotation += mouseX로 입력을 더해도 이 줄이 통째로 무시해버려서,
    // 보정이 도는 동안 마우스가 아예 먹지 않았다. "카메라가 나와 싸우는" 느낌의 정체다.
    //
    // 이제 '현재값'을 기준으로 SmoothDamp한다. 플레이어가 이번 프레임에 더한 입력이
    // 그대로 살아있는 상태에서 목표 쪽으로 당겨주는 형태라, 밀어내지 않고 거든다.
    private IEnumerator SoftCameraTurnRoutine(Transform target)
    {
        float elapsed = 0f;
        float yawVelocity = 0f;

        while (elapsed < softCameraTurnDuration)
        {
            if (target == null || !target.gameObject.activeInHierarchy || IsLockedOn)
            {
                break;
            }

            // 플레이어가 의도적으로 시점을 돌리면 자동 보정은 물러난다.
            // 이게 없으면 "내가 돌리려는데 카메라가 계속 되돌아오는" 답답함이 생긴다.
            if (Mathf.Abs(Input.GetAxis("Mouse X")) > manualOverrideThreshold)
            {
                break;
            }

            elapsed += Time.deltaTime;

            Vector3 direction = target.position - selfTransform.position;
            direction.y = 0f;

            if (direction.sqrMagnitude > 0.0001f)
            {
                float desiredYaw = Quaternion.LookRotation(direction).eulerAngles.y;

                freeLookScript.Yaw = Mathf.SmoothDampAngle(
                    freeLookScript.Yaw, desiredYaw, ref yawVelocity, softCameraSmoothTime);
            }

            yield return null;
        }

        softCameraRoutine = null;
    }

    // --- 타겟 유효성 ---------------------------------------------------------

    // 살아있고, 사거리 안이고, 시야가 가리지 않은 타겟만 유효하다.
    private bool IsTargetValid(Transform target, float radiusSqr)
    {
        if (target == null || !target.gameObject.activeInHierarchy)
        {
            return false;
        }

        Vector3 toTarget = target.position - selfTransform.position;

        // sqrMagnitude는 제곱근 계산을 건너뛴다. 비교만 할 거라면 항상 이쪽이 빠르다.
        if (toTarget.sqrMagnitude > radiusSqr)
        {
            return false;
        }

        return HasLineOfSight(target);
    }

    private bool HasLineOfSight(Transform target)
    {
        Vector3 origin = selfTransform.position + Vector3.up * eyeHeight;
        Vector3 direction = (target.position + Vector3.up * eyeHeight) - origin;
        float distance = direction.magnitude;

        if (distance <= Mathf.Epsilon)
        {
            return true;
        }

        return !Physics.Raycast(origin, direction / distance, distance, obstacleLayer);
    }

    // --- 타겟 탐색 -----------------------------------------------------------

    // 유효한 적들을 candidates에 채운다. 반환값은 개수.
    // [변경] 반경을 인자로 받는다. 하드 락온(넓게)과 소프트 락온(좁게)이 다른 범위를 쓰기 때문.
    private int CollectCandidates(float radius)
    {
        candidates.Clear();

        int count = Physics.OverlapSphereNonAlloc(
            selfTransform.position, radius, detectBuffer, enemyLayer);

        float radiusSqr = radius * radius;

        for (int i = 0; i < count; i++)
        {
            Transform candidate = detectBuffer[i].transform;
            if (IsTargetValid(candidate, radiusSqr))
            {
                candidates.Add(candidate);
            }
        }

        return candidates.Count;
    }

    private void AcquireNearestTarget()
    {
        if (CollectCandidates(lockOnRadius) == 0)
        {
            return;
        }

        Transform nearest = null;
        float nearestSqr = float.MaxValue;
        Vector3 origin = selfTransform.position;

        for (int i = 0; i < candidates.Count; i++)
        {
            float sqr = (candidates[i].position - origin).sqrMagnitude;
            if (sqr < nearestSqr)
            {
                nearestSqr = sqr;
                nearest = candidates[i];
            }
        }

        BeginLockOn(nearest);
    }

    // Tab을 누를 때마다 화면 왼쪽 -> 오른쪽 순서로 다음 적에게 넘어간다.
    // 마지막 적에서 누르면 처음으로 돌아온다(순환).
    private void SwitchToNextTarget()
    {
        if (CollectCandidates(lockOnRadius) == 0)
        {
            ReleaseLockOn();
            return;
        }

        // 화면 X좌표로 정렬해야 "왼쪽에서 오른쪽으로 넘어간다"는 감각과 일치한다.
        candidates.Sort(CompareByScreenX);

        int currentIndex = candidates.IndexOf(CurrentTarget);
        int nextIndex = (currentIndex + 1) % candidates.Count;

        SetTarget(candidates[nextIndex]);
    }

    private int CompareByScreenX(Transform a, Transform b)
    {
        float ax = mainCam.WorldToScreenPoint(a.position).x;
        float bx = mainCam.WorldToScreenPoint(b.position).x;
        return ax.CompareTo(bx);
    }

    // --- 락온 상태 전환 -------------------------------------------------------

    private void BeginLockOn(Transform target)
    {
        if (target == null)
        {
            return;
        }

        SetTarget(target);

        if (lockOnCam != null)
        {
            lockOnCam.Priority = activePriority;
        }

        // 락온 중에는 마우스 시점 조작을 잠근다.
        // 이게 없으면 캐릭터는 적을 보는데 카메라는 엉뚱한 곳을 보는 상태가 된다.
        if (freeLookScript != null)
        {
            freeLookScript.enabled = false;
        }

        ShowMarker(true);
    }

    // 타겟 그룹 멤버 교체. 이전 타겟을 반드시 빼야 그룹이 계속 부풀지 않는다.
    private void SetTarget(Transform target)
    {
        if (targetGroup != null)
        {
            if (CurrentTarget != null)
            {
                targetGroup.RemoveMember(CurrentTarget);
            }

            if (target != null)
            {
                targetGroup.AddMember(target, targetGroupWeight, targetGroupRadius);
            }
        }

        CurrentTarget = target;
    }

    public void ReleaseLockOn()
    {
        SetTarget(null);

        if (lockOnCam != null)
        {
            // 기존 카메라의 Priority는 Enabled=false(기본값 0)다.
            // 그래서 해제값이 0 이상이면 락온 카메라가 계속 이겨서 시점이 안 돌아온다.
            // 반드시 기본 카메라보다 낮은 값이어야 한다.
            lockOnCam.Priority = inactivePriority;
        }

        if (freeLookScript != null)
        {
            freeLookScript.enabled = true;
        }

        ShowMarker(false);
    }

    // --- 연출 ---------------------------------------------------------------

    private void RotateTowardTarget()
    {
        Vector3 lookDirection = CurrentTarget.position - selfTransform.position;
        lookDirection.y = 0f;   // 적이 위아래에 있어도 캐릭터가 기울지 않게

        if (lookDirection.sqrMagnitude < 0.0001f)
        {
            return;
        }

        Quaternion lookRotation = Quaternion.LookRotation(lookDirection);
        selfTransform.rotation = Quaternion.Slerp(
            selfTransform.rotation, lookRotation, Time.deltaTime * rotationSpeed);
    }

    // [전면 수정] 예전에는 여기서 cameraTarget의 '월드' 회전을 타겟 방향으로 덮어썼다.
    // 그런데 cameraTarget은 Player의 자식이라, Player가 회전하면 월드 회전이 이미 같이 움직인다.
    // 거기에 월드 회전을 또 덮어쓰니 매 프레임 회전 델타가 중복 적용됐고,
    // ThirdPersonFollow(위치)와 RotationComposer(회전)까지 끼어들어 카메라가 진동했다.
    //
    // 이제는 '로컬' 회전만 다룬다. 로컬을 (pitch, 0, 0)으로 수렴시키면
    // cameraTarget은 항상 Player 정면 뒤쪽을 보게 되고, 적을 향하는 일은 Player 회전이 전담한다.
    // 회전 주체가 하나로 줄어들어 되먹임이 사라진다.
    private void AlignCameraBehindPlayer()
    {
        if (cameraTarget == null)
        {
            return;
        }

        Quaternion desiredLocal = Quaternion.Euler(lockOnCameraPitch, 0f, 0f);

        cameraTarget.localRotation = Quaternion.Slerp(
            cameraTarget.localRotation, desiredLocal, Time.deltaTime * cameraAlignSpeed);
    }

    private void UpdateMarker()
    {
        if (lockOnMarker == null)
        {
            return;
        }

        Vector3 screenPos = mainCam.WorldToScreenPoint(CurrentTarget.position + markerOffset);

        // z가 음수면 타겟이 카메라 뒤에 있다는 뜻. 그대로 그리면 화면에 반대로 찍힌다.
        bool visible = screenPos.z > 0f;
        if (lockOnMarker.gameObject.activeSelf != visible)
        {
            lockOnMarker.gameObject.SetActive(visible);
        }

        if (visible)
        {
            lockOnMarker.position = screenPos;
        }
    }

    private void ShowMarker(bool visible)
    {
        if (lockOnMarker != null && lockOnMarker.gameObject.activeSelf != visible)
        {
            lockOnMarker.gameObject.SetActive(visible);
        }
    }

    // 컴포넌트가 꺼지거나 오브젝트가 비활성화될 때 상태가 남아있으면
    // 다음에 켰을 때 카메라 우선순위와 시점 조작이 어긋난 채로 시작된다.
    private void OnDisable()
    {
        if (IsLockedOn)
        {
            ReleaseLockOn();
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, lockOnRadius);
    }
}
