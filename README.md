# 메타버스콘텐츠 제작 및 실습 프로젝트 Treasure Island 게임 개발

# Treasure Island – 잃어버린 보물섬

Unity/C# 기반 Windows PC 3D 3인칭 멀티플레이 탐험·보물찾기 게임. 개인 경쟁과 공동 목표 달성을 한 세션에 결합한다. 1인 개발, 서로 다른 네트워크의 실제 PC 2대 인터넷 접속 필수, 최대 4인 확장 목표, 1판 약 10분.

## 시작 방법

1. Unity 프로젝트 루트(Assets, Packages, ProjectSettings가 위치하는 폴더)에 이 README와 AGENTS.md를 둔다. 프로젝트가 아직 없다면 생성 후 이동한다.
2. Codex에서 해당 폴더를 작업 공간으로 열고 가능하면 읽기 전용 권한을 사용한다. AGENTS.md는 코드 제안 및 검증 정책, README는 기획과 순서/기억 저장소다. 원본 기획 자료는 필요 시 별도 보관하되 매번 첨부할 필요는 없다.
3. 첫 프롬프트: `README.md와 AGENTS.md의 규칙을 따르고 W06-A1만 진행해줘. 실제 파일 수정과 검증은 하지 말고, 필요한 환경 정보만 확인한 후 내가 붙여넣을 코드와 설정 위치를 알려줘.`
4. 코드를 적용한 후 `W06-A1 적용 완료`라고 알려준다. Codex가 제공하는 상태 블록 변경분을 README에 직접 반영한다. 검증이 필요할 때만 `W06-A1 검증` 요청. 성공 후 직접 Git 커밋하고 `W06-A1 커밋 완료 <hash>`를 전달한다. 해시는 선택 기록이며 상태를 추정하지 않는다.
5. 새 대화에서도 `README 현재 상태와 AGENTS 지침을 기준으로 다음 작업 한 개만 진행`하면 이어갈 수 있다. 실제 파일이 요약과 다르면 필요한 파일만 다시 읽는다.

## 원본 자료 및 범위 기준

- `Treasure Island 게임기획안(1).docx` (2026-10-22, 01~10절): 게임 규칙과 필수/선택 범위의 기준.
- `Treasure_Island_8주_개발일정_붙여넣기용(1).docx`: 원래 8주 일정과 완료 목표의 기준.
- `Treasure Island(2).pptx`: 발표용 흐름, 구역, UI, 기술, 기본 시각·음향 효과 보완. 마지막 슬라이드는 5주 일정이므로 8주 작업 ID와 별개로 취급한다.
- 상충 시 게임기획안의 상세 규칙을 기준으로 하고 사용자가 승인하기 전에는 기능을 삭제/변경하지 않는다. 개발 일정은 2026년 10월 26일부터 11월 30일까지의 주차별 계획으로 정리한다. 선택 기능도 누락하지 않고 별도 작업으로 남긴다. 모든 선택 기능까지 구현할지는 사용자 결정이며 미완료 항목은 명시한다.

## 기획 요구사항 (완료 판정 기준)

