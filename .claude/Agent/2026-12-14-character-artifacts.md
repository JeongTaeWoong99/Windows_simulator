---
date: 2026-12-14
title: 캐릭터 아티팩트 — 테마 상자에서 나온 캐릭터에 함께 지급 (T-233)
tags: [server, data, design]
---

# 캐릭터 아티팩트 (T-233)

## 목적 / 배경
- 아티팩트 획득처를 캐릭터로 넓힌다. 규칙·목록 → `유물감정.md` 3.4 「캐릭터 아티팩트」 · `tasks/T-233-캐릭터아티팩트.md`

## 변경 내용
- `Artifact.xlsx` — `ArtifactTable` 050~064 · 새 시트 `CharacterArtifactTable`(첫 컬럼 `CharacterArtifactTID` = **CharacterTID 값 그대로**, `Ref CharacterTable.CharacterTID`)
- `GachaService.OpenBox` — `ItemType.Box`일 때만 `RollCharacterArtifacts`로 결과에 아티팩트를 얹은 뒤 칸 검사 · `SimulateBoxOpen`도 같은 판정(★ 조건 없음)
- `User.HasMaxStarCharacter(tid)` — 인벤토리 + 창고 개체 중 최고 ★

## 주요 결정 / 근거
- **무작위 8명은 시드 20261214로 뽑았다**(`random.sample(CharacterTable, 8)`). 다시 뽑지 않는다 — 데이터에 박힌 결과가 정본이다.
- **테마 상자 판별 = `ItemType.Box`.** 뽑기권은 `Consumable`, 레이드 상자는 캐릭터를 주지 않아 따로 거를 필요가 없다. 뽑기권을 상자로 바꾸면 이 판정이 조용히 켜진다.
- **★4 조건 = "지금 보유"**(사용자가 추천안으로 진행). 달성 기록을 DB에 두지 않았다 — ★4 개체를 팔면 다시 0%.
- 굴림을 상자 결과(`rolled`)에 얹어 기존 칸 검사·우편 경로를 그대로 탄다. 따로 지급하면 칸이 모자랄 때 아티팩트만 새어 나간다.
- 테스트용으로 `GachaService` 생성자에 `rollPermille`(0~999) 주입을 열었다.

## 후속 작업 / 주의사항
- **생성물(.bytes·GameData·DataLog·미러)은 커밋하지 않았다**(T-232 봇 규칙). T-232 봇이 main에 들어오기 전에 이 PR이 머지되면 `GameTable.CharacterArtifactTable`이 없어 서버 빌드가 깨진다 — 봇 다음에 머지하거나 머지 직후 파이프라인을 돌린다.
- 클라 아이콘 15장 → 이슈 #192
