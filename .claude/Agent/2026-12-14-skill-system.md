---
date: 2026-12-14
title: 공용 스킬 구조 — 보스·캐릭터 대칭 전투원 · 흡혈 패시브 · Skill.xlsx (T-228)
tags: [server, raid, skill, data, protocol]
---

# 공용 스킬 구조 (T-228)

## 목적 / 배경
- Lv40 박쥐 군주(T-229)의 흡혈을 넣기 전에, 사용자 지시 "보스가 가질 수 있는 것은 캐릭터도 가질 수 있게 · Raid 접두 없이 공용 SkillTable로"에 따라 구조부터 바꿨다.

## 변경 내용
- 데이터: 새 `Skill.xlsx`(`SkillTable` · `SkillOwnerTable`) · `Enum.xlsx`(`SkillKind` · `SkillEffect` · `SkillOwnerType` 추가, `RaidSkillTarget` → `SkillTarget`) · `Raid.xlsx`에서 `RaidSkillTable` 시트와 `RaidBossTable.SkillTIDs` 삭제 · 포효 이전 · `Loc_Skill.xlsx` EN(Roar)
- `Skill/SkillCatalog.cs` — 적재 때 행 검증(액티브=피해·대상·쿨타임 / 패시브=흡혈·None·0) · 보유자 존재 검증 · 보유자별 액티브 목록(SkillOwnerTID 순) · 흡혈 합
- `RaidBattleSimulator` — `RaidFighter`(스탯 + Skills + LifeStealPermille) 대칭. 행동 번호 = 전투원 × 칸 + 칸으로 같은 시각 순서를 만든다. 흡혈은 평타 실제 피해 × ‰, 최대 체력 상한. `RaidBattleHit.AttackerHeal`
- `RaidCatalog.BossFighter` · `RaidCatalog(SkillCatalog?)`(넘기면 적재는 넘긴 쪽) · `User.BuildRaidFighter`(캐릭터 → ★ → 장비 스킬)
- 프로토콜 `RaidHitInfo.AttackerHeal` · 치트 `SimulateRaid` 스킬 인자 = SkillTable 액티브
- 테스트 `RaidSkillTest`(이름 변경 + 6) · `SkillCatalogTest` · `RaidCharacterSkillTest` — 전체 1453 통과

## 주요 결정 / 근거
- grilling Q11″~Q22 확정 그대로. 스킬 피해는 흡혈하지 않는다(평타만).
- `SkillCatalog`는 별도 싱글턴 대신 `RaidCatalog`가 소유 — 지금 쓰는 곳이 레이드뿐이라 기동 순서를 늘리지 않았다.

## 후속
- T-229 갱도 박쥐 군주 Lv40(흡혈 300‰)
- 클라 #136 — 회복 숫자(`AttackerHeal`) · 캐릭터 스킬 로그(공격자가 캐릭터인 SkillTID)
