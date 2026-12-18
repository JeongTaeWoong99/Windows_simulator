---
date: 2026-12-18
title: 큰 회복 물약 상점 판매 중단 · 보스 상자 5% (T-252)
tags: [server, data, raid, shop]
---

# 큰 회복 물약 상점 판매 중단 · 보스 상자 5% (T-252)

## 목적 / 배경
- 사용자 지시: 큰 회복 물약은 희귀하게 둔다. 상점에서 팔지 않고, 회색곰부터 보스 상자에서 5%로 준다.

## 변경 내용
- `GameDesign/Excel/Raid.xlsx` `RaidBossTable`: `RewardBonusItemTID`(`ItemTable.ItemTID?`)와 `BonusItemChancePermille`(0~1000) 열을 추가. 보스 2~5는 100092 · 50.
- `GameDesign/Excel/Shop.xlsx`: `ShopTID` 7을 삭제.
- `Server/WSGameServer/Raid/RaidBoxReward.cs`: 추가 아이템을 따로 굴림. `Open(roll, bonusRoll)`으로 바꾸고, 확률이 있는데 아이템이 없으면 거절.
- `Server/WSGameServer/Raid/RaidCatalog.cs`: 새 열을 연결.
- `Server/WSGameServer/Gacha/GachaService.cs`: 당첨되면 추가 아이템 1개를 지급.
- 테스트: `RaidBoxRewardTest` 3개 · `RaidSheetTest` 2개 추가. 전체 1,547개 통과.
- 문서: 레이드 · 아이템 · 거래 · 게임기획코어.

## 주요 결정 / 근거
- 아티팩트 구간(합 1% 이하)에 넣지 않고 굴림을 따로 뒀다. 넣으면 상한 1%에 걸리고, 아티팩트와 물약이 서로를 밀어낸다.
- 열 이름은 물약 전용이 아니라 "추가 아이템"으로 일반화했다. 다른 보상에도 그대로 쓸 수 있다.

## 후속
- 클라: 보스 상세 보상 목록에 추가 아이템 표시 (이슈로 넘김).
