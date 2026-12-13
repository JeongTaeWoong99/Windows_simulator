---
date: 2026-12-13
title: 레이드 보스 스킬 — 쿨타임 · 대상 규칙 3종 · 전투마다 첫 사용 시각 뽑기 (T-220)
tags: [server, raid, data, protocol, cheat]
---

# 레이드 보스 스킬 (T-220)

## 목적 / 배경
- 회색곰 우두머리(Lv20)의 「포효」(전체 공격)처럼 보스가 평타와 별개로 쿨타임 스킬을 쓰게 한다. 기획: `GameDesign/design/raid/README.md` 「보스 스킬」.

## 변경 내용
- 데이터: `Enum.xlsx` `RaidSkillTarget`(All·Front·Back) · `Raid.xlsx` `RaidSkillTable` 신설 + 「포효」 1행(임시값) · `RaidBossTable.SkillTIDs` · `Constants.xlsx` `RaidSkillFirstUseMinMs`/`MaxMs` · `Loc_RaidSkill.xlsx` EN
- `Server/WSGameServer/Raid/RaidBattleSimulator.cs` — `RaidBossSkill` 입력 · 행동 번호(참가자 · 평타 · 스킬 j) 우선순위 큐 · 살아 있는 캐릭터 기준 대상(앞에서부터 쓰러진다는 가정 제거) · `RaidBattleHit.SkillTid`
- `RaidCatalog` — 보스별 스킬 목록 · `RollSkillFirstUseMs`(10ms 단위) · 기동 시 범위 검증
- `User.Raid.cs` — 도전에 스킬·첫 사용 시각 연결 · 응답 `RaidHitInfo.SkillTID` · 치트 `SimulateRaid = 23`
- `MikaProtocol` — `RaidHitInfo.SkillTID` · `ECheatCommand.SimulateRaid`
- 테스트 3파일(`RaidBossSkillTest` · `RaidSkillFirstUseTest` · `RaidCheatTest`) · `Server/docs/치트.md` · 레이드 기획 문서

## 주요 결정 / 근거
- 첫 사용 시각은 사용자 결정으로 **전투마다 하나를 뽑아 모든 스킬이 공유**(처음 기획의 고정 1초에서 바뀜). 범위는 공용 상수, 단위 10ms는 코드 상수
- 같은 시각 순서: 편성 → 스킬(목록 순) → 평타. 기존 "편성 → 보스" 규칙 위에 얹었다
- 스킬 피해가 배율로 0이 되면 1 — 아무 일 없는 스킬 로그를 막는다
- 난수는 `Random? random = null` 관례(WeightedPicker와 같음). 같은 요청 ID 재전송은 저장된 결과를 돌려주므로 뽑기가 결과를 바꾸지 않는다

## 후속 작업 / 주의사항
- 「포효」를 쓰는 보스는 아직 없다 — 회색곰 행·연결은 T-219. 그 전에는 `SimulateRaid 1 1`로 돌문 수호자에 붙여 시험한다
- 클라: `RaidHitInfo.SkillTID` 연출 · 치트 창에 `SimulateRaid` — 이슈 #136
- 다른 세션 PR #176(T-217 레이드권)과 같은 `User.Raid.cs`를 고친다 — 머지 순서에 따라 충돌 가능
