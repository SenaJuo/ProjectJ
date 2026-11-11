# ProjectJ — 퇴마록

Unity로 제작 중인 3인칭 퇴마 액션 게임입니다.
비 내리는 버려진 마을을 지나 언덕 위 무너진 절에 들어서면, 절 안에서 보스와 싸우게 됩니다. (보스는 아직 미구현)

- **엔진**: Unity 6000.3.18f1 (URP)
- **입력**: Input System (Starter Assets Third Person) — 공격·회피 마우스 버튼은 레거시 입력도 함께 사용
- **카메라**: Cinemachine (Third Person Follow)

---

## 게임 흐름

```
타이틀 (Title)  ──새로 시작──>  버려진 마을 (AbandonedVillage)  ──무너진 절 입구──>  절 내부 보스 아레나 (BossArena)
```

---

## 구현된 기능

### 타이틀 화면

흑백 사진 같은 정물(버려진 법당 바닥의 방울, 부적, 깨진 사발) 위에 붉은 주사 부적 하나만 색을 가진 화면입니다.

- 아주 느린 카메라 줌, 달빛 속을 떠다니는 먼지, 붉은 부적의 숨결, 필름 그레인과 비네트
- 검은 화면에서 배경 → 로고 → 메뉴 순서로 나타나며, 아무 키나 누르면 바로 메뉴로 넘어감
- **퇴마록 로고 / 메뉴 버튼에 마우스를 올리면** 서서히 핏빛으로 물들고, 떼면 원래 색으로 돌아옴
- **새로 시작**을 누르면 그 버튼 자리에서부터 핏빛이 불규칙한 가장자리로 화면 전체에 번져 나간 뒤, 어두워지며 마을로 넘어감
- 조작: `W/S`·방향키 선택, `Enter` 결정 (마우스, 게임패드도 가능)

### 플레이어

| 기능 | 조작 | 설명 |
|---|---|---|
| 이동 | `WASD` / 방향키 | 카메라 방향 기준 이동 (`CharacterController`) |
| 시점 | 마우스 | Cinemachine 3인칭 카메라 회전 |
| 달리기 | `Left Shift` + 이동 | 걷기 2 → 달리기 약 5.3 |
| 점프 | `Space` | **미구현** — 입력은 받지만 `ThirdPersonController`에 점프 처리 코드가 없음 |
| 공격 | `좌클릭` | 2단 펀치 콤보 (왼손 → 오른손) |
| 회피 | `우클릭` | 바라보는 방향으로 빠르게 대시 (0.5초, 쿨타임 1초) |

**2단 펀치 콤보** — 좌클릭할 때마다 `LeftPunch → RightPunch`가 번갈아 나갑니다.
0.25초보다 빠른 연타는 무시하고, 0.9초 안에 다음 입력이 없으면 다시 1타부터 시작합니다. 회피를 하면 콤보가 끊깁니다.

**타격 판정** — 펀치 후 0.25초 뒤, 손 위치(앞으로 0.65, 높이 1.0)에 반지름 0.8의 `OverlapSphere` 판정이 들어갑니다.
맞은 적마다 한 번씩 데미지 15를 줍니다.

**체력** — 플레이어 체력 100, 적 체력 80. 체력이 0이 되면 비활성화됩니다. 플레이어의 현재 체력은 `PlayerHp.PlayerCurrentHp`로 읽을 수 있습니다.

### 적 AI

`NavMeshAgent` 기반으로 정찰 · 추격 · 공격을 오갑니다.

```
정찰 (Patrol)  ──플레이어 15 이내──>  추격 (Chase)  ──2 이내──>  공격 (Attack)
      <──────────────────── 15 밖으로 벗어나면 ────────────────────
```

- **정찰** — 순찰 지점을 코루틴으로 순회하며(속도 3.5) 각 지점에서 2초 대기합니다.
- **추격** — 감지 범위 15 안에 들어오면 정찰을 멈추고 속도 6으로 쫓아옵니다. (`EnemyAi`는 Idle/Chase 상태로 들어갈 때 `agent.isStopped`를 풀어서, 공격 후에도 다시 추격합니다.)
- **공격** — 거리 2 안에서 1초마다 데미지 7을 줍니다. (물리 충돌이 아닌 거리 기반 판정)
- `Enemy.cs`(기존 방식)와 `EnemyAi.cs`(Idle/Chase/Attack 상태 머신)가 있으며, 마을의 `Enemy_0`은 `EnemyAi`를 사용합니다.

### 맵

