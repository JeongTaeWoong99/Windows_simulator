---
date: 2026-12-13
title: 경매장 계정 Lv30 잠금 표시
tags: [client, ui]
---

# 경매장 계정 Lv30 잠금 표시

## 목적 / 배경
- 서버가 Lv30 미만의 경매 요청을 거절한다(PR #170). 클라가 거절만 받던 것을 이슈 #175대로 미리 알린다 → `tasks/T-228`

## 변경 내용
- `AuctionModel` — 잠금 판정(`IsUnlocked`)과 문구(`LockedMessage`)의 주인. 입구 셋(메뉴 · 격자 · 판매 창)이 이것만 본다
- `MenuPresenter` — 아이콘 알파 0.4, `AccountLevelChanged`에서 다시 그린다
- `InventoryGridPresenter.TryQuickAuction` — `out opened`로 "Ctrl+우클릭을 소비했나"와 "경매장이 열렸나"를 가른다

## 주요 결정 / 근거
- 버튼 `interactable`을 끄지 않았다 — 끄면 눌러도 안내가 안 뜬다(사용자 결정: 흐리게 + 누르면 안내)
- `opened`를 나눈 이유 — 판매 창은 경매장이 열릴 때만 닫혀야 한다. 하나로 합치면 잠겼을 때 판매 창만 닫히거나, 우클릭이 카트 담기로 새어 나간다

## 후속 작업 / 주의사항
- 씬을 저장하면 LayoutGroup 계산값이 2,000줄 가까이 섞인다. 이번에는 HEAD 씬에 참조 한 줄만 넣고 Import + OpenScene을 리컴파일보다 먼저 했다
