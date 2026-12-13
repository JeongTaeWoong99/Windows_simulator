---
date: 2026-12-13
title: 레이드 보스 상자 구성 — 전용 재료 · 등급별 아티팩트 (T-225)
tags: [server, data, raid, artifact]
---

# 레이드 보스 상자 구성 — 전용 재료 · 등급별 아티팩트 (T-225)

## 목적 / 배경
- 레이드 상자가 골드 + Special 아티팩트 1종뿐이라 보스마다 개성이 없었다.
- 결정(사용자): 보스 전용 재료 확정 1개 · 아티팩트 일반/고급/희귀 · Lv30은 영웅 추가 · 한 번 굴려 최대 1개 · 합 1%.

## 변경 내용
- `RaidBossTable`: `RewardArtifactTID`·`ArtifactChancePermille` → `RewardMaterialTID`·`RewardMaterialCount`·`RewardArtifactTIDs`·`ArtifactChancePermilles`
- 재료 `100087`·`100088`(Misc) · 아티팩트 040~044 신설 · 023 Special→희귀 · 039 Special→영웅
- `RaidBoxReward`: 재료 + ‰ 구간 추첨(앞에서부터 누적) · 합 10‰ 상한 · 개수 불일치 거절
- `GachaService.RollRaidBoxes`: 재료를 Item 보상으로 함께 지급
- 클라 `ArtifactSources`·`ArtifactCodexPresenter`: 배열 컬럼을 읽게만 고침(컴파일 유지)

## 주요 결정 / 근거
- 별도 시트 대신 `RaidBossTable` 배열 컬럼 — 해금 표 `ItemTIDs`·`ItemCounts`와 같은 모양, 보스당 행 1개 유지
- 기존 Special 023·039는 지우지 않고 등급만 바꿔 재활용 — 이미 가진 유저의 아티팩트가 사라지지 않는다
- 재료는 뽑기 풀에 넣지 않는다 — `RaidSheetTest`가 지킨다

## 후속
- 재료 쓰는 곳 기획 미정
- 클라: 레이드 아티팩트가 Special이 아니게 되어 도감 「특수 줄」(Special만)에서 빠지고 등급 줄로 간다 — 클라 확인 필요
- 회색곰(T-219)도 같은 틀(재료 + 일반~희귀)