**버려진 마을 (AbandonedVillage)**
- 비 내리는 밤, 안개, 번개, 깜빡이는 가로등과 모닥불, 조명탄
- 폐가와 한옥, 슬레이트집, 버스 정류장, 트럭, 경운기 등 (VARCO 3D 모델 포함)
- 마을 입구의 장승과 금줄, 곳곳의 부적
- 북쪽 언덕: 2단 돌계단과 석등을 올라가면 돌담 마당과 **무너진 절 법당**
  - 정면 5칸 × 측면 3칸, 팔작지붕(처마 끝이 들림), 단청과 공포
  - 가운데 입구가 무너졌고, 지붕 일부가 뚫리고, 오른쪽 앞 기둥이 부러져 처마가 내려앉음
  - 무너진 입구 틈으로 들어가면 화면이 어두워지며 보스 아레나로 이동

**절 내부 보스 아레나 (BossArena)**
- 28 × 40m 법당 내부: 붉은 기둥, 단청 들보, 우물천장, 바닥에 붉은 의식진(팔괘)
- 제단 단상의 금불상과 수호상, 무구, 제상, 향로, 화로(불), 석등, 촛대, 북, 종, 홍등, 깃발
- 부서진 모습: 뚫린 천장으로 떨어지는 달빛, 꺼진 마룻바닥, 터진 벽, 기운 기둥, 찢어진 창호지, 쓰러진 기둥과 기와 잔해, 거미줄
- NavMesh와 보스 위치(`BossSpawnPoint`)가 준비되어 있음 (보스는 미구현)

### 에디터 도구

Unity 메뉴 `ProjectJ > Shrine`에서 언덕 위 절과 보스 아레나를 자동으로 생성합니다.

| 메뉴 | 하는 일 |
|---|---|
| `Build Village Shrine` | 마을 북쪽 지형, 계단, 마당, 무너진 절 법당 생성 |
| `Build Boss Arena (Shrine Interior)` | 보스 아레나 씬(절 내부 홀) 새로 생성 |
| `Dress Interior With VARCO Props` | 아레나에 VARCO 소품·촛불·거미줄 등 배치, NavMesh 다시 굽기 |

> 빌더를 다시 실행하면 해당 부분이 통째로 새로 만들어집니다. 씬에서 직접 손댄 내용은 지워지니 주의하세요.

### 알려진 문제 / 할 일

- 점프가 구현되어 있지 않습니다. (구현하거나 입력을 제거)
- 회피 중 무적이 없습니다. `PlayerHp`의 무적 처리는 주석으로 막혀 있습니다.
- `EnemyAi.CheckState()`에서 플레이어가 죽었을 때 Idle로 바꾼 뒤에도 바로 아래 거리 판정이 상태를 덮어씁니다.
- 플레이어가 죽으면 비활성화만 되고 게임오버·재시작이 없습니다.
- `EnemyAi`/`EnemyPatrol`에 디버그 로그(`Idle 진입`, `StartPatrol 호출` 등)가 매 프레임 찍힙니다.
- `EnemyPatrol`은 경로를 못 찾으면(도달 불가 지점) 도착 대기 루프에서 빠져나오지 못합니다.
- 보스는 아직 없습니다.

---

## 프로젝트 구조

```
Assets/
├─ @Scripts/
│  ├─ Core/           GameManager (체력 상수)
│  ├─ Player/         펀치 타격 판정, 플레이어 체력
│  ├─ Enemy/          적 AI, 순찰, 공격, 체력
│  ├─ UI/             타이틀 화면
│  ├─ Environment/    조명 깜빡임, 번개, 화면 페이드, 절 입구 포털 등
│  ├─ Editor/         절·보스 아레나 빌더, 소품 배치 도구
│  └─ _Legacy/        예전 스크립트 (SampleScene에서만 사용)
├─ Starter Assets/Runtime/ThirdPersonController/Scripts/
│                     ThirdPersonController (이동·점프 외 회피·펀치 콤보 수정본)
├─ @Map/
│  ├─ Village/        마을 모델, 머티리얼, 텍스처, 지형
│  └─ Shrine/         절·아레나 메시, VARCO 소품, 직접 만든 소품(Custom), 지형
├─ @Image/            타이틀 배경과 로고
├─ @Animation/        애니메이션 클립 및 Animator Controller
├─ @Fbx/              캐릭터 모델
├─ Scenes/            Title, AbandonedVillage, BossArena
└─ Settings/          URP 렌더 파이프라인 설정
SourceArt/            Blender 작업 파일, 교체 전 원본 에셋 백업 (Unity가 읽지 않음)
```

