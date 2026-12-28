-- What a Monthly Card and a Starter Pack still have to give. Only the code in Packs/ writes these tables. The payment itself stands in
-- purchase_payments and stays; these rows go with the account.

-- Rows must not get lost while the account lives: they are paid for. Deleting an account takes its logins first.
CREATE FUNCTION pack_stays() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF EXISTS (SELECT FROM logins WHERE player_id = OLD.player_id) THEN
        RAISE EXCEPTION '%: this account still lives', TG_TABLE_NAME USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN OLD;
END
$$;

-- One row for each payment of a card. The cards of a player run one after the other, in the order of the numbers.
CREATE TABLE monthly_cards (
    number     bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    player_id  uuid NOT NULL REFERENCES players (id),
    store      smallint NOT NULL,                                  -- these three: the payment
    sandbox    boolean NOT NULL,
    key        text COLLATE "C" NOT NULL,
    crystals   integer NOT NULL CHECK (crystals > 0),              -- each day, as it was when it was bought
    days       integer NOT NULL CHECK (days > 0),                  -- all that were bought
    kept       integer NOT NULL CHECK (kept BETWEEN 0 AND days),   -- of them still paid for. Fewer after a refund, 0 after a whole one
    reached    integer NOT NULL CHECK (reached BETWEEN 0 AND days), -- so many of its days have come, up to counted_to
    given      integer NOT NULL CHECK (given BETWEEN 0 AND reached), -- and for so many the player took the crystals
    counted_to date NOT NULL,                                      -- the last day of the game that was counted. The same in all cards of a player
    UNIQUE (store, sandbox, key),
    FOREIGN KEY (store, sandbox, key) REFERENCES purchase_payments (store, sandbox, key)
);
CREATE INDEX monthly_cards_player_id ON monthly_cards (player_id, number);
CREATE TRIGGER only_onward BEFORE UPDATE ON monthly_cards FOR EACH ROW
    WHEN ((OLD.number, OLD.player_id, OLD.store, OLD.sandbox, OLD.key, OLD.crystals, OLD.days)
            IS DISTINCT FROM (NEW.number, NEW.player_id, NEW.store, NEW.sandbox, NEW.key, NEW.crystals, NEW.days)
        OR NEW.reached < OLD.reached OR NEW.given < OLD.given OR NEW.counted_to < OLD.counted_to)
    EXECUTE FUNCTION refuse_change();
ALTER TABLE monthly_cards ENABLE ALWAYS TRIGGER only_onward;
CREATE TRIGGER stays BEFORE DELETE ON monthly_cards FOR EACH ROW EXECUTE FUNCTION pack_stays();
ALTER TABLE monthly_cards ENABLE ALWAYS TRIGGER stays;
CREATE TRIGGER no_truncate BEFORE TRUNCATE ON monthly_cards FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE monthly_cards ENABLE ALWAYS TRIGGER no_truncate;

-- The Starter Pack of a player, once for ever, also when its money went back. Its choice ticket is this row: it lies in no wallet and no box.
CREATE TABLE starter_packs (
    player_id  uuid PRIMARY KEY REFERENCES players (id),
    store      smallint NOT NULL,
    sandbox    boolean NOT NULL,
    key        text COLLATE "C" NOT NULL,
    offer      text NOT NULL CHECK (offer <> ''),                  -- the id in money.json, where the units of the ticket stand
    unit       text CHECK (unit <> ''),                            -- what the ticket was used for. Null: not used
    used_at    timestamptz,
    taken_back boolean NOT NULL DEFAULT false,                     -- all of the money went back. The ticket cannot be used, the unit stays
    UNIQUE (store, sandbox, key),
    FOREIGN KEY (store, sandbox, key) REFERENCES purchase_payments (store, sandbox, key),
    CHECK ((unit IS NULL) = (used_at IS NULL))
);
CREATE TRIGGER one_use BEFORE UPDATE ON starter_packs FOR EACH ROW
    WHEN ((OLD.player_id, OLD.store, OLD.sandbox, OLD.key, OLD.offer) IS DISTINCT FROM (NEW.player_id, NEW.store, NEW.sandbox, NEW.key, NEW.offer)
        OR (OLD.unit IS NOT NULL AND (OLD.unit, OLD.used_at) IS DISTINCT FROM (NEW.unit, NEW.used_at))
        OR (OLD.unit IS NULL AND NEW.unit IS NOT NULL AND (OLD.taken_back OR NEW.taken_back)))
    EXECUTE FUNCTION refuse_change();
ALTER TABLE starter_packs ENABLE ALWAYS TRIGGER one_use;
CREATE TRIGGER stays BEFORE DELETE ON starter_packs FOR EACH ROW EXECUTE FUNCTION pack_stays();
ALTER TABLE starter_packs ENABLE ALWAYS TRIGGER stays;
CREATE TRIGGER no_truncate BEFORE TRUNCATE ON starter_packs FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE starter_packs ENABLE ALWAYS TRIGGER no_truncate;