| ID | 범위 | 요구사항 |
|---|---|---|
| R01 | 필수 | 하나의 공유 3D 섬, Windows PC, 3인칭 탐험가 공통 모델, CharacterController 이동, 걷기·달리기·상호작용 및 기본 애니메이션 |
| R02 | 필수/확장 | 방 생성·입장, 2인 이상 시작, 아바타 스폰, 입장·퇴장·위치·회전·기본 애니메이션 동기화. 서로 다른 네트워크의 실제 PC 2대 인터넷 접속 필수 검증, 최대 4인 확장 |
| R03 | 필수 | WASD 이동, 마우스 카메라, E 상호작용, Esc 메뉴/도움말. Q 아이템 사용은 선택 아이템 구현 시 실제 동작 연결 |
| R04 | 필수 | 일반 100점, 희귀 300점, 최초 유효 획득자에게만 점수 지급. 한 번 열린 상자는 모두의 화면에서 비활성화/제거. 획득자·상태·보상 동기화 |
| R05 | 필수 | 개인 점수·실시간 순위, PhotonNetwork.Time 기반 공통 종료 시각 기준 약 10분 제한 시간(초안 600초), 제한 시간 또는 최종 보물 획득 시 한 번만 종료, 결과 화면 이동. 시간 초과 시 공동 실패라도 개인 점수 유지 |
| R06 | 필수 | 서로 다른 두 플레이어가 서로 다른 두 발판을 동시에 점유하면 잠긴 문/최종 구역 해금. 발판 점유와 문 상태 동기화. 혼자서는 해결 불가. 최종 상자 획득 시 실제 협동 참여자 각각 1,000점, 공동 성공 및 종료 |
| R07 | 필수 | 지도에 없는 신비한 섬: 해변(스폰, 안내, 쉬운 일반 보물), 숲(나무·바위 장애물, 숨은 희귀 보물, 경로 선택), 동굴(협동 발판과 문), 고대 유적(최종 상자, 완료 연출). 네 구역이 연속된 하나의 섬 |
| R08 | 필수 | 초기 고정 배치 일반 8·희귀 2·최종 1(초안), 최종적으로 다수 스팟 중 매 게임 일반/희귀 상자 무작위 배치. Master Client가 단일 배치 결정, 중복·접근 불가 스팟 제외. 최종 보물은 협동 잠금 유지. 수량/점수는 승인 후 조정 |
| R09 | 필수 | 시작 화면(게임 시작·방 만들기·참가·종료), 로비(방 이름/코드·인원·시작), 인게임 HUD(좌상 개인 점수/순위, 상단 시간, 우상 공동 미션, 하단 E 안내·메시지·알림), 결과(공동 성공 여부·개인 최종 점수/순위·다시 하기) |
| R10 | 필수 | Photon PUN 2 + Photon Cloud 인터넷 연결, 방 이름/코드 생성·참가. LAN 대체 불가. Master Client 중심 판정 및 서버 측 조건부 상태 갱신으로 보물·아이템·점수·기믹·타이머·종료 일관성 유지 |
| R11 | 선택 | 전설 보물 500점(황금 열쇠로 잠금 해제), 신속의 신발(일시 속도 증가), 보물 지도/힌트. 획득·사용 상태 Master Client 판정 및 동기화, 중복 획득 방지 |
| R12 | 선택 | 둔화 함정(지정 위치, 짧은 지속/설치 개수 제한), 밀치기(근거리, 쿨타임/충돌 처리), 연막탄(범위, 시야 제한/성능). 일시적 방해만, 점수·보물 강탈 금지, 협동 보호 구간에서 사용 제한 가능 |
| R13 | 확장 | 외형/색상 구분, 이름표, 감정 표현, 텍스트 채팅, 최대 4인 |
| R14 | 마무리 | 기본 시각·음향 효과, 오류 수정, 최적화, Windows 최종 빌드, 2대 실제 PC에서 전체 게임 흐름 시연, 발표 준비 |

### 기술 결정과 미정 사항

- 기존 프로젝트를 우선한다. 첨부 스냅샷 기준 Unity 6000.3.12f1, Input System 1.19.0, URP 패키지 17.3.0, 기존 NGO 2.14.0 및 Transport 2.7.1. 실제 활성 렌더 설정과 PUN 2 설치 여부/버전은 프로젝트에서 필요한 범위만 확인한다. 특정 버전을 임의로 설치하지 않는다.
- 사용자 승인으로 Photon PUN 2 + Photon Cloud로 전환한다. PUN 2는 유지보수 단계이나 강의 경험을 활용하기 위해 선택했다. Fusion/NGO/Relay/LAN으로 임의 대체하지 않는다. Master Client는 일반 클라이언트이므로 전용 서버 권한과 동일하지 않다. PUN AppId, 동일 AppVersion/GameVersion 및 리전, 연결 상태와 패키지 호환성은 W02-A-PUN에서 확인한다.
- 과거 제안 구조(실제 구조 우선): `Assets/Scripts/Player`, `Network`, `Interaction`, `Treasure`, `Game`, `Coop`, `UI`, `Items`; `Assets/Scenes`, `Assets/Prefabs`. 기존 구조가 있다면 유지한다. 실제 클래스 이름과 경로는 해당 단계에서 확정한다.
- 제안 기본값(원문에 미정인 부분): 달리기 Left Shift, Esc는 로컬 메뉴(공유 타이머 정지 안 함), 문은 해금 후 해당 라운드 동안 유지, 해금 당시 서로 다른 두 ID를 기록하여 최종 보상에 사용, 동점 공동 순위, 진행 중 참가 제한, 접속 이탈 시 안내 후 안전하게 종료 또는 재시작. 구체 정책은 해당 단계에서 사용자 확인 후 상태에 기록한다. 점수/시간 경합은 Master Client 기준 유효 요청 순서로 단일 처리하며 종료 후 추가 보상 없음. 4인일 때 추가 플레이어의 최종 상자 획득 자격 및 이탈 참여자 보상도 W05에서 결정한다.
- 최신 씬/프리팹/스크립트의 실제 이름은 미확인. 코드 설계 제안이 기존 구현과 다를 때 실제 구현을 우선 조사한다.

