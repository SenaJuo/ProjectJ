using UnityEngine;
namespace ProjectJ { 
    public class WeaponSwitcher : MonoBehaviour
    {
        [SerializeField] int currentWeapon = 0;

        private void Start()
        {
            SetWeaponActive();
        }

        private void Update()
        {
            int previousWeapon = currentWeapon;
            ScrollWheelChange();

            if(previousWeapon != currentWeapon)
            {
                SetWeaponActive();
            }
        }

        void ScrollWheelChange()
        {
            if (Input.GetAxis("Mouse ScrollWheel") > 0)
            {
                if (currentWeapon >= transform.childCount - 1)
                {
                    currentWeapon = 0;
                }
                else currentWeapon++;
            }

            if(Input.GetAxis("Mouse ScrollWheel") < 0)
            {
                if(currentWeapon <= 0)
                {
                    currentWeapon = transform.childCount - 1;
                }
                else
                {
                    currentWeapon--;
                }
            }
        }

        void SetWeaponActive()
        {
            int weaponIndex = 0;

            foreach(Transform weapon in transform)
            {
                if(weaponIndex == currentWeapon)
                {
                    weapon.gameObject.SetActive(true);
                }
                else
                {
                    weapon.gameObject.SetActive(false);
                }
                weaponIndex++;
            }
        }


    }
}
