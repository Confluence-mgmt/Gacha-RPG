-- Everything that is counted: crystals, gold, materials, tokens. One row for each player and item, so no column is added when
-- the config gets a new one. Whole numbers only.
-- No ON DELETE CASCADE here: the ledger could not follow, and would then no longer add up.
CREATE TABLE wallet (
    player_id uuid NOT NULL REFERENCES players (id),
    item      text NOT NULL CHECK (item ~ '^[a-z][a-z0-9_]*$'),
    amount    bigint NOT NULL CHECK (amount >= 0),
    PRIMARY KEY (player_id, item)
);

-- Why each balance is what it is. wallet.amount is always the sum of the changes here.
CREATE TABLE wallet_ledger (
    id            bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    player_id     uuid NOT NULL REFERENCES players (id),
    item          text NOT NULL,
    change        bigint NOT NULL CHECK (change <> 0),
    balance_after bigint NOT NULL CHECK (balance_after >= 0),
    reason        text NOT NULL CHECK (reason <> ''),
    request_id    uuid NOT NULL,
    created_at    timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX wallet_ledger_player_item ON wallet_ledger (player_id, item, id) INCLUDE (change); -- so the nightly proof can do without the rows

-- Rows can only be added. A trigger and not only missing rights, because it also stops the owner of the table and a superuser.
-- For each statement, because only that kind also sees TRUNCATE. ALWAYS: session_replication_role does not switch it off.
CREATE FUNCTION refuse_change() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION '% is append-only: % refused', TG_TABLE_NAME, TG_OP USING ERRCODE = 'restrict_violation';
END
$$;
CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON wallet_ledger
    FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE wallet_ledger ENABLE ALWAYS TRIGGER append_only;
