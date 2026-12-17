---
date: 2026-12-17
title: 레이드 전투 고정값 10배 (T-245)
tags: [data, raid, excel, server-test]
---

# 레이드 전투 고정값 10배 (T-245)

## 목적 / 배경
- 장비 레이드 스탯을 설계(#207)하다 보니, 고급 무기 공격 3 같은 작은 값은 등급 배율 ×1.05나 레벨 배율을 곱해도 버림 때문에 그대로였다.
- 사용자 지시: "배율은 그대로 두고 전투 관련 현재 기획을 모두 10배".

## 변경 내용
- `GameDesign/Excel/Raid.xlsx`: `RaidStatTable.Value` 전부(355칸)와 `RaidBossTable.Attack` · `Health`(5개 보스)를 10배로 올림.
- `GameDesign/Excel/EquipEnchant.xlsx`: `EnchantOptionTable`의 `AttackFlat` · `HealthFlat` 12행을 10배로 올림.
- `Server/WSGameServer.Tests/Raid/RaidLodgeTraitTest.cs` · `RaidPotionFlowTest.cs`: 실데이터 기대값과 주석을 10배로 고침. 테스트 이름 하나(160 → 1600)도 바꿈.
- `GameDesign/design/raid/README.md`: 10배 규칙 한 줄 추가, 첫 보스 표와 보스별 수치를 고침.

## 주요 결정 / 근거
- 배율은 손대지 않음: 인챈트 % 옵션, 숙소 노드 ‰, 스킬 `ValuePermille`, 흡혈, 물약 회복 비율과 사용 기준, 공격 주기.
- 모든 고정값을 같은 배수로 바꿨으므로 승패와 시간은 그대로다. 실패한 3건 모두 체력 숫자만 정확히 10배가 되었고 결과와 시간은 같았다.
- 서버와 클라 코드에는 전투 수치를 박아 둔 곳이 없어 코드는 바꾸지 않음. 단위 테스트가 자체로 만든 수치(합성 스탯)는 그대로 둠.

## 후속
- Lv10~100 장비 레이드 스탯(#207)을 이 10배 단위로 설계한다. 1차안(기준값 × 등급 × `1 + Lv/20`)은 대화에서 결정을 기다리는 중이다.
