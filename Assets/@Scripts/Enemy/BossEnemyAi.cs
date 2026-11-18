using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 근접 보스: Idle -> 패턴 선택 -> (예고 -> 공격 -> 후딜) -> Idle 순환
// 추격 상태는 따로 없고, 거리를 좁히는 동작은 패턴(접근/돌진/점프) 안에 들어 있다.
public class BossEnemyAi : MonoBehaviour
{
    private enum Pattern { Swing, Spin, Dash, JumpSlam }

    [Header("참조 (비워두면 자동으로 찾음)")]
    [SerializeField] private Transform player;      // 태그 "Player"
    [SerializeField] private Animator animator;

    [Header("아레나 (보스 시작 위치가 중심)")]
    [SerializeField] private float arenaRadius = 18f;

    [Header("패턴 선택 거리 - 칼로 바뀌면 여기부터 조정")]
    [SerializeField] private float closeDistance = 3.5f;   // 이 안이면 근접 패턴
    [SerializeField] private float farDistance = 8f;       // 이 밖이면 돌진/점프 위주

    [Header("공통")]
    [SerializeField] private float startDelay = 1.5f;
    [SerializeField] private Vector2 idleTime = new Vector2(0.8f, 1.5f);
    [SerializeField] private float turnSpeed = 360f;       // 초당 회전 각도
    [SerializeField] private float moveSpeed = 4f;         // 접근 이동 속도
    [SerializeField] private float aimLockTime = 0.2f;     // 공격 직전 조준 고정 시간

    [Header("2페이즈")]
    [SerializeField, Range(0f, 1f)] private float phase2HpRatio = 0.5f;
    [SerializeField] private float phase2TimeScale = 0.8f; // 예고/대기/후딜에 곱함 (작을수록 빠름)

    [Header("1. 내려치기 (부채꼴)")]
    [SerializeField] private float swingTelegraph = 0.7f;
    [SerializeField] private float swingRecovery = 1.0f;
    [SerializeField] private float swingDamage = 15f;
    [SerializeField] private float swingRange = 3.2f;
    [SerializeField] private float swingAngle = 100f;

    [Header("2. 회전 휘두르기 (원형)")]
    [SerializeField] private float spinTelegraph = 0.9f;
    [SerializeField] private float spinRecovery = 1.5f;
    [SerializeField] private float spinDamage = 20f;
    [SerializeField] private float spinRadius = 3.5f;

    [Header("3. 돌진 (직선)")]
    [SerializeField] private float dashTelegraph = 1.0f;
    [SerializeField] private float dashRecovery = 2.0f;
    [SerializeField] private float dashDamage = 25f;
    [SerializeField] private float dashSpeed = 18f;
    [SerializeField] private float dashMaxDistance = 14f;
    [SerializeField] private float dashHitRadius = 1.5f;

    [Header("4. 점프 내려찍기 (착지 범위)")]
    [SerializeField] private float slamTelegraph = 0.8f;
    [SerializeField] private float slamRecovery = 1.5f;
    [SerializeField] private float slamDamage = 20f;
    [SerializeField] private float slamRadius = 4f;
    [SerializeField] private float slamAirTime = 0.7f;
    [SerializeField] private float slamHeight = 4f;

    private EnemyHp enemyHp;
    private PlayerHp playerHp;
    private Vector3 arenaCenter;
    private float groundY;

    private Pattern lastPattern;
    private bool hasLast;
    private readonly List<Pattern> candidates = new List<Pattern>();
    private readonly HashSet<string> animParams = new HashSet<string>();

    private bool PlayerAlive
    {
        get
        {
            return player != null
                && player.gameObject.activeInHierarchy
                && (playerHp == null || playerHp.PlayerCurrentHp > 0f);
        }
    }

    private bool InPhase2
    {
        get
        {
            return enemyHp != null
                && enemyHp.EnemyCurrentHp <= GameManager.BossEnemyMaxHp * phase2HpRatio;
        }
    }

    private float Tempo { get { return InPhase2 ? phase2TimeScale : 1f; } }

