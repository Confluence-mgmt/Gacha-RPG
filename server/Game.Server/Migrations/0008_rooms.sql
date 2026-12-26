-- Fights of raid rooms. A room itself lives in the memory of one server and is in no table. What must outlive a server stands
-- here: who paid for which fight, how it ended, and who still gets something for it.

-- The first part is fixed at the start, in the change that takes the energy. The second is written once, at the end.
CREATE TABLE room_fights (
    id          uuid PRIMARY KEY,
    raid        text NOT NULL,                      -- like the stage an id in the config
    stage       text NOT NULL,
    config_hash bytea NOT NULL,                     -- in config_contents: room_fight_config
    seed        bigint NOT NULL,                    -- the same 64 bits, read as a signed number
    payer_id    uuid NOT NULL REFERENCES players (id),
    paid        integer NOT NULL CHECK (paid >= 0), -- energy, only to show it. What comes back is what the payment itself says
    team        jsonb NOT NULL CHECK (jsonb_typeof(team) = 'array'), -- BattleUnit[] with all numbers and the Luck
    -- Who fought, and in which seat, also when one of them deletes the account: the others are paid by it.
    players     uuid[] NOT NULL,
    seats       smallint[] NOT NULL,
    start_hash  bigint NOT NULL,
    started_at  timestamptz NOT NULL DEFAULT clock_timestamp(),
    -- The server that plays it says again and again that it is still there. When it falls silent, another one ends the fight.
    alive_at    timestamptz NOT NULL DEFAULT clock_timestamp(),

    ended_at    timestamptz,
    result      text CHECK (result IN ('won', 'lost', 'cancelled')),
    ticks       integer CHECK (ticks >= 0),
    end_hash    bigint,
    -- What the payer got back for a fight that was not won, in a change of their own after the end. Null: it is still owed.
    energy_back integer CHECK (energy_back >= 0),

    CHECK (cardinality(players) > 0 AND cardinality(players) = cardinality(seats) AND payer_id = ANY(players)),
    CHECK (energy_back IS NULL OR (result IS NOT NULL AND result <> 'won')),
    CHECK ((ended_at IS NULL) = (result IS NULL)),
    CHECK (result NOT IN ('won', 'lost') OR (ticks IS NOT NULL AND end_hash IS NOT NULL))
);
-- The end is counted with the config of the start. Its table comes with a later number than this file, so this is no foreign key.
-- It comes to the same: nobody can take a row out of that table.
CREATE FUNCTION room_fight_config() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF NOT EXISTS (SELECT FROM config_contents WHERE content_hash = NEW.config_hash) THEN
        RAISE EXCEPTION 'room fight % has a config that is not kept', NEW.id USING ERRCODE = 'foreign_key_violation';
    END IF;
    RETURN NEW;
END
$$;
CREATE TRIGGER room_fight_config BEFORE INSERT ON room_fights FOR EACH ROW EXECUTE FUNCTION room_fight_config();
ALTER TABLE room_fights ENABLE ALWAYS TRIGGER room_fight_config;
CREATE INDEX room_fights_open ON room_fights (id) WHERE ended_at IS NULL;
CREATE INDEX room_fights_energy ON room_fights (id) WHERE result IN ('lost', 'cancelled') AND energy_back IS NULL;
CREATE INDEX room_fights_old ON room_fights (ended_at) WHERE ended_at IS NOT NULL;

CREATE TABLE room_fighters (
    fight_id   uuid NOT NULL REFERENCES room_fights (id) ON DELETE CASCADE,
    player_id  uuid NOT NULL REFERENCES players (id),
    seat       smallint NOT NULL CHECK (seat >= 0),
    started_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    -- fighting, then owed until the player's own change has given everything, then paid. Or none: left, or cancelled.
    state      text NOT NULL DEFAULT 'fighting' CHECK (state IN ('fighting', 'owed', 'paid', 'none')),
    acted      boolean,                             -- whether a tap of this player ever counted. Null until the end
    idle_win   timestamptz,                         -- when the fight was won, if this player did nothing in it and was paid
    reward     bytea,                               -- RoomReward, for a phone that was away. Only when paid
    PRIMARY KEY (fight_id, player_id),
    UNIQUE (fight_id, seat),
    CHECK ((state = 'fighting') = (acted IS NULL)),
    CHECK ((state = 'paid') = (reward IS NOT NULL)),
    CHECK (idle_win IS NULL OR (state = 'paid' AND NOT acted))
);
-- Nobody is in two fights, whatever rooms on whatever servers.
CREATE UNIQUE INDEX room_fighters_one_fight ON room_fighters (player_id) WHERE state = 'fighting';
CREATE INDEX room_fighters_owed ON room_fighters (fight_id, player_id) WHERE state = 'owed';
CREATE INDEX room_fighters_newest ON room_fighters (player_id, started_at DESC);
CREATE INDEX room_fighters_idle ON room_fighters (player_id, idle_win) WHERE idle_win IS NOT NULL;