### W02 전환 실행 지침 (과거 스냅샷 / 참고용, 재실행 금지)

- `Scripts/Network.cs`는 기존 LAN 코드가 구현되어 있다. 프로젝트 내 정확한 경로는 Codex가 확인한다. `System.Net`, `System.Net.Sockets`, `Unity.Netcode`, `Unity.Netcode.Transports.UTP`, `NetworkManager`, `UnityTransport`, UDP 7777 및 IPv4 입력 로직은 전환 대상이다. UI Toolkit의 `UIDocument`, F2 패널, 상태 표시, 입력/카메라 일시 제어는 가능한 유지한다.
- W02-A-PUN은 설치/설정과 연결 코드의 적용 순서를 안내한다. PUN 2 설치 및 AppId 설정 → 기존 Network.cs와 Inspector 의존성 교체 → NGO 전용 컴포넌트 제거 → 다른 참조가 없을 때만 NGO/UTP 제거(패키지 관리자로 처리). 기존 연결 코드 제거 전에 의존 패키지를 먼저 제거하지 않는다. 실제 씬/프리팹을 읽지 않고 제거 대상을 단정하지 않는다. 사용자 직접 적용 및 커밋.
- W02-B에서는 현재 Player.cs의 이동 수학과 ThirdPersonCamera.cs의 카메라 수학을 보존한다. 스폰 전후 로컬 입력·카메라 활성화, 카메라 타깃 재연결, F2 열기/닫기와 원격 아바타의 입력 차단을 함께 설계한다. 기존 씬 Player와 네트워크 프리팹 중복 방지.
- 이후 공유 상태는 라운드 ID와 고유 보물 ID를 기준으로 관리한다. Master Client가 실제 이벤트 발신 ActorNumber 및 상태/거리 등을 확인한다. Room Custom Properties의 CAS(기대값 비교 갱신)는 키를 미리 초기화하고, 성공 확인 후에만 보상/표시를 반영한다. 획득·점수·종료의 원자성 또는 재처리 안전성을 설계하고, RPC만으로 지속 상태를 관리하지 않는다. 점수의 단일 원천을 명확히 한다. Master Client 변경 시 복구 가능한 공유 상태를 사용하거나 사용자 승인 정책에 따라 안전하게 라운드를 중단한다.
- PUN API 예시는 설계 방향이며 설치된 버전으로 확인 후 사용한다. Photon Cloud 연결이나 실제 PC 테스트 성공을 추정하지 않는다. 인터넷 연결이 막히면 원인을 기록하고 해결하며 LAN으로 완료 처리하지 않는다.
- W1 완료는 사용자 보고 기준이다. 첨부된 Coop/Game/Interaction/Items/Treasure/UI 스크립트는 빈 Start/Update 골격이므로 기능 구현 완료로 간주하지 않는다. 기존 파일명/클래스명은 유지한다.

## W06 디자인 에셋 전환 (사용자 확정)