    void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter p in animator.parameters)
                animParams.Add(p.name);
        }

        enemyHp = GetComponent<EnemyHp>();
        if (enemyHp != null) enemyHp.SetMaxHp(GameManager.BossEnemyMaxHp);

        if (player == null)
        {
            GameObject go = GameObject.FindGameObjectWithTag("Player");
            if (go != null) player = go.transform;
        }
        if (player != null) playerHp = player.GetComponentInParent<PlayerHp>();

        arenaCenter = transform.position;
        groundY = transform.position.y;
    }

    void OnEnable()
    {
        StartCoroutine(BossRoutine());
    }

    private IEnumerator BossRoutine()
    {
        yield return new WaitForSeconds(startDelay);

        while (true)
        {
            if (!PlayerAlive) { yield return null; continue; }

            yield return IdleRoutine(Random.Range(idleTime.x, idleTime.y) * Tempo);
            if (!PlayerAlive) continue;

            Pattern next = ChoosePattern();
            lastPattern = next;
            hasLast = true;

            switch (next)
            {
                case Pattern.Swing: yield return SwingRoutine(); break;
                case Pattern.Spin: yield return SpinRoutine(); break;
                case Pattern.Dash: yield return DashRoutine(); break;
                case Pattern.JumpSlam: yield return JumpSlamRoutine(); break;
            }
        }
    }

    // ---------- 패턴 선택 ----------
    private Pattern ChoosePattern()
    {
        float d = FlatDistance(player.position);
        candidates.Clear();

        if (d <= closeDistance)
        {
            candidates.Add(Pattern.Swing);
            candidates.Add(Pattern.Spin);
        }
        else if (d <= farDistance)
        {
            candidates.Add(Pattern.Swing);      // 접근 후 내려치기
            candidates.Add(Pattern.JumpSlam);
            candidates.Add(Pattern.Dash);
        }
        else
        {
            candidates.Add(Pattern.Dash);
            candidates.Add(Pattern.JumpSlam);
        }

        // 같은 패턴 연속 방지
        if (hasLast && candidates.Count > 1) candidates.Remove(lastPattern);

        return candidates[Random.Range(0, candidates.Count)];
    }

    // ---------- 패턴 ----------
    private IEnumerator SwingRoutine()
    {
        yield return ApproachTo(swingRange * 0.8f, 1.2f);
        yield return Telegraph(swingTelegraph * Tempo, "Swing");
        HitIfInArc(swingRange, swingAngle, swingDamage);

        // 2페이즈: 50% 확률로 후딜을 줄이고 바로 회전 휘두르기로 이어짐
        bool combo = InPhase2 && Random.value < 0.5f;
        yield return new WaitForSeconds(combo ? 0.3f : swingRecovery * Tempo);
        if (combo && PlayerAlive) yield return SpinRoutine();
    }

    private IEnumerator SpinRoutine()
    {
        yield return Telegraph(spinTelegraph * Tempo, "Spin");
        HitIfInRadius(transform.position, spinRadius, spinDamage);
        yield return new WaitForSeconds(spinRecovery * Tempo);
    }

    private IEnumerator DashRoutine()
    {
        yield return Telegraph(dashTelegraph * Tempo, "Dash");

        Vector3 dir = transform.forward;
        dir.y = 0f;
        dir.Normalize();

        float travelled = 0f;
        bool hit = false;

        while (travelled < dashMaxDistance)
        {
            float step = dashSpeed * Time.deltaTime;
            Vector3 before = transform.position;
            Move(dir * step);
            travelled += step;

            if (!hit && PlayerAlive && FlatDistance(player.position) <= dashHitRadius)
            {
                hit = true;
                HitIfInRadius(transform.position, dashHitRadius, dashDamage);
            }

            // 아레나 끝에 막히면 멈춤
            if ((transform.position - before).magnitude < step * 0.5f) break;
            yield return null;
        }

        yield return new WaitForSeconds(dashRecovery * Tempo);
    }

    private IEnumerator JumpSlamRoutine()
    {
        yield return Telegraph(slamTelegraph * Tempo, "JumpSlam");

        Vector3 start = transform.position;
        Vector3 target = ClampToArena(PlayerAlive ? player.position : start); // 점프 시작 시점의 위치로 고정

        Vector3 look = target - start;
        look.y = 0f;
        if (look.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(look);

        float t = 0f;
        while (t < slamAirTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / slamAirTime);
            Vector3 pos = Vector3.Lerp(start, target, k);
            pos.y = groundY + Mathf.Sin(k * Mathf.PI) * slamHeight;
            transform.position = pos;
            yield return null;
        }

        transform.position = target;
        HitIfInRadius(target, slamRadius, slamDamage);
        yield return new WaitForSeconds(slamRecovery * Tempo);
    }

    // ---------- 공통 동작 ----------
    private IEnumerator IdleRoutine(float duration)
    {
        float t = 0f;
        while (t < duration && PlayerAlive)
        {
            FaceTarget(turnSpeed * 0.5f * Time.deltaTime);
            t += Time.deltaTime;
            yield return null;
        }
    }

    // 예고: 애니메이션 트리거를 켜고, 끝나기 aimLockTime 전까지는 플레이어를 따라 돈다
    private IEnumerator Telegraph(float duration, string trigger)
    {
        SetTrigger(trigger);
        float t = 0f;
        while (t < duration)
        {
            if (!PlayerAlive) yield break;
            if (t < duration - aimLockTime) FaceTarget(turnSpeed * Time.deltaTime);
            t += Time.deltaTime;
            yield return null;
        }
    }

    private IEnumerator ApproachTo(float stopDistance, float maxTime)
    {
        float t = 0f;
        while (t < maxTime && PlayerAlive && FlatDistance(player.position) > stopDistance)
        {
            FaceTarget(turnSpeed * Time.deltaTime);
            Move(transform.forward * moveSpeed * Time.deltaTime);
            t += Time.deltaTime;
            yield return null;
        }
    }

    private void FaceTarget(float maxDegrees)
    {
        if (player == null) return;
        Vector3 dir = player.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, Quaternion.LookRotation(dir), maxDegrees);
    }

    private void Move(Vector3 delta)
    {
        transform.position = ClampToArena(transform.position + delta);
    }

    private Vector3 ClampToArena(Vector3 p)
    {
        Vector3 off = p - arenaCenter;
        off.y = 0f;
        if (off.magnitude > arenaRadius) p = arenaCenter + off.normalized * arenaRadius;
        p.y = groundY;
        return p;
    }

    private float FlatDistance(Vector3 p)
    {
        Vector3 d = p - transform.position;
        d.y = 0f;
        return d.magnitude;
    }

    // ---------- 피격 판정 (물리 충돌이 아닌 거리/각도 기반) ----------
    private void HitIfInArc(float range, float angle, float damage)
    {
        if (!PlayerAlive || playerHp == null) return;
        Vector3 to = player.position - transform.position;
        to.y = 0f;
        if (to.magnitude > range) return;
        if (Vector3.Angle(transform.forward, to) > angle * 0.5f) return;
        playerHp.PlayerTakeDamage(damage);
    }

    private void HitIfInRadius(Vector3 center, float radius, float damage)
    {
        if (!PlayerAlive || playerHp == null) return;
        Vector3 to = player.position - center;
        to.y = 0f;
        if (to.magnitude > radius) return;
        playerHp.PlayerTakeDamage(damage);
    }

    // 애니메이터에 그 이름의 Trigger가 없으면 조용히 건너뜀 (애니메이션 붙이기 전에도 동작)
    private void SetTrigger(string triggerName)
    {
        if (animator != null && animParams.Contains(triggerName))
            animator.SetTrigger(triggerName);
    }

    // 씬 뷰에서 보스를 선택하면 범위가 보임
    void OnDrawGizmosSelected()
    {
        Vector3 c = Application.isPlaying ? arenaCenter : transform.position;
        Gizmos.color = Color.white; Gizmos.DrawWireSphere(c, arenaRadius);
        Gizmos.color = Color.green; Gizmos.DrawWireSphere(transform.position, closeDistance);
        Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(transform.position, farDistance);
        Gizmos.color = Color.red; Gizmos.DrawWireSphere(transform.position, swingRange);
        Gizmos.color = Color.magenta; Gizmos.DrawWireSphere(transform.position, spinRadius);
    }
}