-- The book of purchases before the shop opens (T-183). Two empty columns, so the table is locked for a moment only.
ALTER TABLE purchase_payments
    ADD COLUMN named_start uuid,                                   -- the start whose id came with it, also when it was held for another reason and paid none
    ADD COLUMN closed_at timestamptz,                              -- support put a held one away: the store says that the money went back
    ADD CONSTRAINT only_held_are_closed CHECK (closed_at IS NULL OR step = 2);
