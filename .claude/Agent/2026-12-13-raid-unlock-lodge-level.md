---
date: 2026-12-13
title: 레이드 해금(2001)을 숙소 Lv1로 — 해금 표 건물 레벨 조건 (T-222)
tags: [server, unlock, raid, building, data]
---

# 레이드 해금을 숙소 레벨로 (T-222)

## 목적 / 배경
- 기획 확정: 레이드 해금(2001)은 마을 숙소 레벨로 연다(노드 아님 · 새 건물 없음). N = Lv1(테스트값, 사용자 확인).
- 전에는 레이드에 들어올 때(`InitializeRaid`) 2001을 강제로 열었다.

## 변경 내용
- `GameDesign/Excel/Unlock.xlsx` — `UnlockTable`에 `BuildingTID`(Ref `BuildingTable.BuildingTID?`) · `BuildingLevel` (컬럼명 사용자 확인). 2001 = 숙소(4) Lv1, 나머지 0
- `User.Unlock.cs` — `CheckUnlockConditions`에 건물 레벨 조건
- `User.Raid.cs` — 강제 `GrantUnlock` 제거. `RefreshRaidUnlocks` = `GrantReachedRaidUnlocks`(T-223의 비용 없는 레이드 해금 자동 열기) + `EnsureRaidProfile`(첫 보스가 열린 뒤에만 티켓 프로필)
- `User.Account.cs` — 계정 레벨업 때 `_raid is not null` 조건 없이 `RefreshRaidUnlocks`
- `User.Building.cs` — 건물 업그레이드 성공 · 건물 치트 뒤 `RefreshRaidUnlocks`
- 테스트 — `RaidLodgeUnlockTest`(3) 추가 · `RaidTestUsers.BuildLodge`(골드 200 채우고 숙소 Lv1) · 기존 `RaidFlowTest` · `RaidBossUnlockTest`는 로그인 뒤 숙소를 짓게 수정
- 기획 문서(레이드 · 해금 · 숙소 · 건물 · 게임기획코어 · 진행) · `Server/docs/치트.md`

## 주요 결정 / 근거
- 처음 기획은 "조건을 채우면 유저가 `C_UnlockRequest`로 연다"였지만, 같은 날 머지된 T-223이 "비용 없는 레이드 해금은 서버가 자동으로 연다"를 넣어 2001도 그 규칙에 태웠다 — 레이드 목록이 해금한 보스만 보내 클라가 열 길이 없다. 해금 원칙 5번에 예외로 적었다.
- 이미 2001이 열린 유저는 숙소가 없어도 되돌리지 않는다.

## 후속
- 클라 #136 — 잠긴 레이드에 "숙소 Lv1" 문구 · 숙소를 지으면 `S_UnlockResponse(2001)`
- 숙소 트리 노드는 T-224
