using System;
using UnityEngine;

public class EnemyHp : MonoBehaviour
{
    private float enemyHp = GameManager.EnemyMaxHp;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void EnemyTakeDamage(float _damage)
    {
        enemyHp -= _damage;
        if(enemyHp > 0)
        {
            Debug.Log("현재 적 체력 : " + enemyHp);
        }
        if(enemyHp <= 0)
        {
            gameObject.SetActive(false);
        }
    }


}