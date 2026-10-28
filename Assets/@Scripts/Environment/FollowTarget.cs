using UnityEngine;

// Keeps weather emitters around the camera without parenting them under a prefab instance.
public class FollowTarget : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private bool followYaw = true;

    private void LateUpdate()
    {
        if (target == null)
        {
            return;
        }

        transform.position = target.position;
        if (followYaw)
        {
            transform.rotation = Quaternion.Euler(0f, target.eulerAngles.y, 0f);
        }
    }
}
