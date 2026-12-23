---
date: 2026-12-23
title: 클라 보스 보상 · 장비 레이드 능력치 · 관리소 · 상회 · 감정소 특성 반영 (T-254)
tags: [client, ui, data, docs]
---

# 클라 보스 보상 · 장비 레이드 능력치 · 마을 3건물 특성 반영 (T-254)

## 목적 / 배경
- 서버·데이터가 먼저 끝난 6건(#218 #220 #219 #215 #209 #205)을 클라에 반영. 스팀 쪽(T-214 · T-210)은 App ID가 없어 건너뛰었다(사용자).

## 변경 내용
- `RaidBossDetailPresenter`: 재료 수량 범위 줄 · 추가 아이템 확률 칸.
- `RaidStats.OfEquip` + `EquipLabel` 툴팁 레이드 능력치 줄.
- `RaidModel.TicketCap` ← 서버 응답 · `RaidHeaderPresenter.EnsurePipCount`(칸 복제 · 형제 순서를 앞 칸 바로 뒤로 — 끝에 붙으면 [X] 뒤로 갔다).
- `PlayerDataModel`: 칸 수 · 매물 상한 · 등록비 · 판매 가산 · 감정비 · 부스트 상태 · `RequestBoost`. `ServerPacketHandler.ActiveBoostReceived`.
- `TraitPresenter`: 새 효과 문구 · 설명 · `Boost Button`(씬에 추가). Auction · Inventory 화면이 노드 값을 읽는다.
- `Loc_UI.xlsx` 33키.

## 주요 결정 / 근거
- 부스트 남은 시간은 끝 시각만 — 매초 갱신 없이도 충분하고 Update를 늘리지 않는다.
- 판매 가산은 줄마다 적용(표시용) — 서버 합산과 끝자리가 다를 수 있음을 일감에 남겼다.

## 후속
- ✅ (2026-12-23) 직접 실측 — 10배 숫자(목록·편성·전투·결과) · 레이드 능력치 툴팁 · 인챈트 고정 옵션 · 넘친 칸 65칸. 이슈 6건 '테스트 결과 문제 없음' 코멘트 후 닫고 T-254 Closed · 보관.
- 실측 중 결과 창 '9,520 / 34,750'이 준 피해 숫자에 붙어 보여 열 폭 조정(준 피해 110 · 남은 체력 180).
- 전투 중 피해 숫자 팝업끼리 겹치는 것은 기존 연출 — 손대지 않았다.