### 스크립트

| 파일 | 위치 | 역할 |
|---|---|---|
| `ThirdPersonController.cs` | Starter Assets | 이동 / 달리기 / 중력, 펀치 콤보, 회피 |
| `StarterAssetsInputs.cs` | Starter Assets | Input System 입력 전달 |
| `PlayerAttack.cs` | @Scripts/Player | 펀치 타격 판정 |
| `PlayerHp.cs` | @Scripts/Player | 플레이어 체력 |
| `Enemy.cs` | @Scripts/Enemy | 적 상태 전환(정찰/추격/공격) |
| `EnemyAi.cs` | @Scripts/Enemy | 적 상태 머신(Idle/Chase/Attack) |
| `EnemyPatrol.cs` | @Scripts/Enemy | 순찰 경로 순회 (코루틴) |
| `EnemyAttack.cs` | @Scripts/Enemy | 거리 기반 공격 및 쿨타임 |
| `EnemyHp.cs` | @Scripts/Enemy | 적 체력 |
| `GameManager.cs` | @Scripts/Core | 플레이어·적·보스 최대 체력 값 |
| `TitleScreen.cs` | @Scripts/UI | 타이틀 화면 연출과 메뉴 |
| `ShrinePortal.cs` / `ScreenFader.cs` | @Scripts/Environment | 절 입구 진입 시 페이드 후 보스 아레나로 이동 |
| `LightFlicker.cs` / `LightningFlash.cs` / `FollowTarget.cs` | @Scripts/Environment | 조명 깜빡임, 번개, 날씨 효과 따라다니기 |
| `ShrineBuilder.cs` / `ShrineDressing.cs` | @Scripts/Editor | (에디터) 절·아레나 생성, 소품 배치 |

> `_Legacy/`의 `PlayerAnimation.cs`, `Weapon.cs`는 `SampleScene`에서만 쓰는 이전 버전 스크립트입니다. 현재 게임 씬에서는 사용하지 않습니다.

> Starter Assets의 `.asmdef`는 제거했습니다. 모든 스크립트가 기본 어셈블리로 컴파일되므로 폴더를 옮겨도 서로 참조됩니다.

---|---|
| `ThirdPersonController.cs` | 이동 / 달리기 / 점프 / 중력, 펀치 콤보, 회피 |
| `StarterAssetsInputs.cs` | Input System 입력 전달 |
| `PlayerAttack.cs` | 펀치 타격 판정 |
| `PlayerHp.cs` | 플레이어 체력 |
| `Enemy.cs` | 적 상태 전환(정찰/추격/공격) |
| `EnemyAi.cs` | 적 상태 머신(Idle/Chase/Attack) |
| `EnemyPatrol.cs` | 순찰 경로 순회 (코루틴) |
| `EnemyAttack.cs` | 거리 기반 공격 및 쿨타임 |
| `EnemyHp.cs` | 적 체력 |
| `GameManager.cs` | 플레이어·적·보스 최대 체력 값 |
| `TitleScreen.cs` | 타이틀 화면 연출과 메뉴 |
| `ShrinePortal.cs` / `ScreenFader.cs` | 절 입구 진입 시 페이드 후 보스 아레나로 이동 |
| `LightFlicker.cs` / `LightningFlash.cs` / `FollowTarget.cs` | 조명 깜빡임, 번개, 날씨 효과 따라다니기 |
| `ShrineBuilder.cs` / `ShrineDressing.cs` | (에디터) 절·아레나 생성, 소품 배치 |

> `PlayerAnimation.cs`, `Weapon.cs`, `WeaponSwitcher.cs`, `WeaponManager.cs`, `StartButton.cs`, `QuitButton.cs`는 이전 버전에서 쓰던 스크립트로, 현재 게임 씬에서는 사용하지 않습니다.

---

## 실행 방법

```bash
git clone https://github.com/SenaJuo/ProjectJ.git
```

1. Unity Hub에서 `6000.3.18f1` 버전으로 프로젝트를 엽니다.
2. `Assets/Scenes/Title.unity`를 열고 재생합니다.

마을과 보스 아레나의 NavMesh는 미리 구워져 있습니다.

---

## 참고

`Library/`, `Temp/`, `Logs/` 등 Unity가 자동 생성하는 폴더는 `.gitignore`로 제외되어 있습니다.
클론 후 최초 실행 시 Unity가 이 폴더들을 다시 생성하므로 로딩에 시간이 걸릴 수 있습니다.
