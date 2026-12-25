-- What won fights gave, and the clears that count towards the sure main item. Only the code in Drops/ writes these tables.

-- One row for each fight that was won, alone or in a room. The Luck drops are rolled once, for everybody in it.
CREATE TABLE drop_fights (
    id             uuid PRIMARY KEY,                       -- the token of the battle or the id of the fight in the room
    stage          text NOT NULL CHECK (stage <> ''),
    config_version text NOT NULL CHECK (config_version <> ''), -- of the tables that were rolled
    players        uuid[] NOT NULL,                        -- the host first
    luck           integer[] NOT NULL CHECK (0 <= ALL (luck)), -- the highest of each party, before the caps of a room
    luck_drops     jsonb NOT NULL,                         -- one for each slot, also those that gave nothing
    got_main       boolean NOT NULL,                       -- one of them is the main item
    created_at     timestamptz NOT NULL DEFAULT now(),
    CHECK (cardinality(players) >= 1 AND cardinality(players) = cardinality(luck))
);

-- One row for each player and stage. It stays when the stage leaves the config, and goes on when it comes back.
CREATE TABLE drop_counters (
    player_id    uuid NOT NULL REFERENCES players (id),
    stage        text NOT NULL CHECK (stage <> ''),
    clears       integer NOT NULL CHECK (clears >= 1),
    without_main integer NOT NULL CHECK (without_main >= 0),
    PRIMARY KEY (player_id, stage),
    CHECK (without_main <= clears)
);

-- What each player got for themselves, and the counter that it was rolled with.
CREATE TABLE drop_clears (
    player_id           uuid NOT NULL REFERENCES players (id),
    fight_id            uuid NOT NULL REFERENCES drop_fights (id),
    stage               text NOT NULL,
    number              integer NOT NULL CHECK (number >= 1), -- the player's own count of clears of this stage
    without_main_before integer NOT NULL CHECK (without_main_before >= 0),
    own_drops           jsonb NOT NULL,                    -- one for each table of the stage, also those that gave nothing
    got_main            boolean NOT NULL,                  -- also when it was a Luck drop
    created_at          timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (player_id, fight_id),                     -- nobody gets the drops of one fight twice
    UNIQUE (player_id, stage, number)                      -- no clear counts twice
);

CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON drop_fights
    FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE drop_fights ENABLE ALWAYS TRIGGER append_only;
CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON drop_clears
    FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE drop_clears ENABLE ALWAYS TRIGGER append_only;
