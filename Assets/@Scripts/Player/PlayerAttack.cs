using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerAttack : MonoBehaviour
{
    [SerializeField] private float PlayerDamage = 15.0f;
    [SerializeField] private float hitDelay = 0.25f;
    [SerializeField] private float attackRadius = 0.8f;
    [SerializeField] private float handForwardOffset = 0.65f;
    [SerializeField] private float attackHeight = 1.0f;
    [SerializeField] private LayerMask enemyLayers = ~0;

    public void Attack()
    {
        StartCoroutine(AttackAtHitFrame());
    }

    private IEnumerator AttackAtHitFrame()
    {
        if (hitDelay > 0f)
        {
            yield return new WaitForSeconds(hitDelay);
        }

        Vector3 center = transform.position
            + Vector3.up * attackHeight
            + transform.forward * handForwardOffset;
        Collider[] hits = Physics.OverlapSphere(center, attackRadius, enemyLayers, QueryTriggerInteraction.Collide);
        HashSet<EnemyHp> hitEnemies = new HashSet<EnemyHp>();

        foreach (Collider hit in hits)
        {
            EnemyHp enemy = hit.GetComponentInParent<EnemyHp>();
            if (enemy != null && hitEnemies.Add(enemy))
            {
                PlayerEnemyAttack(enemy);
            }
        }
    }

    public void PlayerEnemyAttack(EnemyHp _target)
    {
        if (_target == null)
        {
            return;
        }

        _target.EnemyTakeDamage(PlayerDamage);
        Debug.Log($"공격 성공! {_target.name}에게 {PlayerDamage} 피해");
    }
}
