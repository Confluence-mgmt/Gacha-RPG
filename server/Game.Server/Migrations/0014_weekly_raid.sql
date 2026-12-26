-- The Weekly Raid. The rules are in server/Game.Server/WeeklyRaid/, here is what they need to find again. The fights themselves are
-- those of the rooms: 0008_rooms.sql.

-- One row for each player and week with a win. It stays as long as the account, and only grows.
CREATE TABLE weekly_raid_weeks (
    player_id   uuid NOT NULL REFERENCES players (id),
    week        date NOT NULL,                        -- the day on which it began
    wins        integer NOT NULL CHECK (wins > 0),    -- with a reward. The first ones gave everything
    crystals    bigint NOT NULL CHECK (crystals >= 0), -- given by the raid in this week
    -- For a ranking of a later version: whoever reached the same first, and the highest damage in one fight.
    last_win_at timestamptz NOT NULL,
    best_damage bigint CHECK (best_damage >= 0),      -- null: nobody has counted it. Today no room does
    PRIMARY KEY (player_id, week)
);

-- Who began which fight, so that it counts for the week in which it began, however late it is paid. Written in the change that takes
-- the energy. Like the rooms it has no guild: 0018 has that.
CREATE TABLE weekly_raid_fights (
    fight_id  uuid NOT NULL,                          -- the one of room_fights, which may be deleted before
    player_id uuid NOT NULL REFERENCES players (id),
    week      date NOT NULL,
    raid      text NOT NULL,                          -- like the rules an id in the config
    rules     text[] NOT NULL,
    begun_at  timestamptz NOT NULL DEFAULT clock_timestamp(),
    paid_at   timestamptz,                            -- null for ever if it was not won, or if the player left
    PRIMARY KEY (player_id, fight_id)
);
CREATE INDEX weekly_raid_fights_old ON weekly_raid_fights (begun_at);

-- Once for ever.
CREATE TABLE weekly_raid_frames (
    player_id uuid NOT NULL REFERENCES players (id),
    frame     text NOT NULL,
    got_at    timestamptz NOT NULL DEFAULT clock_timestamp(),
    PRIMARY KEY (player_id, frame)
);

CREATE FUNCTION guard_weekly_raid_week() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF (NEW.player_id, NEW.week) IS DISTINCT FROM (OLD.player_id, OLD.week) OR NEW.wins < OLD.wins OR NEW.crystals < OLD.crystals THEN
        RAISE EXCEPTION 'the raid week % of player % only grows', OLD.week, OLD.player_id USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END
$$;
CREATE TRIGGER guard_weekly_raid_week BEFORE UPDATE ON weekly_raid_weeks FOR EACH ROW EXECUTE FUNCTION guard_weekly_raid_week();
ALTER TABLE weekly_raid_weeks ENABLE ALWAYS TRIGGER guard_weekly_raid_week;

-- The start is fixed, and it is paid once.
CREATE FUNCTION guard_weekly_raid_fight() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.paid_at IS NOT NULL OR NEW.paid_at IS NULL
        OR (NEW.fight_id, NEW.player_id, NEW.week, NEW.raid, NEW.rules, NEW.begun_at) IS DISTINCT FROM (OLD.fight_id, OLD.player_id, OLD.week, OLD.raid, OLD.rules, OLD.begun_at) THEN
        RAISE EXCEPTION 'raid fight % of player % is fixed', OLD.fight_id, OLD.player_id USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END
$$;
CREATE TRIGGER guard_weekly_raid_fight BEFORE UPDATE ON weekly_raid_fights FOR EACH ROW EXECUTE FUNCTION guard_weekly_raid_fight();
ALTER TABLE weekly_raid_fights ENABLE ALWAYS TRIGGER guard_weekly_raid_fight;

-- Whoever has no login any more has deleted the account (0015_privacy.sql). Then everything goes. Else weeks and frames stay, and a fight
-- until it is old and its room owes this player nothing: without it nobody could say what to give.
CREATE FUNCTION guard_weekly_raid_row() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF EXISTS (SELECT FROM logins WHERE player_id = OLD.player_id) THEN
        RAISE EXCEPTION 'player % keeps what is in %', OLD.player_id, TG_TABLE_NAME USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN OLD;
END
$$;
CREATE TRIGGER guard_weekly_raid_row BEFORE DELETE ON weekly_raid_weeks FOR EACH ROW EXECUTE FUNCTION guard_weekly_raid_row();
ALTER TABLE weekly_raid_weeks ENABLE ALWAYS TRIGGER guard_weekly_raid_row;
CREATE TRIGGER guard_weekly_raid_row BEFORE DELETE ON weekly_raid_frames FOR EACH ROW EXECUTE FUNCTION guard_weekly_raid_row();
ALTER TABLE weekly_raid_frames ENABLE ALWAYS TRIGGER guard_weekly_raid_row;

-- A server whose config does not know the raid, during a deploy or after a rollback, would pay only the drops of the stage and say "paid".
-- The right order marks the entry first, in the same change. A lost fight leaves it open, and is settled without it.
CREATE FUNCTION guard_weekly_raid_is_paid() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF EXISTS (SELECT FROM weekly_raid_fights WHERE player_id = NEW.player_id AND fight_id = NEW.fight_id AND paid_at IS NULL)
        AND EXISTS (SELECT FROM room_fights WHERE id = NEW.fight_id AND result = 'won') THEN
        RAISE EXCEPTION 'the raid of room fight % has not been paid to player %', NEW.fight_id, NEW.player_id USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END
$$;
CREATE TRIGGER guard_weekly_raid_is_paid BEFORE UPDATE ON room_fighters FOR EACH ROW WHEN (NEW.state = 'paid') EXECUTE FUNCTION guard_weekly_raid_is_paid();
ALTER TABLE room_fighters ENABLE ALWAYS TRIGGER guard_weekly_raid_is_paid;

CREATE FUNCTION guard_old_weekly_raid_fight() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF EXISTS (SELECT FROM logins WHERE player_id = OLD.player_id) AND (OLD.begun_at > now() - interval '7 days'
        OR EXISTS (SELECT FROM room_fighters WHERE fight_id = OLD.fight_id AND player_id = OLD.player_id AND state IN ('fighting', 'owed'))) THEN
        RAISE EXCEPTION 'a raid fight that is young or still owed stays' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN OLD;
END
$$;
CREATE TRIGGER guard_old_weekly_raid_fight BEFORE DELETE ON weekly_raid_fights FOR EACH ROW EXECUTE FUNCTION guard_old_weekly_raid_fight();
ALTER TABLE weekly_raid_fights ENABLE ALWAYS TRIGGER guard_old_weekly_raid_fight;

CREATE TRIGGER never_all BEFORE TRUNCATE ON weekly_raid_weeks FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE weekly_raid_weeks ENABLE ALWAYS TRIGGER never_all;
CREATE TRIGGER never_all BEFORE TRUNCATE ON weekly_raid_fights FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE weekly_raid_fights ENABLE ALWAYS TRIGGER never_all;
CREATE TRIGGER never_all BEFORE TRUNCATE ON weekly_raid_frames FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE weekly_raid_frames ENABLE ALWAYS TRIGGER never_all;
