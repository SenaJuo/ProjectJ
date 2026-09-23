using ProjectJ;
using UnityEngine;

public class PlayerAttack : MonoBehaviour
{
    // OnControllerColliderHit 방식은 좌클릭과 무관하게 "몸이 닿기만 하면" 데미지가 들어갔고,
    // 닿아 있는 동안 매 프레임 호출돼서 쿨타임으로 억지로 막아야 했다.
    // 지금은 펀치 애니메이션의 타격 시점에 PlayerAnimation이 DoAttack()을 불러준다.

    [SerializeField] private float playerAttackDamage = 10f;

    // 주먹이 닿는 범위. 조준 방향으로 attackRange만큼 앞에
    // 반지름 attackRadius짜리 판정 구를 만든다.
    [SerializeField] private float attackRange = 0.8f;
    [SerializeField] private float attackRadius = 0.7f;

    // 판정 구의 높이(발밑 기준). 상체 높이에 맞춰야 적이 제대로 걸린다.
    [SerializeField] private float attackHeight = 1.0f;

    // [추가] 적만 검사하도록 레이어로 걸러낸다.
    // 예전에는 주변 콜라이더를 전부 긁어온 뒤 태그로 걸렀는데,
    // 지형/벽/플레이어까지 매번 배열에 담기므로 낭비였다.
    [SerializeField] private LayerMask enemyLayer;

    private PlayerController playerController = null;

    // [추가] 락온 중이면 카메라가 아니라 타겟 방향으로 때려야 한다.
    private LockOnSystem lockOnSystem = null;

    // [최적화] OverlapSphere는 호출할 때마다 배열을 새로 할당한다.
    // 펀치는 콤보로 연달아 나가므로 NonAlloc + 재사용 버퍼로 GC를 없앤다.
    private const int MaxHits = 16;
    private readonly Collider[] hitBuffer = new Collider[MaxHits];

    private Transform selfTransform;

    private void Awake()
    {
        selfTransform = transform;
        playerController = GetComponent<PlayerController>();
        lockOnSystem = GetComponent<LockOnSystem>();
    }

    // 펀치 모션의 타격 시점에 PlayerAnimation.OnPunchHit을 통해 호출된다.
    // 콤보 1타/2타/3타마다 각각 한 번씩 호출되므로 별도 쿨타임이 필요 없다.
    public void DoAttack()
    {
        Vector3 center = selfTransform.position
                       + Vector3.up * attackHeight
                       + GetAimDirection() * attackRange;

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

    // 조준 방향 결정.
    // [변경] AimTarget은 하드 락온 타겟이거나, 소프트 락온이 공격 순간 잡은 적이다.
    // 둘 중 하나라도 있으면 그쪽으로 판정을 낸다.
    //
    // 회전이 Slerp로 따라가는 중이라 transform.forward를 쓰면
    // 아직 적을 덜 바라본 각도로 판정이 나간다. 타겟 실제 위치를 직접 보는 편이 정확하다.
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

    // 씬 뷰에서 공격 판정 범위를 눈으로 확인하기 위한 기즈모.
    // 게임 화면에는 안 보이고 에디터에서만 보인다.
    private void OnDrawGizmosSelected()
    {
        if (playerController == null || playerController.cameraTransform == null)
        {
            return;
        }

        Vector3 forward = playerController.cameraTransform.forward;
        forward.y = 0f;
        forward.Normalize();

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position + Vector3.up * attackHeight + forward * attackRange, attackRadius);
    }
}
