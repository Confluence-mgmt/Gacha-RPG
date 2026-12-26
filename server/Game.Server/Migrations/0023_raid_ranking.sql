-- What the ranking of the Weekly Raid counts: the damage of each seat, and the best of a week. The rules are in
-- server/Game.Server/WeeklyRaid/, the damage itself comes from the sim of the room (Rooms/RaidFight.cs).

-- With the end of the fight, once. Null: from before this, still running, or cancelled.
ALTER TABLE room_fighters
    ADD COLUMN damage bigint CHECK (damage >= 0),
    ADD CONSTRAINT room_fighters_damage_at_the_end CHECK (damage IS NULL OR state <> 'fighting');

CREATE OR REPLACE FUNCTION guard_room_fighter() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF (OLD.state, NEW.state) NOT IN (('fighting', 'owed'), ('fighting', 'none'), ('owed', 'paid'))
        OR (NEW.fight_id, NEW.player_id, NEW.seat, NEW.started_at) IS DISTINCT FROM (OLD.fight_id, OLD.player_id, OLD.seat, OLD.started_at)
        OR (OLD.state <> 'fighting' AND NEW.damage IS DISTINCT FROM OLD.damage)
        OR (OLD.acted IS NOT NULL AND NEW.acted IS DISTINCT FROM OLD.acted) THEN
        RAISE EXCEPTION 'player % in room fight % does not go from % to %', OLD.player_id, OLD.fight_id, OLD.state, NEW.state USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END
$$;

-- A week now begins with the first fight that did any damage, and may have no win: it was lost, or left.
ALTER TABLE weekly_raid_weeks
    ADD COLUMN best_damage_at timestamptz, -- when that fight ended. Of two with the same the earlier one stands first
    ALTER COLUMN last_win_at DROP NOT NULL,
    DROP CONSTRAINT weekly_raid_weeks_wins_check,
    ADD CONSTRAINT weekly_raid_weeks_wins_check CHECK (wins >= 0 AND (wins = 0) = (last_win_at IS NULL)),
    ADD CONSTRAINT weekly_raid_weeks_damage_has_its_time CHECK ((best_damage IS NULL) = (best_damage_at IS NULL));

CREATE OR REPLACE FUNCTION guard_weekly_raid_week() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF (NEW.player_id, NEW.week) IS DISTINCT FROM (OLD.player_id, OLD.week) OR NEW.wins < OLD.wins OR NEW.crystals < OLD.crystals
        OR (OLD.best_damage IS NOT NULL AND (NEW.best_damage IS NULL OR NEW.best_damage < OLD.best_damage
            OR (NEW.best_damage = OLD.best_damage AND NEW.best_damage_at IS DISTINCT FROM OLD.best_damage_at))) THEN
        RAISE EXCEPTION 'the raid week % of player % only grows', OLD.week, OLD.player_id USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END
$$;

-- The first hundred are the first hundred lines of these, and the own place is a count in them.
CREATE INDEX weekly_raid_weeks_by_damage ON weekly_raid_weeks (week, best_damage DESC, best_damage_at, player_id) WHERE best_damage > 0;
CREATE INDEX weekly_raid_weeks_by_wins ON weekly_raid_weeks (week, wins DESC, last_win_at, player_id) WHERE wins > 0;
