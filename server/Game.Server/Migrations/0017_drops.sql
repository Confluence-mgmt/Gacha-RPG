-- What won fights gave, and the clears that count towards the sure main item. Only the code in Drops/ writes these tables.

-- One row for each fight that was won, alone or in a room. The Luck drops are rolled once, for everybody in it.
CREATE TABLE drop_fights (
    id             uuid PRIMARY KEY,                       -- the token of the battle or the id of the fight in the room
    stage          text NOT NULL CHECK (stage <> ''),
    config_version text NOT NULL CHECK (config_version <> ''), -- of the tables that were rolled
    payer          uuid NOT NULL,                          -- the host: whose Luck counts most
    players        uuid[] NOT NULL,                        -- everybody who began it
    luck           integer[] NOT NULL CHECK (0 <= ALL (luck)), -- the highest of each party, in the order of players, before the caps of a room
    luck_drops     jsonb NOT NULL,                         -- one for each slot, also those that gave nothing
    got_main       boolean NOT NULL,                       -- one of them is the main item
    created_at     timestamptz NOT NULL DEFAULT now(),
    CHECK (cardinality(players) = cardinality(luck)),
    CHECK (payer = ANY (players)),
    CHECK (array_position(players, NULL) IS NULL AND array_position(luck, NULL) IS NULL) -- a NULL would pass the lines above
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
    kept                boolean[] CHECK (cardinality(kept) >= 1 AND array_position(kept, NULL) IS NULL), -- only when the reward was halved: which of own_drops, then of luck_drops, stayed
    got_main            boolean NOT NULL,                  -- it was given, also as a Luck drop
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

-- Nobody gets the drops of a fight that they were not in. No foreign key can look into an array.
CREATE FUNCTION drop_clear_fits() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF NOT EXISTS (SELECT FROM drop_fights WHERE id = NEW.fight_id AND stage = NEW.stage AND NEW.player_id = ANY (players)) THEN
        RAISE EXCEPTION 'drop_clears: this player did not win this stage in this fight' USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END
$$;
CREATE TRIGGER fits BEFORE INSERT ON drop_clears FOR EACH ROW EXECUTE FUNCTION drop_clear_fits();
ALTER TABLE drop_clears ENABLE ALWAYS TRIGGER fits;

-- The way to the sure item cannot get lost while the account lives. Deleting an account takes its logins first.
CREATE FUNCTION drop_counter_stays() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF TG_OP = 'DELETE' THEN
        IF EXISTS (SELECT FROM logins WHERE player_id = OLD.player_id) THEN
            RAISE EXCEPTION 'drop_counters: this account still lives' USING ERRCODE = 'restrict_violation';
        END IF;
        RETURN OLD;
    END IF;
    IF (NEW.player_id, NEW.stage, NEW.clears) IS DISTINCT FROM (OLD.player_id, OLD.stage, OLD.clears + 1) THEN
        RAISE EXCEPTION 'drop_counters: only one more clear of the same player and stage' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END
$$;
CREATE TRIGGER stays BEFORE UPDATE OR DELETE ON drop_counters FOR EACH ROW EXECUTE FUNCTION drop_counter_stays();
ALTER TABLE drop_counters ENABLE ALWAYS TRIGGER stays;
CREATE TRIGGER no_truncate BEFORE TRUNCATE ON drop_counters FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE drop_counters ENABLE ALWAYS TRIGGER no_truncate;
