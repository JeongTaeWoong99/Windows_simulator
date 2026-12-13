# CLAUDE.md — 서버

> 최종 업데이트: 2026-12-14 (엑셀 생성물은 커밋하지 않는다 — main 봇 · T-232) · 2026-12-13 (게임 서버 대기 주소 `ListenAddress` — 개발은 127.0.0.1만 · 방화벽 창 방지) · 2026-11-21 (스팀 로그인 — 개발용 로그인·스팀 설정·키는 `.env` — T-207) · 2026-11-20 (게임 DB WAL — 끄고 커밋 · 로그 수준 설정 — T-192) · 2026-11-03 (부하 봇 `MikaLoadTest` · 서버 비용 문서 — T-192) · 2026-10-16 (`ExcelGenerator.Tests`에 번역 시트 — T-135) · 2026-10-11 (원격 Docker · 설정은 `appsettings.json` — T-109) · 2026-10-11 (DB는 기동 시 자동 마이그레이션 — T-146) · 2026-10-07 (DB는 `game.sqlite3`가 본체 · 마이그레이션 폐지 · 바뀌면 커밋) · 2026-10-07 (`ExcelGenerator.Tests` — T-093) · 2026-10-06 (게임 로직의 "지금"은 `GameClock` — T-128) · 2026-09-24 (경매장 서버 추가)

`Server/` · `Assets/Scripts_Server/` 작업 시 참고하는 문서다.
공통 규칙(환경·협업·이름 규칙)은 저장소 루트의 [`CLAUDE.md`](../CLAUDE.md)를 함께 본다.
게임 시스템·데이터에 닿는 작업이면 [`GameDesign/CLAUDE.md`](../GameDesign/CLAUDE.md)도 읽는다.

---

## 구성

서버는 저장소 루트의 독립 .NET 솔루션(`Server/`)이다.
패킷 정의(`Server/MikaProtocol`)만 Unity(`Assets/Scripts_Server/Protocol`)로 단방향 미러링된다.

| 항목 | 내용 |
|------|------|
| 서버 런타임 | .NET 10 (WSGameServer) / MikaProtocol 멀티타깃 `net9.0`·`netstandard2.1` |
| 직렬화 | MemoryPack |
| 패킷 핸들러 생성 | Roslyn Source Generator (빌드 타임) |
| DB | SQLite (`Server/Shared/game.sqlite3`) |

### 폴더

| 경로 | 내용 |
|------|------|
| `Server/MikaNetwork.Lib/` | **게임과 무관한 재사용 네트워크 프레임워크** — `MikaNetwork.Core`·`.Client`·`.Server`·`MikaUtils`·`MikaSourceGen` |
| `Server/MikaProtocol/` | **패킷 정의 원본.** 여기서만 수정한다 |
| `Server/GameData/` | (생성) 엑셀에서 생성된 테이블 정의(Row/Enum/GameTable/TableSet) — **직접 수정 금지** |
| `Server/Shared/Data/` | (생성) MemoryPack 바이너리 `*.bytes` |
| `Server/WSGameServer.Tests/` | 서버 유닛 테스트 — **xUnit + Shouldly + Moq** |
| `Server/AuctionServer/` | **경매장 서버**(ASP.NET Core · gRPC · 자체 SQLite `auction.sqlite3`). 메인과 다른 프로세스·머신에서 돈다 — GameData·MikaNetwork를 모른다. 설계는 [`경매장.md`](docs/경매장.md) |
| `Server/AuctionProtocol/` | 메인 ↔ 경매장 gRPC 계약(`auction.proto`). **메인이 항상 호출자다** |
| `Server/AuctionServer.Tests/` | 경매장 테스트 — 상태머신·검색 인덱스·gRPC(TestServer) |
| `Server/MikaLoadTest/` | 부하 봇 — N명 로그인·슬롯 배치·핑으로 서버 CPU·메모리·송신량을 잰다. 회차마다 [`서버-비용.md`](docs/서버-비용.md)를 갱신할 때 쓴다 (T-192) |
| `Server/ExcelGenerator.Tests/` | 데이터 생성기 테스트 — `Tooltip` 보간(`TooltipInterpolator`) · 번역 시트 맞추기(`Localization`) |
| `Server/docs/` | 서버 전용 문서 — [`경매장.md`](docs/경매장.md)(분리 서버·outbox·복구) · [`테스트커버리지.md`](docs/테스트커버리지.md) · [`치트.md`](docs/치트.md)(admin 전용 개발·운영 명령) · [`채취-정산.md`](docs/채취-정산.md)(슬롯·속도·스케줄러 구현 근거) · [`세션-감시.md`](docs/세션-감시.md)(무응답 판정·좀비 세션) · [`데이터-카탈로그.md`](docs/데이터-카탈로그.md)(테이블 인덱스·추첨기) · [`도커.md`](docs/도커.md)(원격 Docker · 설정 덮기 · 외부 접속) · [`서버-비용.md`](docs/서버-비용.md)(동접 100명당 AWS 한 달 · 회차마다 갱신) |
| `Assets/Scripts_Server/Protocol/` | (미러) `Server/MikaProtocol` 사본 — **직접 수정 금지** |
| `Assets/Scripts_Server/GameData/` | (미러) `Server/GameData` 사본 — **직접 수정 금지** |
| `Assets/StreamingAssets/Data/` | (미러) `Server/Shared/Data`의 `*.bytes` |
| `Assets/Scripts_Server/` (`Network`·`Test`·`Utils`) | Unity 측 네트워크/서버 연동 코드 |

