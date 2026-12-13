# 2026-12-14 레이드 물약 (T-221)

## 결정 (grilling으로 확정)
- 물약 3종 15·30·50% · 상점만(500·1,500·4,000) · 레이드에서 물약 관련 보상 없음
- 가져가기: 도전 요청마다 싣는다(서버 저장 없음) · 상한 기본 3 + 숙소 403
- 마시기: 맞은 직후 기준 이하면 같은 시각 1개 · 큰 것부터 · 쓰러지는 한 방은 못 막음
- 기준: 기본 20% → 숙소 404 +2%×10(40%) → 아티팩트 47(+3%, 희귀, 산골) · 48(+5%, 영웅, 광부) · 49(+2%, 일반, 거래 불가, 얻는 곳 없음) = 50%
- 상자 아티팩트 칸: 칸 0.8%는 그대로, 칸 안에서 등급 가중치(Special 8 · 희귀 2 · 영웅 1)

## 구현
- `RaidBattleSimulator` — `RaidPotionPlan`·`RaidPotionUse` · 결과에 `PotionUses`·`UsedPotions`
- `User.Raid` — `BuildRaidPotionPlan` 검사 → 전투 → `TryConsumeItems`(별도 저장 작업) → 커밋. 우편함 경합(`RaidMailboxFullException`)이면 `GainItem`으로 돌려준다.
  물약 차감을 도전 트랜잭션에 넣지 않은 이유: 롤백되면 메모리 칸과 DB 칸이 어긋난다(빈 칸 행이 남음). 차감 저장 → 커밋 순서라 그 사이 장애면 플레이어가 손해 보는 쪽이다.
- `GachaPoolCatalog.SplitArtifactSlots` — 풀 아티팩트 행 Weight 합 = 칸, 등급 가중치로 재분배(나머지 큰 순). 새 행은 Weight 0.
- `ArtifactTable.Tradable`(bool, 기본 true) · `ArtifactRarityTable`(TID = GlobalRarity 값) 신설

## 함정
- `generate-tables.ps1` 출력을 `| grep | tail`로 받으면 10분 넘게 멈춘 것처럼 보였다 — 파일로 리다이렉트하면 바로 끝났다.
- 일감 번호 또 겹침: 규칙 변경 T-226 → T-232로 개명.
- 이스터에그 아티팩트 49는 치트 `GiveArtifact = 19`로만 받는다.