- W06-A 블록아웃까지 완료했다는 사용자 보고를 기준으로 이어간다. W05로 롤백하지 않는다. 기존 씬과 Git 기록을 보존하고 현재 작업을 사용자 직접 커밋한 뒤 실제 게임 씬 복제본 또는 별도 작업 브랜치에서 진행한다. 씬 이름과 경로는 실제 확인 후 안내한다.
- Unity Asset Store에서 모델, 지형/환경, 텍스처, 머티리얼, 리깅, 애니메이션 및 시각·음향 리소스만 사용한다. 외부 게임플레이/이동/카메라/네트워크 스크립트, 로직, 데모 씬, 불필요한 의존성은 가져오거나 실행하지 않는다. 스크립트가 필수인 에셋은 제외한다. 라이선스 및 저장소 공개/재배포 가능 범위, 활성 렌더 파이프라인과 Unity 호환성, 용량을 선택 전에 확인하도록 안내한다. 유료 구매는 사용자 결정이다.
- 기존 Player/보물/발판/문 루트, PhotonView 및 관찰 대상, Collider/Trigger, 레이어, 태그, 고유 ID, Inspector 참조, 기존 스크립트를 보존한다. 모델은 가능한 Visual 자식으로 연결한다. 스케일/Pivot/리깅/Animator 및 충돌 범위는 필요한 만큼 조정하되 이동·획득·판정 로직을 외부 코드로 대체하지 않는다. 애니메이션 연동이 필요하면 자체 코드만 최소 변경하고 소유권과 동기화를 유지한다. Root Motion이 기존 이동과 충돌하지 않도록 설정한다.
- 기존 블록아웃은 로직 비교용으로 남기고 실제 플레이 씬을 확장한다. Photon 씬 전환, 빌드 씬 목록, 프리팹 로딩 경로와 씬 참조를 실제 구조에 맞춰 연결한다. 복제 씬의 중복 매니저/플레이어/PhotonView 충돌에 주의한다.
- 맵은 해변·숲·동굴·고대 유적이 연속된 구조를 유지하면서 넓힌다. 300×300 Unity 단위(1단위≈1m 가정)는 검토용 초안이며 확정 크기가 아니다. 10분 내 탐색과 협동이 가능한 이동 거리, 가시성, 보물 밀도 및 성능을 기준으로 사용자가 조정한다.
- 일반 8개·희귀 2개·최종 1개 초안을 유지한다. 일반/희귀 후보 스팟은 빈 GameObject 등으로 명시하고 안정적인 고유 ID, 등급 허용 범위, 접근성 및 잠금 구역 여부를 관리한다. 후보 수는 맵 크기에 맞춰 결정하며 50개는 제안일 뿐이다. 고정 배치는 중간 확인용이며 랜덤 배치와 동시에 활성화하지 않는다. 최종 보물은 협동 구역 고정 배치 및 잠금 유지.
- Master Client만 라운드별 배치를 결정하며 등급에 맞는 서로 다른 스팟을 선택한다. 후보 부족 시 중복 생성 대신 명시적으로 오류/시작 보류 처리한다. 모든 클라이언트는 동일한 라운드 ID와 확정 스팟/보물 ID 상태를 사용한다. 기존 획득·점수·종료 계약을 재사용하고, 초기화 중 중복 스폰/잔존 RPC/이전 라운드 상태를 차단한다. 매 라운드 새로 추첨하되 우연히 이전과 같은 배치가 나올 수 있다. W06-C1은 W06에서 초기화 계약을 마련하고 W07-C에서 다시 하기 UI 및 전체 초기화에 연결한다.
- 에셋 적용 전후 사용자 요청 시만 기존 핵심 흐름을 검증한다. 기존 로직 또는 실제 씬 구조가 문서와 다르면 필요한 부분만 확인하고 차이를 보고한다.

## 주차별 개발 일정

개발 기간은 2026년 10월 26일부터 11월 30일까지다. W01~W08은 기능 그룹 ID다. 각 작업의 적용 및 검증 결과는 별도로 기록한다. 선택 기능은 핵심 흐름을 완료한 뒤 진행하며, 최종 검증과 발표·시연 준비는 W08의 확인 항목으로 관리한다.

| 진행 구간 | 기간 | 작업 내용 |
|---|---|---|
| 1주차 | 10/26~11/01 | Unity 초기 설정, 플레이어 이동·충돌, 3인칭 카메라 |
| 2주차 | 11/02~11/08 | 네트워크 연결, 2인 로비, 상호작용 |
| 3주차 | 11/09~11/15 | 일반·희귀 보물 획득, 점수·타이머, 협동문과 최종 보물 |
| 4주차 | 11/16~11/22 | 섬 블록아웃, 디자인 에셋 적용, 맵 확장과 보물 무작위 배치 |
| 5주차 | 11/23~11/29 | 로비·HUD·결과 화면, 다시 하기, 실제 플레이 맵 구성 |
| 마무리 | 11/30 | 연결 이탈 및 같은 라운드 재접속 처리 |

## 작업 목록과 커밋 단위

