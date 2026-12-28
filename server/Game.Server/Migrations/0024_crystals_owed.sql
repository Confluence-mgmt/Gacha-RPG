-- What a player owes after a refund: crystals that were already spent when their price went back. Only Wallet/ writes these tables.
-- The balance of the spec (18.2, test 3) is the crystals in the wallet minus this. The wallet itself never goes below zero.
CREATE TABLE crystals_owed (
    player_id uuid PRIMARY KEY REFERENCES players (id),
    amount    bigint NOT NULL CHECK (amount >= 0)
);

-- Why each debt is what it is. crystals_owed.amount is always the sum of the changes here.
CREATE TABLE crystals_owed_ledger (
    id            bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    player_id     uuid NOT NULL REFERENCES players (id),
    change        bigint NOT NULL CHECK (change <> 0),        -- above zero: more is owed
    balance_after bigint NOT NULL CHECK (balance_after >= 0),
    reason        text NOT NULL CHECK (reason <> ''),         -- of the refund, or of whatever gave the crystals that paid
    request_id    uuid NOT NULL,
    created_at    timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX crystals_owed_ledger_player_id ON crystals_owed_ledger (player_id, id) INCLUDE (change);
CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON crystals_owed_ledger
    FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE crystals_owed_ledger ENABLE ALWAYS TRIGGER append_only;

-- Each time that crystals were taken back, once: the id comes from whoever takes them. It is what an undo needs.
CREATE TABLE crystals_taken_back (
    id           uuid PRIMARY KEY,
    player_id    uuid NOT NULL REFERENCES players (id),
    count        bigint NOT NULL CHECK (count > 0),
    paid         bigint NOT NULL CHECK (paid >= 0),           -- so many bought ones went,
    free         bigint NOT NULL CHECK (free >= 0),           -- so many free ones,
    owed         bigint NOT NULL CHECK (owed >= 0),           -- and the rest became a debt
    after_entry  bigint NOT NULL CHECK (after_entry >= 0),    -- the player's last crystals in the ledger before it. The time would not do: it is that of the begin
    reason       text NOT NULL CHECK (reason <> ''),
    request_id   uuid NOT NULL,
    taken_at     timestamptz NOT NULL DEFAULT now(),
    undone_at    timestamptz,                                 -- the refund was taken back, and so was this
    CHECK (paid::numeric + free + owed = count)
);
CREATE INDEX crystals_taken_back_player_id ON crystals_taken_back (player_id);
CREATE TRIGGER only_undone_once BEFORE UPDATE ON crystals_taken_back FOR EACH ROW
    WHEN (OLD.undone_at IS NOT NULL OR NEW.undone_at IS NULL
        OR (OLD.id, OLD.player_id, OLD.count, OLD.paid, OLD.free, OLD.owed, OLD.after_entry, OLD.reason, OLD.request_id, OLD.taken_at)
        IS DISTINCT FROM (NEW.id, NEW.player_id, NEW.count, NEW.paid, NEW.free, NEW.owed, NEW.after_entry, NEW.reason, NEW.request_id, NEW.taken_at))
    EXECUTE FUNCTION refuse_change();
ALTER TABLE crystals_taken_back ENABLE ALWAYS TRIGGER only_undone_once;
CREATE TRIGGER never_gone BEFORE DELETE OR TRUNCATE ON crystals_taken_back FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE crystals_taken_back ENABLE ALWAYS TRIGGER never_gone;
