---
date: 2026-12-03
title: 새 계정 시작 구성 — 캐릭터 2명 배치 · 시작 자원
tags: [server, data]
---

# 새 계정 시작 구성 (T-019 · #171)

## 한 일
- 가입 트랜잭션(`AccountRepository.CreateAccountAsync`)에서 `1001` 램볼 → 1번 칸 농사, `1009` 동굴 박쥐 → 2번 칸 채굴(둘 다 Lv1)로 배치.
- 산업마다 첫 자원(그 `ItemType`의 가장 작은 TID — 10001·20001·30001·40001·50001)을 10개씩 인벤토리 0~4칸에.
- 상수 `SecondCharacterTid` · `StarterResourceCount`를 `Constants.xlsx`에 추가(이름 사용자 확인).
- 레벨테마 갱신 블록에 자원채취 추가 — T-209 PR에서 링크를 넣고 블록을 빠뜨렸다(검사기가 잡음).

## 후속
- 클라 실측(새 계정 첫 화면 — 두 칸 진행 · 인벤토리 5칸) — 태웅.
