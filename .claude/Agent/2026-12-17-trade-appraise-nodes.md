---
date: 2026-12-17
title: 상회 · 감정소 트리 노드 4개 (T-249 · #201)
tags: [server, data, design, test]
---

# 상회 · 감정소 트리 노드 (T-249 · #201)

## 목적 / 배경
- 상회 1노드 · 감정소 0노드였다. 사용자 선택: 감정소 2 + 상회 2.

## 변경
- 효과 `SellPriceAdd`(19) · `AuctionListingFeeDiscount`(20) · 노드 602 · 603 · 701 · 702
- `User.ApplySellBoost`에 노드 더함 · `AuctionRules.ListingFee(total, discount)` · `User.AuctionListingFee` · `GetAppraiseCost`/`RelicChanceAddPermille` = 아티팩트 + 노드

## 주요 결정 / 근거
- 판매 수수료 할인 대신 등록비 할인 — 판매 수수료는 경매장 서버 정산에서 빠지고 판매자가 오프라인일 수 있다
- 감정소는 아티팩트 효과 4 · 5를 재사용 — 감정 할인 50% 상한이 둘을 함께 자른다
- 브랜치는 #208(T-243 · #206 포함) 위 — 효과 번호 10~18이 거기 있다
- 엑셀 `RequiredTraitTIDs`는 문자열 셀이다 — 숫자 셀로 쓰지 않는다

## 후속 작업 / 주의사항
- 클라: 새 효과 2종 설명 문구 · 트리 화면
