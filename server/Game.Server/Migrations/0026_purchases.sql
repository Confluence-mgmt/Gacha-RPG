-- The book of purchases. Only the code in Purchases/ writes these tables. No name, no address, no card, no local price is here.

-- What a player began to buy. The row stays: money can come long after, and then this is how we know for whom.
CREATE TABLE purchase_starts (
    id          uuid PRIMARY KEY,                                  -- ours, random. It travels inside the purchase
    player_id   uuid NOT NULL REFERENCES players (id),
    offer       text NOT NULL CHECK (offer <> ''),                 -- the id in money.json
    cents       bigint NOT NULL CHECK (cents > 0),                 -- the US price at that moment
    step        smallint NOT NULL CHECK (step BETWEEN 1 AND 4),    -- the numbers of StartStep
    started_at  timestamptz NOT NULL,
    waits_since timestamptz,                                       -- the store said that it waits for cash or a parent
    CHECK (step <> 2 OR waits_since IS NOT NULL)
);
CREATE INDEX purchase_starts_player_id ON purchase_starts (player_id, started_at);
CREATE INDEX purchase_starts_held ON purchase_starts (started_at) WHERE step IN (1, 2);
CREATE TRIGGER never_another BEFORE UPDATE ON purchase_starts FOR EACH ROW
    WHEN ((OLD.id, OLD.player_id, OLD.offer, OLD.cents, OLD.started_at) IS DISTINCT FROM (NEW.id, NEW.player_id, NEW.offer, NEW.cents, NEW.started_at))
    EXECUTE FUNCTION refuse_change();
ALTER TABLE purchase_starts ENABLE ALWAYS TRIGGER never_another;
CREATE TRIGGER paid_is_the_end BEFORE UPDATE ON purchase_starts FOR EACH ROW WHEN (OLD.step = 4) EXECUTE FUNCTION refuse_change();
ALTER TABLE purchase_starts ENABLE ALWAYS TRIGGER paid_is_the_end;
CREATE TRIGGER never_gone BEFORE DELETE OR TRUNCATE ON purchase_starts FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE purchase_starts ENABLE ALWAYS TRIGGER never_gone;

-- Everything that was paid, once: the primary key is what the store calls it. The request ids of the phones are kept for 7 days only
-- and say nothing here. Sandbox purchases have numbers of their own, which could be the same as those of real ones.
CREATE TABLE purchase_payments (
    store     smallint NOT NULL CHECK (store IN (1, 2)),           -- the numbers of PurchaseStore in the contracts
    sandbox   boolean NOT NULL,
    key       text COLLATE "C" NOT NULL CHECK (octet_length(key) BETWEEN 1 AND 1000), -- Apple: the transaction id. Google: the purchase token
    player_id uuid NOT NULL REFERENCES players (id),               -- who gets it
    start_id  uuid REFERENCES purchase_starts (id),                -- which start it paid. Null: none
    count_id  uuid,                                                -- its id in privacy_purchases
    product   text NOT NULL,                                       -- what the store calls the offer
    offer     text,                                                -- the id in money.json. Null: there is none
    pieces    integer NOT NULL CHECK (pieces > 0),
    step      smallint NOT NULL CHECK (step BETWEEN 1 AND 3),      -- the numbers of PaymentStep: given, held, money back
    reason    smallint CHECK (reason > 0),                         -- the numbers of WhyHeld
    cents     bigint NOT NULL CHECK (cents >= 0),
    crystals  bigint NOT NULL CHECK (crystals >= 0),               -- all that were given, with the doubling. All of them count as bought
    doubled   boolean NOT NULL,
    paid_at   timestamptz NOT NULL,                                -- says the store
    booked_at timestamptz NOT NULL,
    PRIMARY KEY (store, sandbox, key),
    CHECK ((step = 1) = (reason IS NULL)),
    CHECK ((step = 1) = (count_id IS NOT NULL)),
    CHECK (step <> 1 OR offer IS NOT NULL),
    CHECK (step = 1 OR (crystals = 0 AND NOT doubled AND start_id IS NULL))
);
CREATE UNIQUE INDEX purchase_payments_first ON purchase_payments (player_id, offer) WHERE doubled; -- the first of each size, once
CREATE UNIQUE INDEX purchase_payments_start_id ON purchase_payments (start_id);
CREATE INDEX purchase_payments_player_id ON purchase_payments (player_id);
-- What was given or goes back is final. Only what is held can still become one of the two.
CREATE TRIGGER final BEFORE UPDATE ON purchase_payments FOR EACH ROW WHEN (OLD.step <> 2) EXECUTE FUNCTION refuse_change();
ALTER TABLE purchase_payments ENABLE ALWAYS TRIGGER final;
CREATE TRIGGER never_gone BEFORE DELETE OR TRUNCATE ON purchase_payments FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE purchase_payments ENABLE ALWAYS TRIGGER never_gone;

-- What the store has still to be told: that a purchase is done, or that the money goes back. A row goes when the store knows.
CREATE TABLE purchase_closings (
    store      smallint NOT NULL,
    sandbox    boolean NOT NULL,
    key        text COLLATE "C" NOT NULL,
    player_id  uuid NOT NULL REFERENCES players (id),
    product    text NOT NULL,
    money_back boolean NOT NULL,
    paid_at    timestamptz NOT NULL,                               -- the days of the store count from here
    tries      integer NOT NULL DEFAULT 0,
    next_at    timestamptz NOT NULL,
    PRIMARY KEY (store, sandbox, key),
    FOREIGN KEY (store, sandbox, key) REFERENCES purchase_payments (store, sandbox, key)
);
CREATE INDEX purchase_closings_next_at ON purchase_closings (next_at);
CREATE INDEX purchase_closings_player_id ON purchase_closings (player_id);