### 미러링

- 패킷 정의는 `Server/MikaProtocol` 빌드 시 post-build로 `sync-protocol-to-unity.ps1`이 실행되어
  `Assets/Scripts_Server/Protocol`로 단방향 복사된다(소스 `MikaProtocol` → 대상 `Protocol`).
- **Roslyn 분석기(`MikaSourceGen`)도 빌드 시 `Assets/Plugins/Analyzers/`로 자동 복사된다.**
  Unity는 이 DLL을 `RoslynAnalyzer` 라벨로 로드해 핸들러 누락 경고(MIKA001)를 낸다.
  Unity 에디터가 켜져 있으면 파일이 잠겨 복사가 실패할 수 있다(빌드는 통과) — Unity를 닫고 다시 빌드한다.

### 경계 — "게임을 아는가"

**`MikaNetwork.Lib` 안팎의 경계는 "게임을 아는가"다.** 프레임워크는 게임 타입을 모른다 —
`MikaProtocol`(게임 패킷)·`GameData`(게임 테이블)를 Lib 안으로 넣지 않는다.

`MikaProtocol`·`GameData`·`ExcelGenerator`·`Shared`는 **미러링·파이프라인 경로가 위치에 묶여 있어**
옮기면 `ExcelGenerator/Program.cs`의 소스 상대경로가 조용히 어긋난다. 위치를 유지한다.

---

## 테스트

`Server/WSGameServer.Tests`(솔루션 포함). **xUnit** + **Shouldly**(단언) + **Moq**(목).
세 네임스페이스는 csproj의 `<Using>`으로 전역 등록돼 있어 테스트 파일에 `using`을 적지 않는다.

```powershell
dotnet test Server/WSGameServer.Tests/WSGameServer.Tests.csproj
dotnet test Server/AuctionServer.Tests/AuctionServer.Tests.csproj   # 경매장
dotnet test Server/ExcelGenerator.Tests                               # 데이터 생성기
```

- 경매 끝-대-끝(`WSGameServer.Tests/Auction/AuctionEndToEndTest`)은 경매장 서버를 TestServer로 띄워 메인 SQL과 함께 돈다.
- 테스트 이름은 한글로 **동작을 서술**한다 (예: `만료된_티켓은_소모되지_않는다`).
- `SmokeTest.cs`는 프레임워크 연결 확인용이다. 실제 테스트는 새 파일로 나눈다.
- 작성 규칙·red-green 절차는 [`server-tdd`](.claude/skills/server-tdd/SKILL.md) 스킬 참조.
- **실행 중인 `WSGameServer.exe`가 있으면 DLL 잠금(MSB3021)으로 빌드가 실패한다.** 종료하고 돌린다.
  (Unity 에디터는 분석기 DLL 복사만 막으므로 테스트에는 영향이 없다)

### 커버리지

```powershell
powershell -File Server/run-coverage.ps1          # 낮은 순 25개 + 전체 수치
powershell -File Server/run-coverage.ps1 -Top 0   # 전부
powershell -File Server/run-coverage.ps1 -Html    # HTML 리포트(reportgenerator 필요)
```

**필터 없이 `--collect`만 쓰면 숫자가 쓸모없다.** MemoryPack 생성물(`*.g.cs`)이 전체 라인의
절반을 넘어 손으로 쓴 코드가 그 안에 묻힌다(필터 전 17.5% → 후 45.4%).
제외 규칙은 `Server/coverlet.runsettings`에 있고, 측정 대상은 **`WSGameServer`뿐**이다.

⚠️ **커버리지를 목표로 삼지 않는다.** 단언 없는 테스트로도 숫자는 올라간다 —
빨강만 믿을 만하고 초록은 못 믿는다. 상세는
[`Server/docs/테스트커버리지.md`](docs/테스트커버리지.md) 참조.

---

## 서버 작업 규칙

- 패킷 정의는 `Server/MikaProtocol`에서만 수정한다. `Assets/Scripts_Server/Protocol`은
  `sync-protocol-to-unity.ps1`이 덮어쓰는 사본이므로 직접 수정하지 않는다.
- **서버 로그는 `Console.WriteLine`이 아니라 `ServerLog`(`Server/WSGameServer/Common/ServerLog.cs`)를 쓴다.**
  시각·레벨·스레드·분류가 함께 남아야 로그를 읽을 수 있다.
  `MikaNetwork.Lib`은 로그 정책을 갖지 않는다 — 훅(`MikaPacketManager.Dispatching`,
  `MikaSessionPacketExtensions.Sent`, `MikaServer.Connected`)만 뚫고 호스트가 채운다.
