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
        }
    
        private void Update()
        {
            if (playerAnimation != null)
            {
                playerAnimation.GetSetFloat("Move speed", playerController.MoveBlend);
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
                playerAnimation.Punch();
            }
        }

        public void PlayerTakeDamage(float _damage)
        {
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
