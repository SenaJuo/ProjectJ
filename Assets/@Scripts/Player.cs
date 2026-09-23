using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
namespace ProjectJ { 
public class Player : MonoBehaviour
{
        private float playerHp = 100f;
        private float maxHp = 100f;
    private PlayerController playerController = null;
    private PlayerAnimation playerAnimation = null;
    private bool wasJumping = false;
        //[SerializeField] float range = 100f;
    private Weapon weapon = null;
        
        // [추가] 펀치 타격 판정을 담당하는 컴포넌트.
        private PlayerAttack playerAttack = null;

        // [추가] 공격 순간 근처 적으로 조준을 유도해주는 컴포넌트.
        private LockOnSystem lockOnSystem = null;

        private void Awake()
        {
            playerAnimation = GetComponentInChildren<PlayerAnimation>();
            playerController = GetComponent<PlayerController>();
            weapon = GetComponentInChildren<Weapon>();

            // [추가] 펀치 애니메이션의 타격 시점(OnPunchHit)에 실제 데미지 판정을 연결한다.
            // 이렇게 하면 "좌클릭 -> 펀치 모션 -> 주먹이 뻗는 순간 데미지" 순서가 맞물린다.
            // 콤보 2타, 3타도 각 단계의 타격 시점마다 자동으로 한 번씩 호출된다.
            playerAttack = GetComponent<PlayerAttack>();
            playerAnimation.OnPunchHit += playerAttack.DoAttack;

            // [추가] 명조식 소프트 락온(반자동 조준).
            lockOnSystem = GetComponent<LockOnSystem>();
        }
    
        private void Update()
        {
            if (playerAnimation != null)
            {
                playerAnimation.GetSetFloat("Move speed", playerController.MoveBlend);
                // [추가] 마우스 우클릭 회피.
                // 공격보다 먼저 확인해야 공격 중에도 회피로 캔슬할 수 있다.
                if (Input.GetMouseButtonDown(1))
                {
                    playerController.TryDodge();
                }

                if (!weapon.IsEquipped) {
                Hook();
                }
                if (playerController.JustJumped)
                {
                    playerAnimation.Jump(playerController.IsRunning);
                    wasJumping = true;
                }
                else if (wasJumping && playerController.characterController.isGrounded)
                {
                    playerAnimation.Land();
                    wasJumping = false;
                }
            }

            HealHp();
        }

        void Hook()
        {
            if (Input.GetMouseButtonDown(0))
            {
                // [추가] 펀치 모션을 재생하기 '전에' 조준부터 잡는다.
                // 그래야 주먹이 뻗어나가는 동안 캐릭터가 이미 적을 향해 돌아가 있다.
                if (lockOnSystem != null)
                {
                    lockOnSystem.OnAttackInput();
                }

                playerAnimation.Punch();
            }
        }

        public void PlayerTakeDamage(float _damage)
        {
            // [추가] 회피 무적 시간 중에는 피해를 무시한다.
            // 이게 없으면 회피가 그냥 '구르는 모션'일 뿐 방어 수단이 되지 못한다.
            if (playerController != null && playerController.IsInvincible)
            {
                Debug.Log("회피 성공! 피해 무시");
                return;
            }

            playerHp -= _damage;
            if(playerHp > 0)
            {
                Debug.Log("현재 Player의 체력 : " + playerHp);
            }
            if (playerHp <= 0)
            {
                gameObject.SetActive(false);
            }
        }
        private void HealHp()
        {
            if (Input.GetKeyDown(KeyCode.Alpha5))
            {
                playerHp += 5;
                    if (playerHp >= maxHp)
                    {
                        playerHp = maxHp;
                    }
                Debug.Log("회복 후 체력 : " + playerHp);
            }
        }
        

        
    }
}
