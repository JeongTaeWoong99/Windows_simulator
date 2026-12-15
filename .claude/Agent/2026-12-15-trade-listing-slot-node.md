---
date: 2026-12-15
title: 상회 트리 첫 노드 — 매물 칸 (T-243)
tags: [server, design, data, building, auction]
---

# 상회 트리 첫 노드 — 매물 칸 (T-243)

## 목적 / 배경
- 상회(건물 3)는 트리 노드가 0개라 포인트를 쓸 곳이 없었다(#201). 사용자가 브레인스토밍 끝에 "마켓에 올릴 수 있는 매물 개수" 노드를 골랐다.

## 변경 내용
- `Enum.xlsx` `UserTraitEffect.AuctionListingAdd = 10` · `User.xlsx` `UserTraitTable` 501 매물 칸(+1/Lv · 0→10 · (1,0)) · `Loc_UserTrait` EN "Listing Slots"
- `User.MaxActiveListings` = `AuctionRules.MaxActiveListings`(기본 20) + 노드 — 등록 판정이 이것을 본다
- 기획: 상회 1장 트리 · 건물 README · 특성 효과 표 · 거래 4장 상한 · 게임기획코어

## 주요 결정 / 근거
- TID 501 — 작업장이 1xx~3xx(개척 · 속도 · 산출량 단계)를 써서 "건물 번호 × 100" 규칙이 성립하지 않는다. 3xx가 차 있어 빈 5xx를 상회에 썼다. 감정소는 6xx로 이어 가면 된다
- 상한은 **등록할 때만** 본다. 노드는 되돌아가지 않으니 상한이 줄어 이미 올린 매물이 넘치는 경우는 없다

## 후속 작업 / 주의사항
- 클라 — 경매 화면 3곳(`AuctionMyListingPresenter` · `AuctionRegisterPresenter` · `AuctionText`)이 `Constants.AuctionMaxActiveListings`를 그대로 쓴다. 노드를 더한 값으로 바꿔야 등록 버튼이 서버보다 먼저 잠기지 않는다. `TraitPresenter`에 새 효과 표시도 필요
- 관리소 · 감정소 노드는 아직 0개(#201 남은 몫)
