---
date: 2026-12-13
title: 숙소 트리 1차 3노드 — 경험치 · 레이드 체력·공격력 · 물약 주머니 (T-224)
tags: [server, trait, building, raid, data]
---

# 숙소 트리 1차 3노드 (T-224)

## 목적 / 배경
- 숙소(건물 4)에 첫 트리 노드. 기획: 경험치 +2%/Lv(최대 15) · 레이드 체력·공격력 +2%/Lv(최대 10) · 물약 주머니 9단계(누적 1·1·2·2·3·3·4·4·5).
- 기획과 서버 구현을 한 작업으로 묶어 워크트리에서 한다는 사용자 지시(2026-12-13)의 첫 적용.

## 변경 내용
- `Enum.xlsx` `UserTraitEffect` — `CharacterExpAdd`(6) · `RaidStatAdd`(7) · `RaidPotionCapAdd`(8)
- `User.xlsx` `UserTraitTable` — `LevelValues`(`int[]`, 기본 빈 배열) 컬럼 + 401~403 행 · `Loc_UserTrait` EN
- `UserTraitCatalog` — 효과별 목록 `OfEffect` · `LevelValues` 개수 ≠ `MaxLevel − BaseLevel`이면 적재 실패
- `User.Trait.cs` — `GetTraitEffect(effect)` · `RaidPotionCapBonus` · `TraitEffectAt`(계단 우선, 없으면 레벨당 × 레벨) · 경험치 노드도 레벨 변경 전 정산
- `User.WorkStation.cs` — 경험치 `× (1000 + 인챈트 + 숙소) / 1000`
- `User.Raid.cs` — `BuildRaidFighterStats`의 체력·공격력 배율 합 시작값 = 숙소 노드
- 테스트 `UserLodgeTraitTest` · `RaidLodgeTraitTest` · `UserTraitCatalogTest` 실데이터 노드 수 19

## 주요 결정 / 근거
- 계단은 별도 표가 아니라 같은 행의 배열 컬럼 — 노드 하나의 정의가 한 행에 모인다. 비우면 기존 식이라 작업장 노드는 그대로.
- 물약 주머니는 값만 노출하고 쓰는 쪽은 T-221 — 물약이 아직 없다.
- `RaidLodgeTraitTest`는 숙소 Lv10을 DB에 미리 넣는다 — T-222(숙소 Lv1 = 레이드 해금)가 머지돼도 그대로 통과한다.

## 후속
- 클라 #75 — 숙소 트리 노드 3개
- T-221 — 상한 N + `RaidPotionCapBonus`
- T-222(PR #180)와 문서 몇 곳(게임기획코어 날짜 줄 · 숙소.md 상태 줄)이 겹친다 — 나중에 머지하는 쪽이 합친다
