---
date: 2026-12-14
title: 레이드 황금 탐욕의 두더지 군주 Lv50 — 맨 뒤 기습 스킬 · 채굴 작업속도 아티팩트 (T-231)
tags: [data, raid, skill, balance]
---

# 황금 탐욕의 두더지 군주 Lv50 (T-231)

## 목적 / 배경
- 라인업 Lv50 보스. 기획 1차안 → grilling(Q1~Q4 전부 추천안)으로 정했다.
- T-230은 origin/main에서 다른 일감이 먼저 써서 T-231을 썼다.

## 변경 내용
- 엑셀: `RaidBossTable` 5 · `UnlockTable` 2005 · `GachaInfoTable` 41 · `ItemTable.Special` 100092/100093 · `ArtifactTable` 051~054 · `SkillTable` 3 땅굴 기습 · `SkillOwnerTable` 3 · Loc EN
- 테스트: `RaidBossUnlockTest`(Lv50) · `UnlockCatalogTest`(13개) · `RaidSheetTest`(5번 보스 등급) · `SkillCatalogTest`(실데이터 땅굴 기습) — 1457 통과
- 문서: 레이드 README · 유물감정 · 아이템 README · 게임기획코어

## 주요 결정 / 근거
- 맨 뒤 노림은 평타 대상 규칙을 새로 만들지 않고 액티브 스킬 대상 `Back`으로 — 평타 대상 항목은 캐릭터에게 의미가 없어 대칭 원칙에 비해 얻는 게 적다. 땅속 잠수(무적)·금 훔치기(패배 페널티)는 검증에서 뺐다.
- 수치는 임시 xUnit 탐색(T-229와 같은 방식, 커밋하지 않음). 공격 32 · 체력 2,100 — 승리 43초.

## 후속
- 클라 #136 — 두더지 군주 그림 · 땅굴 기습 연출(뒷줄 발밑)
