using UnityEditor.Build.Content;
using UnityEngine;

public class PlayerAttack : MonoBehaviour
{
    Animator animator = null;
    private void Awake()
    {
        animator = GetComponent<Animator>();
    }
    private void Start()
    {
        
    }
    private void Update()
    {
        PlayerPunch();
    }
    public void PlayerPunch()
    {
        if (Input.GetMouseButtonDown(0))
        {
            animator.SetTrigger("Punch");
            Debug.Log("0");
        }
    }
}
