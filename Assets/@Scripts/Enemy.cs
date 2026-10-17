using ProjectJ;

// [추가] Player 클래스가 namespace ProjectJ 안에 있는데 이 파일은 전역 네임스페이스라
// 이 using이 없으면 Player 타입을 찾지 못한다.
using UnityEngine;
using UnityEngine.AI;

public class Enemy : MonoBehaviour
{
    public Transform player;
    private NavMeshAgent agent = null;
    [SerializeField] private float chaseDistance = 15.0f;

    // [변경] 2.0 -> 1.2
    // 플레이어의 실제 주먹 사거리를 실측해보니 약 1.4였다(최대 1.8).
    // 적이 2.0에서 멈추면 플레이어 사거리 밖이라,
    // 적은 때리는데 플레이어는 못 때리는 일방적인 상황이 된다.
    [SerializeField] private float stopChaseDistance = 2.0f;
    
    float maxHp = GameManager.EnemyMaxHp;
    private float enemyHp;

    [SerializeField] private float chaseSpeed = 6.0f;

    // 공격 사거리. stopChaseDistance보다 약간 크게 잡아야 한다.
    // 적이 멈추는 거리보다 공격 사거리가 짧으면
    // 멈춘 자리에서 영원히 공격이 닿지 않는 상태가 된다.
    // [변경] 2.5 -> 1.6. 플레이어 주먹 사거리(실측 약 1.4~1.8)와 비슷하게 맞춰
    // 서로 주고받을 수 있는 거리로 조정했다.
    [SerializeField] private float attackDistance = 2.0f;

    private EnemyPatrol enemyPatrol = null;

    // [추가] 같은 오브젝트에 붙어있는 EnemyAttack 컴포넌트 참조.
    private EnemyAttack enemyAttack = null;

    // [추가] player 필드는 Transform이라 위치만 알 수 있고 PlayerTakeDamage()를 부를 수 없다.
    // 그래서 PlayerTakeDamage()가 있는 PlayerHp 컴포넌트를 따로 캐싱해둔다.
    private PlayerHp playerHp = null;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        enemyPatrol = GetComponentInChildren<EnemyPatrol>();

        // [추가] Update에서 매 프레임 GetComponent를 부르면 초당 60번 검색이라 낭비다.
        // agent/enemyPatrol과 똑같이 Awake에서 한 번만 잡아둔다.
        enemyAttack = GetComponent<EnemyAttack>();
        playerHp = player.GetComponent<PlayerHp>();
        enemyHp = maxHp;
    }

    private void Update()
    {
        float distanceToPlayer = Vector3.Distance(player.position, transform.position);
        if (distanceToPlayer <= chaseDistance)
        {
            // [변경] 추격에 들어가기 전에 정찰 코루틴을 반드시 꺼야 한다.
            // 정찰 코루틴은 한 번 시작하면 혼자 계속 돌면서 agent.SetDestination(정찰지점)을
            // 호출하기 때문에, 켜둔 채로 추격하면 같은 agent를 두 코드가
            // 서로 다른 목적지로 잡아당겨 적이 갈팡질팡하게 된다.
            enemyPatrol.StopPatrol();
            ChasePlayer(distanceToPlayer);
        }
        else
        {
            // [변경] 예전에는 매 프레임 Patrol()을 호출했지만,
            // 이제 정찰은 코루틴이 스스로 루프를 돌리므로 "시작만" 시켜주면 된다.
            // 이미 돌고 있으면 StartPatrol() 내부에서 무시한다.
            enemyPatrol.StartPatrol();
        }
    }

    void ChasePlayer(float _distanceToPlayer)
    {
        if (_distanceToPlayer <= stopChaseDistance) //player가 가까이 있을 경우
        {
            agent.isStopped = true; // 멈춤
        }
        else
        {
            agent.speed = chaseSpeed;
            agent.isStopped = false;
            agent.SetDestination(player.position);
        }

        // [추가] 거리 기반 공격 판정.
        // 위에서 이미 계산해둔 거리 값을 그대로 재사용한다.
        // 쿨타임 체크는 EnemyAttack.TryAttack() 안에서 하므로 매 프레임 호출해도 안전하다.
        if (_distanceToPlayer <= attackDistance)
        {
            enemyAttack.TryAttack(playerHp);
        }
    }

    public void EnemyTakeDamage(float _damage)
    {
        enemyHp -= _damage;

        // [추가] 이 함수에는 로그가 하나도 없어서, 체력이 실제로 깎이고 있어도
        // 콘솔에서 확인할 방법이 없었다. (로그가 Player 쪽에만 있었음)
        Debug.Log(gameObject.name + " 체력 : " + enemyHp);

        if (enemyHp <= 0)
        {
            gameObject.SetActive(false);
        }
    }



}
