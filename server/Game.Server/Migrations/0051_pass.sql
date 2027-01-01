-- The pass (T-231). Only the code in Pass/ writes these tables.

-- No row: no point in this season yet.
CREATE TABLE pass_seasons (
    player_id uuid NOT NULL REFERENCES players (id),
    season    text NOT NULL CHECK (season <> ''),      -- the id in pass.json
    points    integer NOT NULL CHECK (points >= 0),
    paid_at   timestamptz,                             -- since then the player has the paid row. Nothing writes it before the shop opens (T-127)
    PRIMARY KEY (player_id, season)
);

-- What was taken: the key lets each reward be there once, whatever the code above it does.
CREATE TABLE pass_rewards (
    player_id       uuid NOT NULL,
    season          text NOT NULL,
    step            smallint NOT NULL CHECK (step >= 1),
    paid            boolean NOT NULL,                  -- of the paid row
    claimed_at      timestamptz NOT NULL,
    claimed_request uuid NOT NULL,
    PRIMARY KEY (player_id, season, step, paid),
    FOREIGN KEY (player_id, season) REFERENCES pass_seasons (player_id, season)
);

-- The paid row is closed here too, and not only in the code: without paid_at nothing of it can be written down as taken.
CREATE FUNCTION pass_paid_row_is_closed() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF NOT EXISTS (SELECT FROM pass_seasons s WHERE s.player_id = NEW.player_id AND s.season = NEW.season AND s.paid_at IS NOT NULL) THEN
        RAISE EXCEPTION 'pass_rewards: this player does not have the paid row' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END
$$;
CREATE TRIGGER paid_row BEFORE INSERT OR UPDATE ON pass_rewards FOR EACH ROW WHEN (NEW.paid) EXECUTE FUNCTION pass_paid_row_is_closed();
