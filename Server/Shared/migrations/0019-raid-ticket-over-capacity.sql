-- T-217 레이드권 — 아이템으로 얻은 티켓은 3장을 넘겨 쌓인다.
-- SQLite는 CHECK를 고칠 수 없어 표를 새로 만들어 옮긴다. 0016과 다른 곳은 ticket_count의 상한뿐이다.
CREATE TABLE t_user_raid_new (
    user_id            INTEGER PRIMARY KEY,                                 -- 소유 유저 (t_user.user_id)
    ticket_count       INTEGER NOT NULL CHECK (ticket_count >= 0),          -- 남은 티켓 수 (매일 충전은 3장까지 · 레이드권은 넘겨 쌓임)
    last_recharge_date TEXT    NOT NULL,                                    -- 마지막 충전 정산일 (한국시간 YYYY-MM-DD)
    party_slot_1       INTEGER NOT NULL DEFAULT 0 CHECK (party_slot_1 >= 0),  -- 선두 캐릭터 (0이면 빈 편성)
    party_slot_2       INTEGER NOT NULL DEFAULT 0 CHECK (party_slot_2 >= 0),  -- 두 번째 캐릭터 (0이면 빈 칸)
    party_slot_3       INTEGER NOT NULL DEFAULT 0 CHECK (party_slot_3 >= 0),  -- 세 번째 캐릭터 (0이면 빈 칸)
    CHECK (party_slot_2 = 0 OR party_slot_1 > 0),
    CHECK (party_slot_3 = 0 OR party_slot_2 > 0),
    CHECK (party_slot_2 = 0 OR party_slot_1 <> party_slot_2),
    CHECK (party_slot_3 = 0 OR (party_slot_1 <> party_slot_3 AND party_slot_2 <> party_slot_3))
) STRICT;

INSERT INTO t_user_raid_new (user_id, ticket_count, last_recharge_date, party_slot_1, party_slot_2, party_slot_3)
SELECT user_id, ticket_count, last_recharge_date, party_slot_1, party_slot_2, party_slot_3 FROM t_user_raid;

DROP TABLE t_user_raid;
ALTER TABLE t_user_raid_new RENAME TO t_user_raid;
