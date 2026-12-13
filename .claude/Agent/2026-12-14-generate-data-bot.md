---
date: 2026-12-14
title: 엑셀 생성물은 main 봇이 생성 · PR에서 빼기 (T-232)
tags: [ci, data, pipeline, infra]
---

# 엑셀 생성물 main 봇 (T-232)

## 목적 / 배경
- 생성물(`.bytes` 등 바이너리)을 PR마다 커밋해 PR끼리 머지 충돌이 반복됐다. 사용자 지시: PR엔 엑셀만, main에서 생성 · 앞으로 생성물 커밋 금지 · AI 문서에만 기록.

## 변경 내용
- `generate-data.yml`(main 엑셀 변경 → 생성 → `.meta` → 봇 커밋 · 푸시) · `data-guard.yml`(PR에 생성물이 있으면 실패) · `make-mirror-meta.sh`
- 서버 · 클라 CI에 빌드 전 생성 단계와 `GameDesign/Excel/**` 감시
- 루트 · GameDesign · Server `CLAUDE.md` · `excel-table-creator` 스킬 — 생성물은 작업 트리에 두고 커밋에서만 뺀다(pathspec 제외 명령)

## 주요 결정 / 근거
- git 훅이 아니라 Actions — "PR 시"는 git 이벤트가 아니고, 푸시 시점 main 반영은 머지 전 상태를 main에 넣는다. 훅은 PC마다 설치해야 한다.
- 생성물을 git에서 아예 빼지 않았다 — Unity를 여는 사람이 매번 생성기(.NET SDK)를 돌려야 한다. main에는 계속 있다.
- 로컬에선 생성물을 되돌리지 않고 커밋에서만 뺀다 — 새 컬럼을 읽는 코드가 로컬에서 컴파일돼야 한다.
- `Loc_*.xlsx`는 생성기가 쓰지만 EN을 사람이 채우는 원본이라 PR에 넣는다(봇도 갱신 대상에 포함).
- 로컬 Git Bash로 `generate-tables.sh`를 돌려 main 생성물과 바이트까지 같음을 확인했다.

## 후속
- 열린 #185~#188은 생성물을 포함해 지킴이에 걸린다 — 이 PR 머지 후 생성물 변경을 빼서 다시 올린다.
