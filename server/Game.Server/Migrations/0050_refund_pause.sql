-- Refunds again and again (T-204): what is needed to count them, and why a held purchase was put away. Empty columns only, so each table is
-- locked for a moment. A server from before this file writes none of them and goes on as it did.
ALTER TABLE refunds
    ADD COLUMN back_since timestamptz,                             -- since when money of it is back, by our clock. Null: none is, or the refund was taken back
    ADD COLUMN asked      boolean,                                 -- false: the store or we gave it back by ourselves. Null: nobody said, and it counts like true
    ADD COLUMN spared_at  timestamptz;                             -- support says that it does not count against the player
UPDATE refunds SET back_since = said_at WHERE share > 0 OR pieces_left IS NOT NULL;
CREATE INDEX refunds_back_since ON refunds (back_since) WHERE back_since IS NOT NULL;

ALTER TABLE purchase_payments
    ADD COLUMN closed_why smallint;                                -- the numbers of WhyClosed. It counts only beside closed_at
