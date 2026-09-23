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
    private const string RunningJumpState = "Jump";
    private const string StandingJumpState = "Jumping";
    private const float JumpTransitionDuration = 0.1f;

    private Animator animator = null;
    private int punchLayerIndex = -1;
    private float[] comboClipLengths;

    // [추가] 펀치 모션이 실제로 "맞는 순간"에 호출되는 이벤트.
    // Player.cs가 여기에 PlayerAttack.DoAttack을 연결해준다.
    // 이렇게 하면 콤보 1타/2타/3타마다 각각 한 번씩만 타격 판정이 들어간다.
    public System.Action OnPunchHit;

    // [추가] 펀치 콤보가 진행 중인지.
    // 명조를 비롯한 액션게임은 공격에 경직(commitment)이 있어서, 공격 중에는
    // 이동키로 빠져나갈 수 없다(회피/스왑 같은 별도 캔슬 수단만 허용).
    // PlayerController가 이 값을 보고 이동을 멈춘다.
    public bool IsAttacking
    {
        get { return comboStep > 0; }
    }

    // [추가] 클립 길이 대비 타격 판정 시점(0~1).
    // 예전에 Punching 클립을 프레임 단위로 샘플링했을 때 주먹이 가장 뻗은 지점이
    // 대략 클립의 절반 부근이었다. 그 타이밍에 맞춰 0.45로 잡았다.
    private const float HitTimingRatio = 0.45f;

    private int comboStep = 0;
    private bool nextQueued = false;
    private Coroutine comboRoutine = null;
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
        animator.CrossFade(PunchIdleState, ComboTransitionDuration, punchLayerIndex, 0f);
        animator.SetLayerWeight(punchLayerIndex, 0f);
        comboRoutine = null;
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
