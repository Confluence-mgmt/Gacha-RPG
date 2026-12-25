-- Friends, requests, blocks and whom a player met in a battle. Only the code in Social/ writes these tables.
-- The ids that go out to a phone are random ones of the row, never of the other player, and never a number that counts up.

-- One row for each player who has something to do with friends. Whoever changes anything between two players locks both rows
-- first, in the order of the ids: server/README.md, lock order, 4.
CREATE TABLE friend_books (
    player_id  uuid PRIMARY KEY REFERENCES players (id),
    code       text NOT NULL UNIQUE CHECK (code ~ '^[0-9A-HJKMNP-TV-Z]{9}$'), -- nine signs, the last one is a check
    seen_at    timestamptz                             -- the last sign of the app. Null: never
);

-- One row for two players, so it can never be there for only one of them.
CREATE TABLE friendships (
    id         uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    low        uuid NOT NULL REFERENCES players (id),
    high       uuid NOT NULL REFERENCES players (id),
    since      timestamptz NOT NULL,
    UNIQUE (low, high),
    CHECK (low < high)
);
CREATE INDEX friendships_high ON friendships (high);

CREATE TABLE friend_requests (
    id         uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    from_id    uuid NOT NULL REFERENCES players (id),
    to_id      uuid REFERENCES players (id),           -- null: nobody has this code. The one who asks must not notice
    code       text,                                   -- what was typed. Null: asked after a battle
    asked_at   timestamptz NOT NULL,
    hidden     boolean NOT NULL,                       -- the one who was asked does not see it. Never tell the other one
    dead       boolean NOT NULL,                       -- it can never lead to a friendship
    UNIQUE (from_id, to_id),
    CHECK (from_id <> to_id),
    CHECK (to_id IS NOT NULL OR (code IS NOT NULL AND hidden AND dead)),
    CHECK (hidden OR NOT dead)
);
CREATE INDEX friend_requests_to ON friend_requests (to_id, hidden);

CREATE TABLE friend_blocks (
    id         uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    player_id  uuid NOT NULL REFERENCES players (id),  -- who blocks
    other_id   uuid NOT NULL REFERENCES players (id),
    blocked_at timestamptz NOT NULL,
    UNIQUE (player_id, other_id),
    CHECK (player_id <> other_id)
);

-- Whom a player fought together with. A row with "paid" stays for ever, also after the friendship and with a new code: it is
-- what stops a second reward for the same person. The others go after a while. Belongs to player_id alone.
CREATE TABLE friend_met (
    id         uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    player_id  uuid NOT NULL REFERENCES players (id),
    other_id   uuid NOT NULL REFERENCES players (id),
    met_at     timestamptz NOT NULL,
    paid       boolean NOT NULL,
    UNIQUE (player_id, other_id),
    CHECK (player_id <> other_id)
);

-- The sum of all first battles, which has a limit. Of its own, because it counts on when the reward in the config changes.
CREATE TABLE friend_rewards (
    player_id  uuid PRIMARY KEY REFERENCES players (id),
    total      bigint NOT NULL CHECK (total > 0)
);
