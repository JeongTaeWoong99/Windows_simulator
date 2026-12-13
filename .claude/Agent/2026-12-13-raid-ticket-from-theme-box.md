---
date: 2026-12-13
title: 레이드권 아이템 — 테마 상자에서 지급 (T-217)
tags: [server, data, raid, gacha, migration]
---

# 레이드권 아이템 — 테마 상자에서 지급 (T-217)

## 목적 / 배경
- 레이드 티켓의 출처가 매일 충전 하나뿐이었다. 테마 상자에서 레이드권이 나오게 해 채취와 레이드를 잇는다 (진우 결정).

## 변경 내용
- `Enum.xlsx` `ItemUseEffect` — `RaidTicket = 8` (뒤에 추가)
- `Item.xlsx` — `ItemTable.Special` `100076` 레이드권(Consumable · Rare · 9999 · 500) · `ItemUseTable` `RaidTicket` 값 1
- `Loc_Item.xlsx` — EN `Raid Ticket` · 툴팁
- `Gacha.xlsx` — 테마 상자 풀 9·12·15·18·21·37에 `GachaItemTID x021` 레이드권 행(2·4·6·8·10·12%) · 아티팩트 가중치 재계산
- `RaidTicketState` — `AddFromItem`(상한 없음) · `Recharge`는 3장 이상이면 깎지 않고 날짜만 갱신
- `User.Raid.cs` `UseRaidTicket` — 미해금 `UnlockLocked` · 도전 중 `RaidInProgress` · 사용 후 `S_RaidStatusResponse`도 보냄
- 마이그레이션 `0019-raid-ticket-over-capacity.sql` — `t_user_raid` 재생성, `ticket_count` CHECK `0~3` → `>= 0`
- 테스트 — `RaidTicketStateTest` 2 · `RaidDbTest` 1 · `RaidFlowTest` 1(실제 SQLite) · `UserConsumableTest` 1 · `BoxSheetTest` 칸 비율을 상자별로

## 주요 결정 / 근거
- **아이템 방식** — 상자 풀·아이템 사용 경로를 그대로 쓴다. 상자에서 직접 카운터를 올리면 개봉 결과 형식이 바뀐다.
- **가중치는 기존 행을 건드리지 않는다** — 아티팩트 행과 레이드권 행만 바꿔 나머지 칸이 저절로 같은 비율로 준다.
  장비 레벨 7:3 같은 **정수 비율 테스트**가 깨지지 않는다.
- 총합을 **125의 배수**로 맞췄다 — `ArtifactRewardSheetTest`가 아티팩트 = 총합 × 8/1000을 **정확히** 요구한다.
- 도전 중 사용을 거절 — 도전 저장 콜백이 그때 계산한 티켓으로 `_raid`를 덮어써 더한 몫이 사라진다.
- 아이템 차감 저장과 레이드 프로필 저장은 다른 소모품처럼 각각 DB 작업으로 보낸다(한 트랜잭션 아님).

## 후속
- 클라: `ItemUseLabel`에 `RaidTicket` 효과 문구 · 사용 후 레이드 티켓 표시 갱신 (이슈로 넘김)
