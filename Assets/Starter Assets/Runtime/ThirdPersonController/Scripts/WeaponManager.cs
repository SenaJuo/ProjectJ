using System.Collections;
using UnityEngine;
namespace ProjectJ{
    public class WeaponManager : MonoBehaviour
    {
        public Transform gun;
        [SerializeField] float range = 100f;
        [SerializeField] float damage = 10f;
        private LineRenderer lr = null;
        private void Awake()
        {
            lr = GetComponent<LineRenderer>();
        }
        private void Update()
        {
            if (Input.GetMouseButtonDown(0))
            {
                Shoot();
            }
        }

        void Shoot()
        {
            Ray ray = new Ray(Camera.main.transform.position + Camera.main.transform.forward * 0.3f, Camera.main.transform.forward);
            Vector3 end = ray.origin + ray.direction * range;
            if(Physics.Raycast(ray, out RaycastHit hit, range))
            {
                end = hit.point;
            }

            lr.SetPosition(0, gun.position);
            lr.SetPosition(1, end);
            lr.enabled = true;

            StopAllCoroutines();
            StartCoroutine(HideLine());
        }

        IEnumerator HideLine()
        {
            yield return new WaitForSeconds(0.15f);
            lr.enabled = false;
        }
    }
}