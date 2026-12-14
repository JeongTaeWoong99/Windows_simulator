-- T-240 관리소 액티브 부스트 — 4종이 하루 횟수를 함께 쓰고 한 번에 하나만 켜진다. 한 번도 켠 적 없으면 행이 없다.
CREATE TABLE t_user_active_boost (
    user_id          INTEGER PRIMARY KEY,                              -- 소유 유저 (t_user.user_id)
    used_count       INTEGER NOT NULL CHECK (used_count >= 0),         -- used_date에 쓴 횟수
    used_date        TEXT    NOT NULL,                                 -- 마지막으로 켠 날 (한국시간 YYYY-MM-DD)
    active_trait_tid INTEGER NOT NULL CHECK (active_trait_tid >= 0),   -- 마지막으로 켠 부스트 노드 (UserTraitTable.UserTraitTID)
    active_until     TEXT    NOT NULL                                  -- 마지막 부스트가 끝나는 시각 (UTC ISO-8601)
) STRICT;
-- 인덱스 없음 — 로그인 때 user_id(PK)로만 읽는다.
