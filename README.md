# ProjectJ

Unity로 제작 중인 3인칭 액션 게임 프로젝트입니다.

- **엔진**: Unity 6000.3.18f1 (URP)
- **입력**: 레거시 Input Manager
- **카메라**: Cinemachine (Third Person Follow)

---

## 구현된 기능

### 플레이어

| 기능 | 조작 | 설명 |
|---|---|---|
| 이동 | `WASD` | 카메라 방향 기준 이동 (`CharacterController`) |
| 달리기 | `Shift` + 이동 | 이동 속도가 5에서 10까지 서서히 가속 |
| 점프 | `Space` | 지상에서만 발동 |
| 공격 | `좌클릭` | 3단 펀치 콤보 |
| 무기 전환 | `마우스 휠` | 장착/해제 |
| 회복 | `5` | 체력 5 회복 |

**3단 펀치 콤보** — 좌클릭 횟수만큼 `Punching → Right Punching → Hook`으로 이어집니다.
콤보 진행 중 추가 입력을 버퍼에 담아두었다가 현재 모션이 끝나는 시점에 다음 단계로 자연스럽게 연결합니다.

**이동 애니메이션** — `Idle / Walking / Running`을 하나의 Blend Tree에서 실제 이동 속도(0~2)로 블렌딩합니다.
점프는 달리기 여부에 따라 제자리 점프(`Jumping`)와 달리기 점프(`Jump`)가 구분됩니다.

**타격 판정** — 펀치 애니메이션의 타격 시점에 맞춰 전방으로 `OverlapSphere` 판정이 들어갑니다.
조준 방향은 카메라 기준이며, 단순 접촉만으로는 데미지가 발생하지 않습니다.

### 적 AI

`NavMeshAgent` 기반으로 세 가지 상태를 오갑니다.

```
정찰 (Patrol)  ──플레이어 15 이내──>  추격 (Chase)  ──2.5 이내──>  공격 (Attack)
      <────────────────────────────────────────────
```

- **정찰** — 지정된 순찰 지점을 코루틴으로 순회하며 각 지점에서 잠시 대기합니다. 적마다 개별 순찰 경로를 가집니다.
- **추격** — 감지 범위 안에 들어오면 정찰을 중단하고 플레이어를 쫓습니다.
- **공격** — 사거리 안에서 쿨타임마다 데미지를 입힙니다. (물리 충돌이 아닌 거리 기반 판정)

---

## 프로젝트 구조

```
Assets/
├─ @Scripts/      게임 로직
├─ @Animation/    애니메이션 클립 및 Animator Controller
├─ @Fbx/          캐릭터 모델 (Y Bot)
├─ @Map/          지형(Terrain) 데이터
├─ Scenes/        씬 파일
└─ Settings/      URP 렌더 파이프라인 설정
```

### 스크립트

| 파일 | 역할 |
|---|---|
| `Player.cs` | 플레이어 전체 흐름 조율, 체력 관리 |
| `PlayerController.cs` | 이동 / 달리기 가속 / 점프 / 중력 |
| `PlayerAnimation.cs` | Animator 제어, 펀치 콤보, 점프 모션 |
| `PlayerAttack.cs` | 펀치 타격 판정 |
| `PlayerLook.cs` | 마우스 시점 회전 |
| `Enemy.cs` | 적 상태 전환(정찰/추격/공격), 체력 |
| `EnemyPatrol.cs` | 순찰 경로 순회 (코루틴) |
| `EnemyAttack.cs` | 거리 기반 공격 및 쿨타임 |
| `Weapon.cs` / `WeaponSwitcher.cs` | 무기 장착 및 전환 |
| `WeaponManager.cs` | 사격 판정, 라인 렌더러 |

---

## 실행 방법

```bash
git clone https://github.com/SenaJuo/ProjectJ.git
```

1. Unity Hub에서 `6000.3.18f1` 버전으로 프로젝트를 엽니다.
2. `Assets/Scenes`의 씬을 열고 재생합니다.

> 적이 움직이지 않는다면 `Window → AI → Navigation`에서 바닥을 **Navigation Static**으로 지정하고 **Bake**를 실행하세요.

---

## 참고

`Library/`, `Temp/`, `Logs/` 등 Unity가 자동 생성하는 폴더는 `.gitignore`로 제외되어 있습니다.
클론 후 최초 실행 시 Unity가 이 폴더들을 다시 생성하므로 로딩에 시간이 걸릴 수 있습니다.
