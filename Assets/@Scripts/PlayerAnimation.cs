using System.Collections;
using UnityEngine;
namespace ProjectJ {
public class PlayerAnimation : MonoBehaviour
{
    private static readonly string[] ComboStates = { "Punching", "Right Punching", "Hook" };
    private const string PunchIdleState = "Empty";
    private const float ComboTransitionDuration = 0.1f;

    private const int BaseLayerIndex = 0;
    private const string LocomotionState = "Blend Tree";
    private const string RollState = "Roll";
    private const string RunningJumpState = "Jump";
    private const string StandingJumpState = "Jumping";
    private const float JumpTransitionDuration = 0.1f;
    private const float RollTransitionDuration = 0.05f;   // 회피는 즉각 반응해야 하므로 짧게

    private Animator animator = null;
    private int punchLayerIndex = -1;
    private float[] comboClipLengths;

    // [추가] 펀치 모션이 실제로 "맞는 순간"에 호출되는 이벤트.
    // Player.cs가 여기에 PlayerAttack.DoAttack을 연결해준다.
    // 이렇게 하면 콤보 1타/2타/3타마다 각각 한 번씩만 타격 판정이 들어간다.
    public System.Action OnPunchHit;

    // 펀치 콤보가 진행 중인지.
    public bool IsAttacking
    {
        get { return comboStep > 0; }
    }

    // [변경] 이동 잠금은 IsAttacking과 분리했다.
    //
    // 처음엔 콤보가 끝날 때까지(IsAttacking) 통째로 묶었는데,
    // 클립이 1.0~1.9초라 3타를 다 치면 3.93초나 못 움직여서 너무 답답했다.
    // (일반적인 액션게임 약공격 경직은 0.3~0.5초)
    //
    // 게다가 펀치는 상체 마스크 레이어에서 재생되므로 다리는 자유롭다.
    // 즉 이동을 풀어줘도 그림이 깨지지 않는다.
    //
    // 그래서 각 타격의 '앞부분'만 짧게 잠근다. 소프트 락온이 캐릭터를
    // 타겟 쪽으로 돌리는 동안만 막으면 화면이 흔들리는 문제는 그대로 막힌다.
    public bool IsMovementLocked { get; private set; }

    [Tooltip("공격 1타당 이동이 잠기는 시간(초). 0이면 잠금 없음.")]
    [SerializeField] private float moveLockDuration = 0.3f;

    // [추가] 클립 길이 대비 타격 판정 시점(0~1).
    // 예전에 Punching 클립을 프레임 단위로 샘플링했을 때 주먹이 가장 뻗은 지점이
    // 대략 클립의 절반 부근이었다. 그 타이밍에 맞춰 0.45로 잡았다.
    private const float HitTimingRatio = 0.45f;

    private int comboStep = 0;
    private bool nextQueued = false;
    private Coroutine comboRoutine = null;
    private Coroutine moveLockRoutine = null;
    private bool isJumping = false;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        punchLayerIndex = animator.GetLayerIndex("Punch");

        comboClipLengths = new float[ComboStates.Length];
        var clips = animator.runtimeAnimatorController.animationClips;
        for (int i = 0; i < ComboStates.Length; i++)
        {
            foreach (var clip in clips)
            {
                if (clip.name == ComboStates[i])
                {
                    comboClipLengths[i] = clip.length;
                    break;
                }
            }
        }
    }

    private const float MoveSpeedDampTime = 0.15f;

    public void GetSetFloat(string _name, float _float)
    {
        if (_name == "Move speed")
        {
            animator.SetFloat(_name, _float, MoveSpeedDampTime, Time.deltaTime);
        }
        else
        {
            animator.SetFloat(_name, _float);
        }
    }

    public void GetSetTrigger(string _event)
    {
        animator.SetTrigger(_event);
    }

    public void Punch()
    {
        if (punchLayerIndex < 0)
        {
            return;
        }

        if (comboStep == 0)
        {
            comboStep = 1;
            animator.SetLayerWeight(punchLayerIndex, 1f);
            animator.CrossFade(ComboStates[0], ComboTransitionDuration, punchLayerIndex, 0f);
            comboRoutine = StartCoroutine(ComboRoutine());
        }
        else if (comboStep < ComboStates.Length)
        {
            nextQueued = true;
        }
    }

