using UnityEngine;

namespace ProjectJ
{
    public class PlayerLook : MonoBehaviour
    {
        public float mouseSensitivity = 200f;
        public Transform cameraTarget;

        float xRotation = 0f;
        float yRotation = 0f;

        void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            yRotation = cameraTarget.eulerAngles.y;
        }

        void Update()
        {
            float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity * Time.deltaTime;
            float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity * Time.deltaTime;

            yRotation += mouseX;

            xRotation -= mouseY;
            xRotation = Mathf.Clamp(xRotation, -60f, 30f);

            // 월드 기준 회전을 직접 지정 - Player(부모)가 회전해도 카메라가 보는 방향은
            // 마우스 입력값만으로 고정되도록 함 (부모-자식 회전 되먹임 방지)
            cameraTarget.rotation = Quaternion.Euler(xRotation, yRotation, 0f);
        }
    }
}
