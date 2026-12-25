-- What players bought with what they earned, what a fight earns from events, and what became of left-over currency. Only the
-- code in Shops/ writes these tables.

-- Every purchase there ever was. The stock is counted from here.
CREATE TABLE shop_purchases (
    player_id     uuid NOT NULL REFERENCES players (id),
    id            bigint NOT NULL CHECK (id >= 1),            -- counted for each player: one count for all would say how many are sold
    request_id    uuid NOT NULL,
    shop          text NOT NULL CHECK (shop <> ''),
    line          text NOT NULL CHECK (line <> ''),           -- the id in the config, of its own in all shops and never used again
    seen          text NOT NULL CHECK (seen <> ''),           -- the mark of what the player was shown
    day           date NOT NULL,                              -- the day of the game
    count         bigint NOT NULL CHECK (count >= 1),
    bought_before bigint NOT NULL CHECK (bought_before >= 0), -- of this line, ever
    costs         jsonb NOT NULL,
    gives         jsonb NOT NULL,
    created_at    timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (player_id, id),
    UNIQUE (player_id, request_id),
    UNIQUE (player_id, line, bought_before)                   -- no two purchases count the same stock
);
CREATE INDEX shop_purchases_stock ON shop_purchases (player_id, line, day) INCLUDE (count);
CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON shop_purchases
    FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE shop_purchases ENABLE ALWAYS TRIGGER append_only;

-- What a win will give, written down when the fight begins, one row for each player in it. Old rows are dropped when the player
-- begins or wins another one.
CREATE TABLE event_fights (
    player_id uuid NOT NULL REFERENCES players (id),
    fight_id  uuid NOT NULL,
    stage     text NOT NULL CHECK (stage <> ''),
    earns     jsonb NOT NULL CHECK (jsonb_typeof(earns) = 'array'),
    began_at  timestamptz NOT NULL,
    paid_at   timestamptz,
    PRIMARY KEY (player_id, fight_id)
);

-- Currency that was turned into something else when its shop had closed.
CREATE TABLE event_leftovers (
    player_id  uuid NOT NULL REFERENCES players (id),
    event      text NOT NULL CHECK (event <> ''),
    day        date NOT NULL,                              -- of the job. Currency that came late is turned on a later one
    request_id uuid NOT NULL,
    took       text NOT NULL,
    took_count bigint NOT NULL CHECK (took_count >= 1),
    gave       text NOT NULL,
    gave_count bigint NOT NULL CHECK (gave_count >= 1),
    mail_id    bigint NOT NULL,
    created_at timestamptz NOT NULL,
    PRIMARY KEY (player_id, event, day)
);
CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON event_leftovers
    FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE event_leftovers ENABLE ALWAYS TRIGGER append_only;

-- The events of each config that a server started with, and when its other shops close. The next one must keep what the newest promised to players.
CREATE TABLE event_books (
    id      integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    content jsonb NOT NULL,
    kept_at timestamptz NOT NULL DEFAULT now()
);
CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON event_books
    FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE event_books ENABLE ALWAYS TRIGGER append_only;
