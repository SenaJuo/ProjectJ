using UnityEngine;

// Trigger inside the collapsed shrine doorway. Stepping in fades out and moves the player to the arena scene.
[RequireComponent(typeof(Collider))]
public class ShrinePortal : MonoBehaviour
{
    [SerializeField] private string targetScene = "BossArena";
    [SerializeField] private float fadeDuration = 1.2f;
    [SerializeField] private float holdDuration = 0.4f;

    private bool triggered;

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (triggered || !other.CompareTag("Player"))
        {
            return;
        }

        triggered = true;
        ScreenFader.LoadScene(targetScene, fadeDuration, holdDuration);
    }
}
