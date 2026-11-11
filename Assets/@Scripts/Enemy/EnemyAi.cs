using UnityEngine;
using UnityEngine.AI;

public class EnemyAi : MonoBehaviour
{
    public Transform player;
    Animator animator = null;
    NavMeshAgent agent = null;

    public enum EnemyState
    {
        Idle,
        Chase,
        Attack
    }

    private float chaseDistance = 15.0f;
    private float attackDistance = 2.0f;

    private float chaseSpeed = 6.0f;
    

    public EnemyState currentState = EnemyState.Idle;

    public float distance;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    private EnemyPatrol enemyPatrol = null;
    private EnemyAttack enemyAttack = null;
    private PlayerHp playerHp = null;

    private void Awake()
    {
        enemyPatrol = GetComponent<EnemyPatrol>();
        enemyAttack = GetComponent<EnemyAttack>();

        player = GameObject.FindGameObjectWithTag("Player").transform;
        playerHp = player.GetComponent<PlayerHp>();
    }
    void Start()
    {
        animator = GetComponent<Animator>();
        agent = GetComponent<NavMeshAgent>();
        
    }

    // Update is called once per frame
    void Update()
    {
        if (playerHp == null)
            return;

        // 플레이어가 사망했다면
        if (playerHp.PlayerCurrentHp <= 0)
        {
            CheckState();
            return;
        }

        if (player == null || !player.gameObject.activeInHierarchy)
            return;

        distance = Vector3.Distance(transform.position, player.position);

        CheckState();
    }

    void CheckState()
    {
        if(playerHp.PlayerCurrentHp <=0)
        {
            currentState = EnemyState.Idle;
        }
        if (distance <= attackDistance)
        {
            currentState = EnemyState.Attack;
            enemyAttack.TryAttack(playerHp);
        }
        else if (distance <= chaseDistance)
        {
            currentState = EnemyState.Chase;
        }
        else
        {
            currentState = EnemyState.Idle;
        }
        switch (currentState)
        {
            case EnemyState.Idle:
                Debug.Log("Idle 진입");
                agent.isStopped = false;
                enemyPatrol.StartPatrol();
                break;
            case EnemyState.Chase:
                Debug.Log("Chase 진입");
                agent.isStopped = false;
                agent.speed = chaseSpeed;

                enemyPatrol.StopPatrol();
                agent.SetDestination(player.position);
                break;
            case EnemyState.Attack:
                enemyPatrol.StopPatrol();
                agent.isStopped = true;
                Debug.Log("공격중");

                break;
        }
    }

}
