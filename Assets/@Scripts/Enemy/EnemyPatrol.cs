using System.Collections;
using UnityEngine;
using UnityEngine.AI;

public class EnemyPatrol : MonoBehaviour
{
    private NavMeshAgent agent = null;

    public Transform[] patrolPoints;
    private int currentPatrolIndex = 0;
    private float patrolSpeed = 3.5f;

    // [추가] 정찰 지점에 도착한 뒤 다음 지점으로 출발하기까지 쉬는 시간.
    [SerializeField] private float waitTimeAtPoint = 2.0f;

    // [추가] 도착 판정 거리. 기존에 하드코딩돼 있던 0.5f를 필드로 뺐다.
    [SerializeField] private float arriveDistance = 0.5f;

    // [추가] 실행 중인 정찰 코루틴 참조.
    // Enemy.cs가 추격으로 전환할 때 이걸로 콕 집어 멈춘다.
    // (StopAllCoroutines를 쓰면 나중에 다른 코루틴이 추가됐을 때 같이 꺼져버린다)
    private Coroutine patrolRoutine = null;

    // [추가] 지금 정찰 중인지. Enemy.cs가 중복 시작을 막는 데 쓴다.
    public bool IsPatrolling => patrolRoutine != null;

    private void Awake()
    {
        agent = GetComponentInParent<NavMeshAgent>();
    }

    // [변경] Start()에서 무작정 시작하지 않는다.
    // 정찰을 켜고 끄는 주체는 Enemy.cs(상태 판단을 하는 쪽)여야 한다.
    // 여기서 켜두면 추격 중에도 정찰 코루틴이 살아남아
    // agent.SetDestination()을 서로 다른 목적지로 호출하며 충돌한다.

    // [추가] 정찰 시작. 이미 돌고 있으면 무시한다.
    public void StartPatrol()
    {
        Debug.Log("StartPatrol 호출");

        if (patrolRoutine != null)
        {
            Debug.Log("이미 순찰 중");
            return;
        }

        if (patrolPoints == null || patrolPoints.Length == 0)
        {
            Debug.Log("순찰 지점 없음");
            return;
        }

        patrolRoutine = StartCoroutine(PatrolRoutine());
    }
    // [추가] 정찰 중단. Enemy.cs가 추격으로 넘어갈 때 호출한다.
    public void StopPatrol()
    {
        Debug.Log("StopPatrol 호출");

        if (patrolRoutine == null)
        {
            Debug.Log("이미 순찰 중단 상태");
            return;
        }

        StopCoroutine(patrolRoutine);
        patrolRoutine = null;

        Debug.Log("순찰 코루틴 중단 완료");
    }

    // [변경] 기존 Patrol()은 "매 프레임 호출되어 도착했는지 한 번 검사하는" 구조였다.
    // 그래서 IEnumerator로 바꿔도 한 사이클만 돌고 끝나버렸다.
    // 이제는 코루틴이 while 루프로 정찰 전체를 직접 소유한다.
    // 시작은 딱 한 번, 이후로는 스스로 돌아간다.
    private IEnumerator PatrolRoutine()
    {
        while (true)
        {
            // 1. 현재 지점으로 출발
            agent.speed = patrolSpeed;
            agent.isStopped = false;
            agent.SetDestination(patrolPoints[currentPatrolIndex].position);

            // 2. 경로 계산이 끝날 때까지 대기.
            //    SetDestination 직후에는 아직 경로가 없어서 remainingDistance가 0으로 나온다.
            //    이걸 안 기다리면 "출발하자마자 도착했다"고 오판한다.
            //    (기존 코드가 0번 지점을 건너뛰고 1번부터 시작하던 원인)
            while (agent.pathPending)
            {
                yield return null;
            }

            // 3. 실제로 도착할 때까지 매 프레임 대기
            while (agent.remainingDistance > arriveDistance)
            {
                yield return null;
            }

            // 4. 도착했으니 잠시 쉰다 (두리번거리는 느낌)
            yield return new WaitForSeconds(waitTimeAtPoint);

            // 5. 다음 지점으로.
            //    증가를 마지막에 두기 때문에 정찰은 0번 지점부터 정상적으로 시작된다.
            currentPatrolIndex = (currentPatrolIndex + 1) % patrolPoints.Length;
        }
    }
}