    private IEnumerator ComboRoutine()
    {
        while (true)
        {
            float length = comboClipLengths[comboStep - 1];

            // [추가] 타격이 시작될 때마다 짧은 이동 잠금을 건다.
            // 콤보 타이밍과 얽지 않고 독립 타이머로 돌려야
            // moveLockDuration 설정값이 그대로 지켜진다.
            // (콤보 흐름에 끼워 넣었더니 타격 시점까지는 무조건 잠겨서,
            //  클립이 긴 Hook은 0.86초나 묶였다.)
            StartMoveLock();

            // [변경] 예전에는 클립 길이만큼 통째로 기다렸는데,
            // 이제 "타격 시점"에서 한 번 끊어서 OnPunchHit을 쏘고 나머지를 마저 기다린다.
            // 주먹을 내지르는 도중에 데미지가 들어가야 자연스럽기 때문.
            float hitTime = length * HitTimingRatio;
            yield return new WaitForSeconds(hitTime);

            if (OnPunchHit != null)
            {
                OnPunchHit();
            }

            yield return new WaitForSeconds(length - hitTime);

            if (nextQueued && comboStep < ComboStates.Length)
            {
                nextQueued = false;
                animator.CrossFade(ComboStates[comboStep], ComboTransitionDuration, punchLayerIndex, 0f);
                comboStep++;
                continue;
            }

            break;
        }

        nextQueued = false;
        comboStep = 0;
        IsMovementLocked = false;   // 콤보가 끝나면 반드시 풀어준다
        animator.CrossFade(PunchIdleState, ComboTransitionDuration, punchLayerIndex, 0f);
        animator.SetLayerWeight(punchLayerIndex, 0f);
        comboRoutine = null;
    }

    // 콤보 타이밍과 독립적으로 도는 이동 잠금 타이머.
    // 콤보 2타/3타가 이어지면 그때마다 다시 걸린다.
    private void StartMoveLock()
    {
        if (moveLockDuration <= 0f)
        {
            IsMovementLocked = false;
            return;
        }

        if (moveLockRoutine != null)
        {
            StopCoroutine(moveLockRoutine);
        }
        moveLockRoutine = StartCoroutine(MoveLockRoutine());
    }

    private IEnumerator MoveLockRoutine()
    {
        IsMovementLocked = true;
        yield return new WaitForSeconds(moveLockDuration);
        IsMovementLocked = false;
        moveLockRoutine = null;
    }

    // [추가] 회피 구르기 재생.
    // 명조가 경직을 두고도 답답하지 않은 이유가 이것이다.
    // 공격 중이었다면 콤보를 끊고 회피로 빠져나간다(dodge cancel).
    public void Roll()
    {
        CancelCombo();
        animator.CrossFade(RollState, RollTransitionDuration, BaseLayerIndex, 0f);
    }

    // 회피가 끝나면 다시 로코모션으로 돌아온다.
    public void EndRoll()
    {
        animator.CrossFade(LocomotionState, RollTransitionDuration, BaseLayerIndex, 0f);
    }

    // [추가] 진행 중인 펀치 콤보를 즉시 중단한다.
    // 코루틴만 멈추면 상태가 남으므로, 레이어 가중치와 플래그까지 되돌려야
    // 다음 공격이 정상적으로 시작된다.
    public void CancelCombo()
    {
        if (comboRoutine != null)
        {
            StopCoroutine(comboRoutine);
            comboRoutine = null;
        }

        if (moveLockRoutine != null)
        {
            StopCoroutine(moveLockRoutine);
            moveLockRoutine = null;
        }

        nextQueued = false;
        comboStep = 0;
        IsMovementLocked = false;

        if (punchLayerIndex >= 0)
        {
            animator.CrossFade(PunchIdleState, ComboTransitionDuration, punchLayerIndex, 0f);
            animator.SetLayerWeight(punchLayerIndex, 0f);
        }
    }

    public void Jump(bool isRunning)
    {
        if (isJumping)
        {
            return;
        }

        isJumping = true;
        string state = isRunning ? RunningJumpState : StandingJumpState;
        animator.CrossFade(state, JumpTransitionDuration, BaseLayerIndex, 0f);
    }

    public void Land()
    {
        if (!isJumping)
        {
            return;
        }

        isJumping = false;
        animator.CrossFade(LocomotionState, JumpTransitionDuration, BaseLayerIndex, 0f);
    }
}
}
