---
date: 2026-12-13
title: 레이드권 알림 · 보스 전체 공격 · 그림 없는 보스 · 상자 결과 글자 빠짐
tags: [client, ui, data]
---

# 레이드권 알림 · 보스 전체 공격 · 그림 없는 보스 · 상자 결과 글자 빠짐

## 목적 / 배경
- 이슈 #136의 클라 몫 처리 · 승리 창에 보스 줄이 필요 없다는 지적 · 상자 결과 칸에서 장비 레벨이 가끔 안 나온다는 제보 → `tasks/T-218`

## 변경 내용
- `SlotView` — 초기화를 `Initialize()`로 빼고 `Awake`·`SetSubVisible`·`Bind`·`Clear`가 먼저 부른다
- `ItemUseLabel`·`InventoryGridPresenter` — 레이드권 효과 문구와 "레이드 도전권 +N" 알림(`UI.ItemUse.EffectRaidTicket`)
- `RaidBattleTimeline.IsSameSwing` — 같은 시각에 온 보스 타격을 한 동작으로 묶는다
- `RaidResultPresenter` — 이기면 보스 줄을 뺀다
- `RaidModel.BlockedReason` — 잠김을 보스 선택보다 먼저 본다. 잠긴 계정은 보스 목록이 비어 안내 없이 [도전]만 꺼져 있었다
- `VisualCatalog.RaidBossBodyOf` — 그림 없는 보스는 첫 보스의 실루엣으로 상세 초상과 전투에 선다

## 주요 결정 / 근거
- **글자가 빠진 까닭** — 새로 만든 칸은 `Awake`보다 `Bind`가 먼저 올 수 있고, 그때 프리팹 상태로 켜진 적성 줄이 수량 글자를 끈 채 남았다. 칸을 더 만든 첫 개봉에서만 나서 '가끔'으로 보였다
- 보스 줄은 이겼을 때만 뺐다 — 졌을 때는 얼마나 남았는지가 다음 도전의 근거다
- 실루엣을 그림 목록(`raidBossTids`)에 넣지 않고 따로 빌리게 했다 — 목록 초상은 첫 글자가 더 잘 구별된다
- **보스 해금 버튼은 만들지 않았다** — PR #178이 비용 없는 보스 해금을 서버가 열게 해서 회색곰(2002)도 저절로 열린다

## 후속 작업 / 주의사항
- 스킬 이름 표시는 PR #177 머지 뒤(`RaidHitInfo.SkillTID`). 전체 공격은 만든 응답으로만 봤다
- 백년 소나무 정령(PR #178)은 실제 서버로 확인했다 — 목록 자동 추가 · 시간 초과 패배
- 잠긴 레이드의 조건 문구("숙소 Lv1")는 PR #180 머지 뒤 — `UnlockTable`에 건물 조건 컬럼이 아직 없다