표의 선행 ID는 적용 완료가 필요하다. 검증 결과는 별도 기록한다. 커밋은 사용자가 직접 수행한다. 작업별 커밋 메시지는 권장안이다. 오류 수정은 `FIX-<작업ID>-01`처럼 분리한다.

| ID | 선행 | 작업 및 사용자 확인 기준 | 요구사항 | 커밋 메시지 |
|---|---|---|---|---|
| W01-A | 없음 | 환경/버전 확인, Unity 3D 프로젝트/폴더, Git 제외 설정, 기본 테스트 씬. 프로젝트 열기 가능 | R01,R10 | chore: initialize unity project |
| W01-B | W01-A | CharacterController 이동/걷기/달리기, 기본 모델, 충돌. WASD 이동 | R01,R03 | feat: add player movement |
| W01-C | W01-B | 마우스 3인칭 카메라, 커서/Esc 기본 처리. 카메라 회전과 이동 방향 정상 | R01,R03 | feat: add third person camera |
| W02-A-PUN | W01-C | 기존 W02-A의 LAN 구현을 대체하는 전환 단계. PUN 2 설치/Cloud 설정, Network.cs 전체 교체 제안, 기존 UI Toolkit/F2 흐름 보존, 방 이름 생성·참가·퇴장 및 연결 오류 처리. NGO 컴포넌트/패키지는 의존성 확인 후 제거 안내 | R02,R10 | refactor: migrate lan session to photon pun2 |
| W02-A | W02-A-PUN | 기존 작업 ID 유지용 연결 완료 체크포인트. 추가 코드가 필요 없으면 중복 커밋 없이 전환 적용 상태만 기록. 인터넷 연결 검증은 요청 시 별도 | R02,R10 | — |
| W02-B | W02-A | PhotonView, PhotonNetwork.Instantiate 기반 프리팹/스폰, IsMine 소유권, 위치·회전·기본 애니메이션, 입퇴장 처리. 기존 Player/ThirdPersonCamera를 최소 수정하고 로컬 카메라 타깃과 movementCamera를 런타임 연결. 씬의 기존 Player 중복 생성 방지. 상대 캐릭터 제어 불가 | R01,R02 | feat: synchronize network players |
| W02-C | W02-B | Photon Room 로비, Master Client 시작 권한, 2인 시작 조건, 씬/라운드 상태 전환. 서로 다른 네트워크 실제 PC 2대 초기 접속 확인 요청 시 수행 | R02,R09 | feat: add multiplayer lobby flow |
| W03-A | W02-C | E 상호작용 대상 탐지/거리, 프롬프트, 단일 입력 경로 | R03,R04 | feat: add interaction system |
| W03-B | W03-A | 일반/희귀 상자 고정 배치 및 Master Client 획득 요청/획득자/상태 동기화, 일회 획득. 점수용 계약 연결 | R04,R08 | feat: add authoritative treasure collection |
| W04-A | W03-B | 등급별 점수 지급, 개인 점수 및 순위 동기화. 동시 획득 중복 점수 없음 | R04,R05 | feat: add scoring and ranking |
| W04-B | W04-A | PhotonNetwork.Time 기반 공통 종료 시각 및 Master Client 종료 판정, 매치 시작/종료 상태, 시간 초과 결과 스냅샷/개인 점수 유지, 최종 성공 종료 API | R05 | feat: add match timer and state |
| W05-A | W04-B | 발판 두 개 점유 추적, 서로 다른 ID 동시 조건, 문/잠금 동기화, 참여자 기록. 한 명으로 해금 불가 | R06 | feat: add cooperative pressure plates |
| W05-B | W05-A | 최종 상자 E 상호작용, 협동 참여자 각 1000점 단일 지급, 공동 성공/종료, 시간 종료 경합 처리 | R06,R05 | feat: add final treasure objective |
| W06-A | W05-B | 해변/숲/동굴/유적 연속 블록아웃, 스폰·안내·장애물·문·최종 구역 | R07 | feat: build island blockout |
| W06-A1 | W06-A | 디자인 에셋 선정: 모델/환경/애니메이션, Unity·URP 호환성 및 라이선스·용량 확인 안내. 기존 상태 커밋 여부 사용자 확인 | R01,R07,R14 | docs: plan visual asset integration |
| W06-A2 | W06-A1 | 필요한 디자인 리소스만 선택 임포트, 외부 스크립트/로직/데모 제외, 의존성·메타 파일 안내 | R01,R07 | chore: import visual assets |
| W06-A3 | W06-A2 | 블록아웃 씬 보존, 실제 게임 씬 구성, Photon 씬 전환 및 빌드 씬 참조 정리 | R02,R07 | feat: preserve blockout and prepare island scene |
| W06-A4 | W06-A3 | 캐릭터 Visual 모델/Animator 연결, 기존 이동·카메라·Photon 소유권 유지 | R01,R02 | feat: apply explorer visuals |
| W06-A5 | W06-A4 | 보물상자·발판·문 디자인 교체, 루트 및 기존 로직/콜라이더/ID 보존 | R04,R06 | feat: apply gameplay object visuals |
| W06-A6 | W06-A5 | 지형 확장 및 해변·숲·동굴·유적 환경 디자인 적용, 10분 탐험 동선 고려 | R07,R14 | feat: expand and dress island environment |
| W06-B | W06-A6 | 기존 스폰·협동 퍼즐·고정 상자 8/2/1 배치, 동선/충돌 조정 (중간 확인용) | R07,R08 | feat: place island treasures |
| W06-B1 | W06-B | 일반/희귀 후보 스팟 배치, 고유 ID·등급·접근성 설정, 최종 보물 고정 | R07,R08 | feat: define treasure spawn candidates |
| W06-C | W06-B1 | Master Client 라운드 랜덤 스팟 선정 및 확정 배치 동기화, 중복 방지, 기존 고정 일반/희귀 상자 대체, 최종 잠금 유지 | R08 | feat: randomize treasure spawn points |
| W06-C1 | W06-C | 라운드 초기화/재추첨 계약 및 기존 보물 상태 제거, W07-C 다시 하기 연동 준비 | R05,R08 | feat: reset randomized treasure layout |
| W06-D | W06-C1 | 맵 규모·동선·난이도·충돌·시각 및 성능 조정, 핵심 로직 보존 | R07,R08,R14 | polish: tune island exploration |
| W07-A | W06-D | 시작 화면/로비 완성, 방 생성/참가/종료, 방 이름 또는 코드, 인원/시작 조건 표시 | R09 | feat: add main menu and lobby ui |
| W07-B | W07-A | HUD 점수·순위·시간·미션·E 안내·메시지·알림, Esc 메뉴 | R03,R09 | feat: add gameplay hud |
| W07-C | W07-B | 결과 화면, 다시 하기, W06-C1 계약 연결 및 점수/보물/문/타이머/참여자 상태 초기화 및 이벤트 정리 | R05,R09 | feat: add results and replay flow |
| W07-D | W07-C | 해금·획득·완료 기본 시각/음향 효과와 맵 시각 보완. 핵심 전체 흐름 확인 요청 지점 | R07,R14 | feat: add gameplay feedback |
| W08-A | W07-D | 실제 PC 2대 핵심 전체 흐름 검증 요청 시 시행, 결과/환경/오류 기록. 성공 여부 추정 금지 | R02,R10,R14 | test: document multiplayer integration |
| W07-E | W08-A | Photon 연결 안정화: 연결 실패·퇴장·Master Client 변경·방 정리·재접속 정책 및 오류 안내. 인터넷 연결 실패 시 원인 기록, LAN 대체 금지 | R10 | fix: stabilize photon room lifecycle |
| W07-F | W08-A | 선택: 황금 열쇠·전설 500점·Q 사용 기반. 잠금/보상 중복 방지 | R11,R03 | feat: add keys and legendary treasure |
| W07-G | W07-F | 선택: 신속의 신발·지속시간/속도 초기화 | R11 | feat: add speed boost item |
| W07-H | W07-F | 선택: 보물 지도/힌트 | R11 | feat: add treasure hints |
| W07-I | W07-F | 선택: 둔화 함정, 설치 제한, 지속시간, 협동 보호 | R12 | feat: add slow trap |
| W07-J | W07-I | 선택: 밀치기, 거리/쿨타임/충돌/협동 보호 | R12 | feat: add player push |
| W07-K | W07-J | 선택: 연막탄, 범위/지속/성능 및 협동 보호 | R12 | feat: add smoke item |
| W07-L | W08-A | 확장: 외형/색상 및 이름표 | R13 | feat: distinguish player avatars |
| W07-M | W07-L | 확장: 감정 표현·텍스트 채팅(필요 시 별도 커밋으로 분리) | R13 | feat: add social interactions |
| W07-N | W08-A | 확장: 최대 4인 접속, 순위/발판/보상 인원 검증 | R02,R13 | feat: support four player sessions |
| W08-B | W08-A, W07-E, 선택 작업 반영분 | 실제 오류만 수정(오류별 커밋), 최적화, 연결 해제/재시작/경합 회귀 확인 요청 | R14 | fix: stabilize multiplayer gameplay |
| W08-C | W08-B | Windows 빌드 설정/배포 및 실제 2대 빌드 연결 검증 요청. 실패 시 재현 및 해결 기록 | R14 | chore: prepare windows release |
| W08-D | W08-C | 최종 시연 순서/발표 자료/조작 안내, 필수·선택 미완료 명시. 마지막 커밋 | R14 | docs: prepare final demonstration |

