using ProjectJ;
using UnityEngine;

public class PlayerAttack : MonoBehaviour
{
    // [변경] OnControllerColliderHit 방식을 전부 걷어냈다.
    // 그 방식은 좌클릭과 무관하게 "몸이 닿기만 하면" 데미지가 들어갔고,
    // 닿아 있는 동안 매 프레임 호출돼서 쿨타임으로 억지로 막아야 했다.
    // 이제는 펀치 애니메이션의 타격 시점에 PlayerAnimation이 DoAttack()을 불러준다.

    [SerializeField] private float playerAttackDamage = 10f;

    // [추가] 주먹이 닿는 범위. 플레이어 위치에서 바라보는 방향으로 이만큼 앞에
    // 반지름 attackRadius짜리 판정 구를 만든다.
    [SerializeField] private float attackRange = 0.8f;
    [SerializeField] private float attackRadius = 0.7f;

    // [추가] 판정 구의 높이(발밑 기준). 상체 높이에 맞춰야 적이 제대로 걸린다.
    [SerializeField] private float attackHeight = 1.0f;

    private PlayerController playerController = null;

    private void Awake()
    {
        // [추가] 조준 방향을 구하기 위해 PlayerController를 캐싱한다.
        // Player 루트 오브젝트는 회전하지 않아서(항상 rotation 0) transform.forward를 쓰면
        // 어디를 보고 있든 항상 월드 +Z로만 때리게 된다.
        // 이동 방향도 cameraTransform 기준으로 계산하고 있으므로 공격도 같은 기준을 쓴다.
        playerController = GetComponent<PlayerController>();
    }

    // [추가] 펀치 모션의 타격 시점에 PlayerAnimation.OnPunchHit을 통해 호출된다.
    // 콤보 1타/2타/3타마다 각각 한 번씩 호출되므로 별도 쿨타임이 필요 없다.
    public void DoAttack()
    {
        Vector3 forward = playerController.cameraTransform.forward;
        forward.y = 0f;   // 위아래를 보고 있어도 주먹은 수평으로 나가게 한다
        forward.Normalize();

        Vector3 center = transform.position + Vector3.up * attackHeight + forward * attackRange;

        Collider[] hits = Physics.OverlapSphere(center, attackRadius);
        foreach (var hit in hits)
        {
            if (!hit.CompareTag("Enemy"))
            {
                continue;
            }

            Enemy enemy = hit.GetComponent<Enemy>();
            if (enemy != null)
            {
                enemy.EnemyTakeDamage(playerAttackDamage);
            }
        }
    }

    // [추가] 씬 뷰에서 공격 판정 범위를 눈으로 확인하기 위한 기즈모.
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