CREATE FUNCTION guard_room_fight() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.ended_at IS NOT NULL AND (OLD.energy_back IS NOT NULL -- after the end only this, and once
        OR (NEW.alive_at, NEW.ended_at, NEW.result, NEW.ticks, NEW.end_hash) IS DISTINCT FROM (OLD.alive_at, OLD.ended_at, OLD.result, OLD.ticks, OLD.end_hash)) THEN
        RAISE EXCEPTION 'room fight % has ended', OLD.id USING ERRCODE = 'restrict_violation';
    END IF;
    IF (NEW.id, NEW.raid, NEW.stage, NEW.config_hash, NEW.seed, NEW.payer_id, NEW.paid, NEW.team, NEW.players, NEW.seats, NEW.start_hash, NEW.started_at)
        IS DISTINCT FROM (OLD.id, OLD.raid, OLD.stage, OLD.config_hash, OLD.seed, OLD.payer_id, OLD.paid, OLD.team, OLD.players, OLD.seats, OLD.start_hash, OLD.started_at) THEN
        RAISE EXCEPTION 'the start of room fight % is fixed', OLD.id USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END
$$;
CREATE TRIGGER guard_room_fight BEFORE UPDATE ON room_fights FOR EACH ROW EXECUTE FUNCTION guard_room_fight();
ALTER TABLE room_fights ENABLE ALWAYS TRIGGER guard_room_fight;

-- fighting to owed or none, owed to paid, and never back: so nobody is paid twice.
CREATE FUNCTION guard_room_fighter() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF (OLD.state, NEW.state) NOT IN (('fighting', 'owed'), ('fighting', 'none'), ('owed', 'paid'))
        OR (NEW.fight_id, NEW.player_id, NEW.seat, NEW.started_at) IS DISTINCT FROM (OLD.fight_id, OLD.player_id, OLD.seat, OLD.started_at)
        OR (OLD.acted IS NOT NULL AND NEW.acted IS DISTINCT FROM OLD.acted) THEN
        RAISE EXCEPTION 'player % in room fight % does not go from % to %', OLD.player_id, OLD.fight_id, OLD.state, NEW.state USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END
$$;
CREATE TRIGGER guard_room_fighter BEFORE UPDATE ON room_fighters FOR EACH ROW EXECUTE FUNCTION guard_room_fighter();
ALTER TABLE room_fighters ENABLE ALWAYS TRIGGER guard_room_fighter;

-- Only RoomJob deletes, and only what is long over and settled with everybody. The half rewards look back one day.
-- Whoever has no login any more has deleted the account (0015_privacy.sql), and is owed nothing.
CREATE FUNCTION guard_old_room_fight() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.ended_at IS NULL OR OLD.ended_at > now() - interval '7 days'
        OR EXISTS (SELECT FROM room_fighters WHERE fight_id = OLD.id AND state NOT IN ('paid', 'none'))
        OR (OLD.result <> 'won' AND OLD.energy_back IS NULL AND EXISTS (SELECT FROM logins WHERE player_id = OLD.payer_id)) THEN
        RAISE EXCEPTION 'a room fight that is open, young or not settled stays' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN OLD;
END
$$;
CREATE TRIGGER guard_old_room_fight BEFORE DELETE ON room_fights FOR EACH ROW EXECUTE FUNCTION guard_old_room_fight();
ALTER TABLE room_fights ENABLE ALWAYS TRIGGER guard_old_room_fight;

-- A row of a player goes only with its fight, or with the account.
CREATE FUNCTION guard_room_fighter_stays() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF EXISTS (SELECT FROM room_fights WHERE id = OLD.fight_id) AND EXISTS (SELECT FROM logins WHERE player_id = OLD.player_id) THEN
        RAISE EXCEPTION 'player % stays in room fight %', OLD.player_id, OLD.fight_id USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN OLD;
END
$$;
CREATE TRIGGER guard_room_fighter_stays BEFORE DELETE ON room_fighters FOR EACH ROW EXECUTE FUNCTION guard_room_fighter_stays();
ALTER TABLE room_fighters ENABLE ALWAYS TRIGGER guard_room_fighter_stays;

CREATE TRIGGER never_all BEFORE TRUNCATE ON room_fights FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE room_fights ENABLE ALWAYS TRIGGER never_all;
CREATE TRIGGER never_all BEFORE TRUNCATE ON room_fighters FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE room_fighters ENABLE ALWAYS TRIGGER never_all;