선택 작업은 핵심 통합 확인 이후에만 시작한다. W07-E는 필수 연결 안정화 작업이며 W08-B 전에 수행한다. 인터넷 접속 자체는 W02에서 구현한다. W08-B 이후 선택 기능을 추가했다면 영향 범위 회귀 확인을 다시 요청해야 한다. 선택 작업이 끝나지 않았더라도 필수 빌드/발표 시간을 침범하지 말고 보류 사유를 기록한다. 모든 선택 작업을 구현하라는 사용자 결정이 있다면 일정을 재조정한다.

## Git 운영 (사용자가 직접 수행)

- 초기 `.gitignore`에 Unity 생성물(Library, Temp, Obj, Logs, UserSettings, 빌드 출력 등) 제외. Assets, Packages, ProjectSettings, .meta 및 두 문서는 추적한다. 인증 토큰/비밀키는 커밋하지 않는다. 큰 에셋은 저장소 정책 확인 후 LFS 검토.
- 각 단계 적용 후 사용자가 원하는 시점에 확인한다. 검증을 생략한 커밋은 상태에 `미검증` 기록. 실패 단계는 성공으로 표시하지 않는다. 커밋 전에 의도한 파일만 선택한다. `git add .` 자동 권장 금지.
- 예시(실제 경로로 바꿔 사용): `git add Assets/Scripts/Player/PlayerMovement.cs Assets/Scripts/Player/PlayerMovement.cs.meta README.md` → `git commit -m "feat: add player movement"`. 경로는 예시이며 존재 확인되지 않음. 씬/프리팹/설정 변경도 해당 단계에 함께 포함한다.
- Codex는 명령을 제안할 뿐 실행하지 않는다. 파괴적 reset/clean/force push는 권장하지 않는다.

