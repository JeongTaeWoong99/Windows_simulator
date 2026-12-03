-- 0018 나침반 2종 정리 (T-216 · 이슈 #168) — 은빛 나침반(100011)을 지우고 황금 나침반(100037)으로 바꿔 준다.
-- 둘 다 상자 +100%였고 황금은 유물까지 오르므로 손해가 없다. 개수·남은 횟수는 그대로 옮긴다.
-- 대상: 인벤토리 · 창고 · 잠금 · 우편 첨부 · 슬롯 버프 · 자동 사용 · 자동 사용 환급 원장 · 경매 에스크로

-- 인벤토리(container 0) · 창고(container 1) — 칸마다 종류만 바꾼다. 같은 종류가 여러 칸에 있어도 된다
UPDATE t_user_inventory SET item_id = 100037 WHERE item_id = 100011;

-- 종류 잠금 — 은빛을 잠가 뒀으면 황금도 잠근다
INSERT OR IGNORE INTO t_user_item_lock (user_id, item_id)
SELECT user_id, 100037 FROM t_user_item_lock WHERE item_id = 100011;
DELETE FROM t_user_item_lock WHERE item_id = 100011;

-- 우편 첨부 — [ItemTID, 개수] 원소의 종류만 바꾼다
UPDATE t_user_mail
   SET items = (SELECT json_group_array(CASE WHEN json_extract(e.value, '$[0]') = 100011
                                             THEN json_set(e.value, '$[0]', 100037)
                                             ELSE json(e.value) END)
                  FROM json_each(t_user_mail.items) AS e)
 WHERE EXISTS (SELECT 1 FROM json_each(t_user_mail.items) AS e
                WHERE json_extract(e.value, '$[0]') = 100011);

-- 슬롯 버프 — 남은 횟수를 황금 버프에 합친다
INSERT INTO t_user_slot_buff (user_id, slot_index, item_tid, remaining)
SELECT user_id, slot_index, 100037, remaining FROM t_user_slot_buff WHERE item_tid = 100011
    ON CONFLICT (user_id, slot_index, item_tid) DO UPDATE SET remaining = remaining + excluded.remaining;
DELETE FROM t_user_slot_buff WHERE item_tid = 100011;

-- 자동 사용 ON — 은빛이 켜져 있었으면 황금을 켠다
INSERT OR IGNORE INTO t_user_slot_auto_use (user_id, slot_index, item_tid)
SELECT user_id, slot_index, 100037 FROM t_user_slot_auto_use WHERE item_tid = 100011;
DELETE FROM t_user_slot_auto_use WHERE item_tid = 100011;

-- 자동 사용 환급 원장(0015) — 아직 돌려받지 않은 개수를 황금으로 합친다
INSERT INTO t_user_slot_auto_use_refund (user_id, slot_index, item_tid, count)
SELECT user_id, slot_index, 100037, count FROM t_user_slot_auto_use_refund WHERE item_tid = 100011
    ON CONFLICT (user_id, slot_index, item_tid) DO UPDATE SET count = count + excluded.count;
DELETE FROM t_user_slot_auto_use_refund WHERE item_tid = 100011;

-- 경매 — 걸려 있는 은빛 매물은 반환 처리하고 에스크로는 비운다(0017과 같은 방식 · 테스트 단계).
-- 경매장 쪽 매물은 구매 시 메인 정산이 0행이라 실패하고, 만료로 사라진다.
UPDATE t_auction_trade SET state = 3, count = 0, closed_at = datetime('now')
 WHERE state = 1 AND kind = 1 AND tid = 100011;
