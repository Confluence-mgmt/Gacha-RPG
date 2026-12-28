-- What the stores say about money that went back, and what we took for it. Only the code in Refunds/ writes these two tables.

-- One row for each purchase of which a store ever said such a thing: how much of it is paid back now, by its newest word. It can be here
-- before the purchase is booked, or for one that never is. So it points at no payment, and nobody is known for it then.
CREATE TABLE refunds (
    store       smallint NOT NULL CHECK (store IN (1, 2)),         -- the same three as in purchase_payments
    sandbox     boolean NOT NULL,
    key         text COLLATE "C" NOT NULL CHECK (octet_length(key) BETWEEN 1 AND 1000),
    id          uuid NOT NULL UNIQUE,                              -- ours, random: the job names its changes after it
    player_id   uuid REFERENCES players (id),                      -- of the payment. Null: there is none yet
    share       integer CHECK (share BETWEEN 0 AND 100000),        -- one of the two: thousandths of a percent that are paid back,
    pieces_left integer CHECK (pieces_left BETWEEN 0 AND 1000),    -- or how many pieces are still paid for
    said_at     timestamptz NOT NULL,                              -- when the store said it. The newest word counts, in whatever order they come
    turn        integer NOT NULL CHECK (turn > 0),                 -- one more each time that it says something else
    done_turn   integer NOT NULL DEFAULT 0 CHECK (done_turn >= 0), -- what of it is settled
    tries       integer NOT NULL DEFAULT 0,
    next_at     timestamptz NOT NULL,
    PRIMARY KEY (store, sandbox, key),
    CHECK ((share IS NULL) <> (pieces_left IS NULL)),
    CHECK (done_turn <= turn)
);
CREATE INDEX refunds_open ON refunds (next_at) WHERE turn > done_turn;
CREATE INDEX refunds_nobodys ON refunds (store, sandbox, key) WHERE player_id IS NULL;
CREATE INDEX refunds_player_id ON refunds (player_id);
CREATE TRIGGER never_another BEFORE UPDATE ON refunds FOR EACH ROW
    WHEN ((OLD.store, OLD.sandbox, OLD.key, OLD.id) IS DISTINCT FROM (NEW.store, NEW.sandbox, NEW.key, NEW.id)
        OR (OLD.player_id IS NOT NULL AND OLD.player_id IS DISTINCT FROM NEW.player_id)
        OR NEW.said_at < OLD.said_at OR NEW.turn < OLD.turn OR NEW.done_turn < OLD.done_turn)
    EXECUTE FUNCTION refuse_change();
ALTER TABLE refunds ENABLE ALWAYS TRIGGER never_another;
CREATE TRIGGER never_gone BEFORE DELETE OR TRUNCATE ON refunds FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE refunds ENABLE ALWAYS TRIGGER never_gone;

-- Each time that crystals went back for a refund. The wallet knows the same id: with it, it can undo exactly this one.
CREATE TABLE refund_parts (
    number    bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    id        uuid NOT NULL UNIQUE,
    player_id uuid NOT NULL REFERENCES players (id),
    store     smallint NOT NULL,
    sandbox   boolean NOT NULL,
    key       text COLLATE "C" NOT NULL,
    crystals  bigint NOT NULL CHECK (crystals > 0),
    taken_at  timestamptz NOT NULL,
    undone_at timestamptz,                                         -- the refund was taken back, or a part of it
    FOREIGN KEY (store, sandbox, key) REFERENCES refunds (store, sandbox, key)
);
CREATE INDEX refund_parts_key ON refund_parts (store, sandbox, key);
CREATE INDEX refund_parts_player_id ON refund_parts (player_id, number);
CREATE TRIGGER only_undone_once BEFORE UPDATE ON refund_parts FOR EACH ROW
    WHEN (OLD.undone_at IS NOT NULL OR NEW.undone_at IS NULL
        OR (OLD.number, OLD.id, OLD.player_id, OLD.store, OLD.sandbox, OLD.key, OLD.crystals, OLD.taken_at)
        IS DISTINCT FROM (NEW.number, NEW.id, NEW.player_id, NEW.store, NEW.sandbox, NEW.key, NEW.crystals, NEW.taken_at))
    EXECUTE FUNCTION refuse_change();
ALTER TABLE refund_parts ENABLE ALWAYS TRIGGER only_undone_once;
CREATE TRIGGER never_gone BEFORE DELETE OR TRUNCATE ON refund_parts FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE refund_parts ENABLE ALWAYS TRIGGER never_gone;

-- Numbers for the text of a mail, such as how many crystals went back. Null: its text has none.
ALTER TABLE mail ADD COLUMN facts jsonb;