- **게임 로직의 "지금"은 `GameClock`(게임 시계)에서만 받는다** — 핸들러·타이머가 `GameClock.Instance.UtcNow`를 만들어 넘긴다.
  게임 로직에 `DateTime.UtcNow`를 직접 쓰면 시간 치트(`AdvanceTime`)가 그 기능을 못 넘긴다. 세션 감시·gRPC 기한·로그는 예외 → [`치트.md`](docs/치트.md) 5장.
- **DB 스키마는 마이그레이션으로만 바꾼다 — 서버가 기동할 때 자동 적용한다 (2026-10-11, [T-146](../tasks/archive/T-146-DB마이그레이션자동적용.md)).**
  - `Server/Shared/migrations/<4자리 번호>-<슬러그>.sql` · **번호 = `PRAGMA user_version`**. 다음 번호로 새 파일을 만들고, 이미 커밋된 파일은 고치지 않는다.
  - 기동 시 `DbMigrator`가 판보다 큰 번호를 번호순으로 적용한다 — 파일 하나 = 트랜잭션 하나, 적용 전 `game.sqlite3.v<판>-<시각>.bak` 백업(git 제외).
    파일 안에 `BEGIN`/`COMMIT`·`VACUUM`을 쓰지 않는다.
  - 번호가 겹치거나 비면, DB 판이 서버보다 높으면 **기동이 멈춘다.**
  - `game.sqlite3`는 git에 남는 본체다 — 서버를 한 번 띄워 적용한 DB를 **마이그레이션 파일과 같이 커밋한다.** 바뀌어 있으면 무조건 커밋한다.
  - **DB는 WAL로 열린다 (T-192)** — 도는 동안의 쓰기는 `game.sqlite3-wal`(git 제외)에 있다. **커밋 전에 서버를 끈다**(엔터·Ctrl+C로 끄면 체크포인트로 본체에 합친다).
    `-wal`이 남아 있으면 서버를 한 번 켰다 끄거나 `sqlite3 game.sqlite3 "PRAGMA wal_checkpoint(TRUNCATE);"` 뒤 커밋한다.
  - 데이터를 지우는 마이그레이션(`DELETE`·컬럼 삭제)은 원격 DB에 친구 데이터가 생기면 공지하고 돌린다.
  - 테스트의 `SqliteFixture.CreateSchema()`도 같은 파일로 테이블을 만든다 — DDL을 테스트에 베끼지 않는다.
- **포트·대기 주소(`ListenAddress` — 개발 127.0.0.1 · Docker 0.0.0.0)·DB 경로·경매장 주소·치트 하한·로그 수준(`LogLevel`)·개발용 로그인(`AllowDevLogin`)·스팀 설정(`Steam`)은 코드에 박지 않는다** — 게임 서버 `appsettings.json`의 `Game` 절(`GameSettings`). 원격(Docker)은 `docker-compose.yml`의 환경 변수로만 덮는다 → [`도커.md`](docs/도커.md)
  **스팀 Web API 키는 커밋하지 않는다** — 원격은 `Server/.env`(git 제외)에서 넘긴다 (T-207)
- 생성물(`Server/GameData`, `Server/Shared/Data`)은 직접 고치지 않는다.
  엑셀에서 고치고 파이프라인을 돌린다 — [`GameDesign/CLAUDE.md`](../GameDesign/CLAUDE.md) 참조.
  **엑셀 생성물은 커밋하지 않는다** — main 봇(`generate-data.yml`)이 만든다 (T-232).
- 코드는 한글 주석을 사용한다.

---

## 서버 스킬

서버 스킬은 `.claude/skills/server/`가 아니라 **`Server/.claude/skills/`** 에 있다
(디렉터리 스코프 — `Server/` 아래 파일을 다룰 때 적용된다).

| 스킬 | 경로 | 내용 |
|------|------|------|
| `packet-creator` | [`Server/.claude/skills/packet-creator/SKILL.md`](.claude/skills/packet-creator/SKILL.md) | MikaProtocol 패킷 추가 절차 (PacketId·MemoryPackable·핸들러) |
| `sqlite-sql-creator` | [`Server/.claude/skills/sqlite-sql-creator/SKILL.md`](.claude/skills/sqlite-sql-creator/SKILL.md) | SQLite DDL·쿼리 규칙 (STRICT·주석 필수·인덱스 근거) |
| `server-tdd` | [`Server/.claude/skills/server-tdd/SKILL.md`](.claude/skills/server-tdd/SKILL.md) | 서버 테스트 작성 규칙 + red-green 루프 (한글 테스트명·기대값 리터럴·목은 경계에서만) |
| `server-code-style` | [`Server/.claude/skills/server-code-style/SKILL.md`](.claude/skills/server-code-style/SKILL.md) | 서버 코드 작성 스타일 (주석은 꼭 필요한 곳에만·한글 주석) |

공용 스킬(`commit-convention`·`agent-log-reader` 등)은 루트 [`CLAUDE.md`](../CLAUDE.md) 참조.
