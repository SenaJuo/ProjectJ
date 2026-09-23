using UnityEngine;

namespace ProjectJ
{
    public class PlayerLook : MonoBehaviour
    {
        public float mouseSensitivity = 200f;
        public Transform cameraTarget;

        float xRotation = 0f;
        float yRotation = 0f;

        // [추가] 소프트 락온(명조식 전투 카메라)이 시점을 보정할 때 쓰는 통로.
        // cameraTarget.rotation을 밖에서 직접 건드리면 이 스크립트가 다음 프레임에
        // 곧바로 덮어써버린다. 그래서 회전값 자체를 여기에 밀어 넣어야 한다.
        public float Yaw
        {
            get { return yRotation; }
            set { yRotation = value; }
        }

        void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
        }

        // [추가] 락온 중에는 LockOnSystem이 이 스크립트를 꺼버린다.
        // 그동안 Player(부모)가 적을 향해 회전하면서 cameraTarget의 월드 회전도 같이 바뀌는데,
        // 다시 켜질 때 Update()가 예전에 저장해둔 xRotation/yRotation을 그대로 덮어쓰면
        // 시점이 락온 직전 각도로 홱 되돌아간다.
        // 그래서 켜지는 시점에 현재 실제 회전값을 다시 읽어와 이어받는다.
        void OnEnable()
        {
            SyncFromCurrentRotation();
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

        void SyncFromCurrentRotation()
        {
            if (cameraTarget == null)
            {
                return;
            }

            Vector3 euler = cameraTarget.eulerAngles;
            yRotation = euler.y;

            // eulerAngles는 항상 0~360으로 나온다. 위를 보는 각도(예: -30도)가 330으로 읽히므로
            // 그대로 Clamp(-60, 30)에 넣으면 30으로 잘려 시점이 튄다. -180~180으로 먼저 환산한다.
            float pitch = euler.x;
            if (pitch > 180f)
            {
                pitch -= 360f;
            }
            xRotation = Mathf.Clamp(pitch, -60f, 30f);
        }
    }
}
