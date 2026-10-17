using ProjectJ;
using StarterAssets;
using UnityEngine;

public class EnemyAttack : MonoBehaviour
{
    // [변경] OnCollisionEnter 방식을 전부 걷어냈다.
    // 적은 NavMeshAgent가 transform을 직접 옮기는 방식이고 Rigidbody도 없어서
    // 플레이어(CharacterController)와 물리 충돌 이벤트가 아예 발생하지 않았다.
    // 실제로 플레이 모드에서 몸을 겹쳐봐도 OnCollisionEnter가 한 번도 호출되지 않는 걸 확인했다.
    // 그래서 충돌 콜백 대신 Enemy.cs가 거리로 판정해서 TryAttack()을 불러주는 구조로 바꿨다.

    [SerializeField] private float enemyAttackDamage = 7f;

    // [추가] 공격 간격(초).
    // Update는 초당 60번 이상 돌기 때문에 쿨타임이 없으면
    // 사거리 안에 서 있는 동안 초당 420 데미지가 들어가서 플레이어가 즉사한다.
    [SerializeField] private float attackCooldown = 1.0f;

    // [추가] 마지막으로 공격한 시각.
    // 게임 시작 직후에도 바로 공격할 수 있도록 충분히 과거 값으로 초기화한다.
    private float lastAttackTime = -999f;

    // [추가] Enemy.cs가 "사거리 안에 들어왔다"고 판단했을 때 호출해주는 진입점.
    // 쿨타임 관리는 이 안에서 하므로, 호출하는 쪽은 매 프레임 불러도 안전하다.
    public void TryAttack(PlayerHp _target)
    {
        if (_target == null)
        {
            return;
        }

        if (Time.time < lastAttackTime + attackCooldown)
        {
            return;
        }

        lastAttackTime = Time.time;
        _target.PlayerTakeDamage(enemyAttackDamage);
    }
}
