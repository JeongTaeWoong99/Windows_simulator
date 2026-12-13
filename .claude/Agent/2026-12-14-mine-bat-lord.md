---
date: 2026-12-14
title: 레이드 갱도 박쥐 군주 Lv40 — 흡혈 패시브 · 채굴 산출량 아티팩트 (T-229)
tags: [data, raid, skill, balance]
---

# 갱도 박쥐 군주 Lv40 (T-229)

## 목적 / 배경
- 라인업 Lv40 보스. 흡혈은 T-228 공용 스킬의 첫 실데이터 패시브.

## 변경 내용
- 엑셀: `RaidBossTable` 4 · `UnlockTable` 2004 · `GachaInfoTable` 40 · `ItemTable.Special` 100093/100094 · `ArtifactTable` 050~053 · `SkillTable` 2 흡혈 · `SkillOwnerTable` 2 · Loc EN
- 테스트: `RaidBossUnlockTest`(Lv40) · `UnlockCatalogTest`(12개) · `RaidSheetTest`(4번 보스 등급) · `SkillCatalogTest`(실데이터 흡혈 300) — 1455 통과
- 문서: 레이드 README · 유물감정 · 아이템 README · 게임기획코어

## 주요 결정 / 근거
- 수치는 임시 xUnit 탐색(평균 편성 고급 2 · 희귀 1, 스킬 첫 사용 11칸)으로 찾았다. 0.8초 · 흡혈 300이면 기준(★2 +3 패 · +4 승)에 맞는 창이 좁다(7개). 공격 20 · 체력 950을 골랐다 — 이긴 시간 32초, ★1은 +8까지 진다.
- 탐색 테스트는 커밋하지 않았다.

## 후속
- 클라 #136 — 박쥐 군주 그림 · 흡혈 회복 숫자
- 두더지 군주 Lv50(대상 고르기 `Back`은 이미 있음)
