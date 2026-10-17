using System.Collections;
using UnityEngine;
namespace ProjectJ { 
    public class Weapon : MonoBehaviour
    {
        //public float switchDelay = 1f;
        //public GameObject[] weapon;

        //private int index = 0;
        //private bool isSwitching = false;

        //private void Start()
        //{
        //    InitializeWeapon();
        //}

        //private void Update()
        //{
        //    WheelChange();
        //}


        //void WheelChange()
        //{
        //    if(Input.GetAxis("Mouse ScrollWheel") > 0 && !isSwitching)
        //    {
        //        index++;
        //        if (index >= weapon.Length)
        //            index = 0;
        //        StartCoroutine(SwitchDelay(index));
        //        Debug.Log("휠!");
        //    }

        //    if(Input.GetAxis("Mouse ScrollWheel") <0 && !isSwitching)
        //    {
        //        index--;
        //        if (index < 0)
        //            index = weapon.Length - 1;
        //        StartCoroutine(SwitchDelay(index));
        //        Debug.Log("휠2222!");
        //    }
        //}

        //void InitializeWeapon()
        //{
        //    for (int i = 0; i<weapon.Length; i++)
        //    {
        //        weapon[i].SetActive(false);
        //    }
        //    weapon[0].SetActive(true);
        //    index = 0;
        //}

        //private IEnumerator SwitchDelay(int newIndex)
        //{
        //    isSwitching = true;
        //    SwitchWeapons(newIndex);
        //    yield return new WaitForSeconds(switchDelay);
        //    isSwitching = false;
        //}

        //private void SwitchWeapons(int newIndex)
        //{
        //    for(int i=0; i<weapon.Length; i++)
        //    {
        //        weapon[i].SetActive(false);
        //    }
        //    weapon[newIndex].SetActive(true);
        //}

        public GameObject weaponObject; // 비활성화할 무기 오브젝트
        public bool IsEquipped => weaponObject != null && weaponObject.activeSelf;

        void Update()
        {
            MouseControll();
        }
        void MouseControll()
        {
            // 예: V키를 누르면 무기 장착 비활성화 (숨기기)
            if (Input.GetAxis("Mouse ScrollWheel") < 0)
            {
                UnEquipWeapon();
                Debug.Log("1");
            }

            if (Input.GetAxis("Mouse ScrollWheel") > 0)
            {
                EquipWeapon();
                Debug.Log("2");
            }
        }

        public void UnEquipWeapon()
        {
            if (weaponObject != null)
            {
                weaponObject.SetActive(false); // 무기 비활성화
            }
        }

       public void EquipWeapon()
        {
            if(weaponObject != null)
            {
               weaponObject.SetActive(true);
            }
        }
    }
}