## 검증 계획 (요청 시에만 실행)

| 검증 ID | 범위 | 기대 결과 |
|---|---|---|
| V01 | W01 | 로컬 이동/달리기/카메라/Esc, 충돌 및 기본 애니메이션 |
| V02 | W02 | 서로 다른 네트워크의 Windows PC 2대, Photon Cloud 방 생성·참가/퇴장, 최소 2인 시작, 위치/회전/애니메이션 동기화 및 소유자 입력 |
| V03 | W03~04 | 두 명이 동일 상자에 E: 최초 유효 요청만 보상, 일반 100/희귀 300, 양쪽에서 상자 사라짐, 순위/시간 일치 |
| V04 | W05 | 혼자/같은 발판으로 해금 불가, 두 ID 동시 점유 시 양쪽 문 개방, 최종 보상 각 1000 한 번만, 종료 상태 일치 |
| V05 | W04~07 | 시간 초과 시 공동 실패·개인 점수 유지, 최종 획득과 시간 종료 경합, 결과 및 다시 하기 초기화 |
| V06 | W06~07 | 네 구역 연결, 에셋 적용 후 기존 이동/카메라/협동/획득 유지, 8/2/1 초안 배치, 후보 접근성·등급·ID, 동일 라운드 랜덤 스팟 동기화/중복 없음, 재시작 초기화 및 재추첨, UI·메뉴·효과 |
| V07 | W07-E 및 선택 | Photon Cloud 연결 안정화, 아이템/방해 제한과 초기화, 확장 인원·접속 이탈 |
| V08 | W08 | 서로 다른 네트워크의 실제 최종 빌드 2대 전체 플레이, 성공/실패 두 경로, 재시작, 성능/오류 및 발표 시연 |

