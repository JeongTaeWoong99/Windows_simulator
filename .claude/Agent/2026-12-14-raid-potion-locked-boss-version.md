---
date: 2026-12-14
title: 레이드 물약 · 잠긴 보스 미리 보기 · 인간형 골렘 · 프레임 튐 · 빌드 버전
tags: [client, ui, editor, ci]
---

# 레이드 물약 · 잠긴 보스 미리 보기 · 프레임 튐 · 빌드 버전

## 목적 / 배경
- 이슈 #136(잠긴 보스 · 새 보스) · #189(물약) · #192(아이콘) · #198(버전 표기) 처리와 사용자 지적(골렘 교체 · 레이드 화면 프레임). 상세 규칙 → `Raid 규칙.md` · `CI.md` 2장

## 변경 내용
- `RaidModel` — 보스 목록을 표 전체로 세움(`SetBosses` · `IsBossUnlocked` · `DescribeLock`) · 물약(`PotionsToBring` · `ChangePotion`)
- `RaidBattleTimeline`/`Stage` — 재생 배수 `Pace` · 흡혈 · 물약 · 땅굴 기습
- `ArtifactCodexPresenter.SourceOf` — 레이드 보상이면 등급과 무관하게 레이드 줄
- `CheatWindow` 주기 다시 그리기를 창을 쓸 때만 · `WindowManager` 커서가 멈추면 레이캐스트 4프레임에 한 번
- `client-ci.yml` '버전 정하기' + `VersionLabelView`
- 그림(크레딧 0) — 돌문 수호자 · 박쥐 군주 · 두더지 군주 · 아이콘 33장

## 주요 결정 / 근거
- **프레임 튐의 범인은 게임이 아니라 에디터 치트 창이었다.** 도킹된 채 0.5초마다 다시 그리며 50~60ms — 121fps·최대 60ms → 138fps·최대 11ms. 빌드에는 없는 비용이라 게임 코드를 줄이는 방향으로 찾으면 안 나온다. 프로파일러에서 `EditorLoop`까지 봐야 한다.
- 남은 에디터 비용은 Game 뷰 Gizmos 토글(약 1.2ms)이다 — 사용자 설정이라 건드리지 않았다.
- **잠긴 보스를 서버에 더 달라고 하지 않았다.** 보스 능력치가 이미 클라 표에 있어 열린 목록과 합치면 된다.
- 잠금 조건은 앞선 해금부터 적는다 — 숙소가 없는데 "계정 Lv20"만 적으면 올려도 안 열린다.
- 물약 개수는 서버에 저장 칸이 없어 `PlayerPrefs`에 둔다.
- 도감 레이드 줄은 Special만 받던 조건 때문에 비어 사라졌었다 — 보스 아티팩트에 일반~영웅 등급이 붙은 뒤의 일이다.
- 씬은 원본에 Version Label 블록만 얹었다 — 에디터로 저장하면 레이아웃 자동 값 250곳이 섞인다.

## 후속 작업 / 주의사항
- CI가 `+` 든 버전을 받는지는 **푸시 뒤 첫 빌드에서** 확인한다(`CI.md` 3장).
- `RaidModel.PotionCap` · `PotionThresholdPermille`은 서버 사본이다.
- 넘긴 이슈 — #201 빈 건물 트리 3채 · #202 보스 밸런스 · #203 콘텐츠 점검. 새 `UserTraitEffect`가 오면 `TraitPresenter` 문구를 더한다.
