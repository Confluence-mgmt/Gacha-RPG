-- What the stores tell us by themselves, and what our own job found when it asked them. Only the code in StoreNotices/ writes the first
-- two tables. A notice never says what is true: it only makes us ask the store about that purchase.
CREATE TABLE store_notices (
    number      bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    store       smallint NOT NULL CHECK (store IN (1, 2)),         -- the numbers of PurchaseStore in the contracts
    id          text COLLATE "C" NOT NULL CHECK (octet_length(id) BETWEEN 1 AND 300), -- the store's own number of the notice, or one that our job makes. The same one is kept once
    kind        text NOT NULL,                                     -- what the store calls it
    detail      text NOT NULL,                                     -- for support, such as the number of the order. Empty: nothing
    sandbox     boolean,                                           -- null: Google does not say it in a notice
    key         text COLLATE "C" CHECK (octet_length(key) BETWEEN 1 AND 1000), -- which purchase, as in purchase_payments. Null: none
    start_id    uuid,                                              -- our id, where the store names that in place of the purchase
    player_id   uuid REFERENCES players (id),                      -- whose it is, once that is known
    is_question boolean NOT NULL,                                  -- the store wants an answer. We give none, it is there for support
    said_at     timestamptz NOT NULL,                              -- says the store
    kept_at     timestamptz NOT NULL,
    tries       integer NOT NULL DEFAULT 0,
    next_at     timestamptz NOT NULL,
    done_at     timestamptz,                                       -- null: still to be handled
    UNIQUE (store, id)
);
CREATE INDEX store_notices_open ON store_notices (store, next_at) WHERE done_at IS NULL;
CREATE INDEX store_notices_key ON store_notices (store, key) WHERE done_at IS NULL;
CREATE INDEX store_notices_player_id ON store_notices (player_id, number);
CREATE INDEX store_notices_nobodys ON store_notices (store, key) WHERE player_id IS NULL AND done_at IS NOT NULL AND key IS NOT NULL;
CREATE INDEX store_notices_done_at ON store_notices (done_at);

-- Up to when the job has asked the stores for what we missed. It goes on from here, however long it stood still.
CREATE TABLE store_marks (
    name       text PRIMARY KEY,                                   -- which question: CatchUpJob
    done_until timestamptz NOT NULL,
    after_id   uuid,                                               -- in the middle of a walk through all players: the last one
    tries      integer NOT NULL DEFAULT 0,
    next_at    timestamptz NOT NULL                                -- while one server asks, no other does
);

-- Purchases of which the store said that the money is still to come. Only the code in Purchases/ writes it. Two of them can belong to one
-- start, and each counts by itself for the monthly limit.
CREATE TABLE purchase_waits (
    store     smallint NOT NULL CHECK (store IN (1, 2)),
    sandbox   boolean NOT NULL,
    key       text COLLATE "C" NOT NULL CHECK (octet_length(key) BETWEEN 1 AND 1000),
    player_id uuid NOT NULL REFERENCES players (id),
    start_id  uuid NOT NULL REFERENCES purchase_starts (id),
    count_id  uuid NOT NULL,                                       -- its id in privacy_purchases
    counts    boolean NOT NULL,                                    -- false: its time to wait is over
    since     timestamptz NOT NULL,
    PRIMARY KEY (store, sandbox, key)
);
CREATE INDEX purchase_waits_player_id ON purchase_waits (player_id);
CREATE INDEX purchase_waits_since ON purchase_waits (since);