검증 기록: ID / 날짜 / Unity·빌드 버전 / PC 수·연결 방식 / 재현 절차 / 기대·실제 결과 / 성공·실패·미실행·실행불가 / 남은 오류. 에디터 2개 또는 로컬 멀티 인스턴스만으로 실제 PC 2대 조건을 충족했다고 주장하지 않는다.

## 현재 상태 (Codex 연속성용 / 사용자가 갱신)

<!-- 이 블록만 작게 유지한다. 코드를 통째로 복제하지 않는다. -->
```yaml
project_root: 실제 프로젝트 경로 미확인
unity_version: 6000.3.12f1
render_pipeline: URP 패키지 17.3.0 확인 / 활성 설정 미확인
input_system: Input System 1.19.0
packages: "Photon PUN 2 2.56, NGO 및 Unity Transport 제거"
connection: "Photon Cloud, App Version w02a-pun-1, Fixed Region kr"
current_task: W06-A1
last_applied: W06-A # 사용자 보고 기준
last_commit: "144eb94 (W06-A3) 블록아웃 보존과 플레이용 섬 씬 구성"
applied_tasks: [W01-A, W01-B, W01-C, W02-A-PUN, W02-A, W02-B, W02-C, W03-A, W03-B, W04-A, W04-B, W05-A, W05-B, W06-A] # W02-C 이후 사용자 보고 기준
proposed_task: 없음
verification: "W06-A까지 사용자 완료 보고; 현재 코드/씬/컴파일/실제 PC 2대 검증 결과 미확인"
optional_tasks: 미결정
confirmed_decisions: ["PUN 2", "인터넷 접속 필수", "W1 유지", "W06-A 유지 및 롤백 금지", "외부 에셋 디자인 리소스만 사용", "맵 확장"]
contracts:
  # 아래는 W02-B 시점 첨부 기록; 최신 계약은 관련 작업에서 필요한 범위만 확인
  - "Player.cs | Player : MonoBehaviour | CharacterController, Player/Move, Player/Sprint, movementCamera, 걷기/달리기/중력"
  - "ThirdPersonCamera.cs | ThirdPersonCamera : MonoBehaviour | target, Player/Look, YawRotation, Esc/커서, LateUpdate 추적"
  - "Network.cs | Network : MonoBehaviourPunCallbacks | Photon Cloud 접속, 방 생성·참가·퇴장, UI Toolkit/F2 패널"
  - "SampleScene의 PhotonSession | Network, UI Document → LanPanelSettings | Local Player → Player, Local Camera → Main Camera"
open_issues:
  - "첨부 상태는 W02-B까지 기록되어 있음. W02-C~W06-A 실제 코드 계약/씬·프리팹 연결/커밋/검증 기록 미확인; 작업별 필요한 범위만 갱신"
  - "디자인 에셋 선정, 실제 맵 크기 및 후보 스팟 수 미확정"
  - "W02-A-PUN 커밋 해시 미확인"
  - "NGO 제거 후 컴파일 및 서로 다른 네트워크의 실제 PC 2대 Photon 연결 결과 미확인"
next_task: W06-A1
```

계약 기록 예시(실제 확인 후에만 기록): `경로 | 클래스/공개 메서드 시그니처 | 호출자/이벤트 | 권한 | Inspector 연결`. 적용된 작업 ID는 한 줄 목록으로 유지하고, 교체된 계약은 이전 기록을 덮어쓴다. 구체 코드가 필요할 때만 실제 소스를 읽는다. Git 커밋과 검증 상태는 서로 독립이다. 상태와 실제 소스가 충돌하면 실제 소스를 기준으로 사용자에게 알린다.

## 최종 제출 기준

R01~R10의 필수 부분과 R14를 충족하고 V08 서로 다른 네트워크의 실제 2대 PC 인터넷 접속 검증 근거를 확보한다. 4인/전설/아이템/방해/사회적 확장 등은 구현 여부와 보류 사유를 따로 표시한다. 발표 시 방 생성→참가→탐험→보물 경쟁→두 발판→최종 보물→결과→다시 하기 흐름을 보여준다. 공동 실패 경로도 설명한다. 완료 여부는 실제 증거로만 판단한다.