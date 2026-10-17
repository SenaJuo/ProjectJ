using UnityEngine;

public class PlayerHp : MonoBehaviour
{
    float playerHp = GameManager.PlayerMaxHp;
    Animator animator = null;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        animator = GetComponent<Animator>();
    }

    // Update is called once per frame
    void Update()
    {
        
    }
    public void PlayerTakeDamage(float _damage)
    {
        //// [추가] 회피 무적 시간 중에는 피해를 무시한다.
        //// 이게 없으면 회피가 그냥 '구르는 모션'일 뿐 방어 수단이 되지 못한다.
        //if (playerController != null && playerController.IsInvincible)
        //{
        //    Debug.Log("회피 성공! 피해 무시");
        //    return;
        //}

        playerHp -= _damage;
        if (playerHp > 0)
        {
            Debug.Log("현재 Player의 체력 : " + playerHp);
        }
        if (playerHp <= 0)
        {
            gameObject.SetActive(false);
        }
    }
}
