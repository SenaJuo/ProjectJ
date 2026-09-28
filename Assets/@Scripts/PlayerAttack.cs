using ProjectJ;
using UnityEngine;

public class PlayerAttack : MonoBehaviour
{
    // OnControllerColliderHit 방식은 좌클릭과 무관하게 "몸이 닿기만 하면" 데미지가 들어갔고,
    // 닿아 있는 동안 매 프레임 호출돼서 쿨타임으로 억지로 막아야 했다.
    // 지금은 펀치 애니메이션의 타격 시점에 PlayerAnimation이 DoAttack()을 불러준다.

    [SerializeField] private float playerAttackDamage = 10f;

    [Tooltip("주먹 판정구의 반지름")]
    [SerializeField] private float attackRadius = 0.7f;

    // 실측해보니 이 클립들은 주먹을 앞으로 거의 안 뻗는다.
    // 타격 시점의 손 위치가 몸 앞 0.23~0.36, 옆으로 0.4~0.57 벌어진 지점이라
    // 손 위치 그대로 판정하면 사거리가 0.8 유닛도 안 나온다.
    // 손을 기준으로 조준 방향으로 조금 밀어내서 사거리를 확보한다.
    [Tooltip("손 위치에서 조준 방향으로 판정구를 밀어내는 거리. 0이면 손 위치 그대로.")]
    [SerializeField] private float handForwardOffset = 0.5f;

    [Tooltip("적만 검사하도록 거르는 레이어")]
    [SerializeField] private LayerMask enemyLayer;

    // [추가] 콤보 단계별로 어느 손을 쓰는지.
    // 클립마다 어깨-손 거리를 실측해서 실제로 뻗는 팔을 확인한 결과다.
    //   0 Punching       -> 왼손
    //   1 Right Punching -> 오른손
    //   2 Hook           -> 왼손
    [Tooltip("콤보 단계별 사용 손. true면 오른손, false면 왼손.")]
    [SerializeField] private bool[] useRightHand = { false, true, false };

    private PlayerController playerController = null;
    private LockOnSystem lockOnSystem = null;

    // [추가] 판정구를 손 위치에 두기 위한 본 참조.
    private Transform rightHand = null;
    private Transform leftHand = null;

    // [최적화] OverlapSphere는 호출할 때마다 배열을 새로 할당한다.
    // 펀치는 콤보로 연달아 나가므로 NonAlloc + 재사용 버퍼로 GC를 없앤다.
    private const int MaxHits = 16;
    private readonly Collider[] hitBuffer = new Collider[MaxHits];

    private Transform selfTransform;

    // 기즈모로 마지막 판정 위치를 보여주기 위해 기억해둔다.
    private Vector3 lastHitCenter;

    private void Awake()
    {
        selfTransform = transform;
        playerController = GetComponent<PlayerController>();
        lockOnSystem = GetComponent<LockOnSystem>();

        // [추가] 손 본은 Animator를 통해 가져온다.
        // 이름(mixamorig:RightHand)으로 찾지 않는 이유는, 모델을 교체해도
        // 휴머노이드 리그라면 그대로 동작하기 때문이다.
        var animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.isHuman)
        {
            rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        }
    }

    // 펀치 모션의 타격 시점에 PlayerAnimation.OnPunchHit을 통해 호출된다.
    // 콤보 1타/2타/3타마다 각각 한 번씩 호출되므로 별도 쿨타임이 필요 없다.
    public void DoAttack(int comboIndex)
    {
        Vector3 center = GetHitCenter(comboIndex);
        lastHitCenter = center;

        int count = Physics.OverlapSphereNonAlloc(center, attackRadius, hitBuffer, enemyLayer);

        for (int i = 0; i < count; i++)
        {
            Enemy enemy = hitBuffer[i].GetComponent<Enemy>();
            if (enemy != null)
            {
                enemy.EnemyTakeDamage(playerAttackDamage);
            }
        }
    }

    // [변경] 판정구 위치를 '몸 앞 고정 지점'에서 '실제 주먹 위치'로 옮겼다.
    // 예전에는 캐릭터 앞쪽에 고정된 구를 만들어서, 모션이 어떻든 같은 자리에서 판정이 났다.
    // 이제는 애니메이션이 주먹을 뻗은 그 위치에 판정이 생긴다.
    private Vector3 GetHitCenter(int comboIndex)
    {
        Transform hand = GetAttackHand(comboIndex);

        if (hand != null)
        {
            // 손 위치를 기준으로 하되, 조준 방향으로 조금 밀어 사거리를 확보한다.
            return hand.position + GetAimDirection() * handForwardOffset;
        }

        // 손 본을 못 찾은 경우의 대비책 (휴머노이드가 아닌 모델 등).
        // 예전 방식대로 조준 방향 앞쪽에 판정구를 만든다.
        return selfTransform.position + Vector3.up * 1.0f + GetAimDirection() * 0.8f;
    }

    private Transform GetAttackHand(int comboIndex)
    {
        bool right = comboIndex >= 0 && comboIndex < useRightHand.Length
            ? useRightHand[comboIndex]
            : true;

        Transform hand = right ? rightHand : leftHand;

        // 한쪽 본이 없으면 반대쪽이라도 쓴다.
        return hand != null ? hand : (right ? leftHand : rightHand);
    }

    // 조준 방향 결정 (손 본이 없을 때의 대비책에서만 사용).
    // AimTarget은 하드 락온 타겟이거나, 소프트 락온이 공격 순간 잡은 적이다.
    private Vector3 GetAimDirection()
    {
        Transform aimTarget = lockOnSystem != null ? lockOnSystem.AimTarget : null;

        if (aimTarget != null && aimTarget.gameObject.activeInHierarchy)
        {
            Vector3 toTarget = aimTarget.position - selfTransform.position;
            toTarget.y = 0f;

            if (toTarget.sqrMagnitude > 0.0001f)
            {
                return toTarget.normalized;
            }
        }

        Vector3 forward = playerController.cameraTransform.forward;
        forward.y = 0f;   // 위아래를 보고 있어도 주먹은 수평으로 나가게 한다
        return forward.normalized;
    }

    // 씬 뷰에서 판정 위치를 눈으로 확인하기 위한 기즈모.
    // 양손 위치와, 마지막으로 실제 판정이 일어난 지점을 함께 그린다.
    private void OnDrawGizmosSelected()
    {
        if (rightHand != null)
        {
            Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.5f);
            Gizmos.DrawWireSphere(rightHand.position, attackRadius);
        }

        if (leftHand != null)
        {
            Gizmos.color = new Color(0.3f, 0.6f, 1f, 0.5f);
            Gizmos.DrawWireSphere(leftHand.position, attackRadius);
        }

        if (lastHitCenter != Vector3.zero)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(lastHitCenter, attackRadius);
        }
    }
}
