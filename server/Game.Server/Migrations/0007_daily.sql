-- Energy, login rewards and missions. Only the code in Daily/ writes these tables. What the numbers mean: the records there.

-- No row: this player never spent, bought or was counted, so it is full.
CREATE TABLE energy (
    player_id  uuid PRIMARY KEY REFERENCES players (id),
    points     integer NOT NULL CHECK (points >= 0),
    counted_at timestamptz NOT NULL,
    regen_ms   integer NOT NULL CHECK (regen_ms >= 1),
    cap        integer NOT NULL CHECK (cap >= 1),
    refill_day date,                                   -- of the last refill
    refills    integer NOT NULL CHECK (refills >= 0),  -- on that day
    CHECK ((refill_day IS NULL) = (refills = 0))
);

-- What each battle or room really cost, so that a lost one can give back exactly that, once. 0 for a free one.
CREATE TABLE energy_payments (
    player_id     uuid NOT NULL REFERENCES players (id),
    fight_id      uuid NOT NULL,
    paid          integer NOT NULL CHECK (paid >= 0),
    paid_at       timestamptz NOT NULL,
    given_back_at timestamptz,
    PRIMARY KEY (player_id, fight_id)
);

-- No row: nothing was ever claimed.
CREATE TABLE login_rewards (
    player_id uuid PRIMARY KEY REFERENCES players (id),
    last_day  date NOT NULL,
    claimed   integer NOT NULL CHECK (claimed >= 1)
);

-- The latest day and week that anything was counted for. A clock that goes back opens no older one.
CREATE TABLE mission_days (
    player_id uuid PRIMARY KEY REFERENCES players (id),
    day       date NOT NULL,
    week      date NOT NULL
);

-- Old rows are dropped when the player does something, some weeks after nothing can be claimed any more.
CREATE TABLE missions (
    player_id       uuid NOT NULL REFERENCES players (id),
    mission         text NOT NULL CHECK (mission <> ''),            -- the id in the config
    period          smallint NOT NULL CHECK (period BETWEEN 0 AND 2), -- the number of Daily.MissionPeriod
    from_day        date NOT NULL,
    done            integer NOT NULL CHECK (done >= 0),
    finished        boolean NOT NULL,
    claimed_at      timestamptz,
    claimed_request uuid,
    PRIMARY KEY (player_id, mission, period, from_day),
    CHECK ((period = 2) = (from_day = DATE '2000-01-01')),          -- a mission for once has one row for ever
    CHECK ((claimed_at IS NULL) = (claimed_request IS NULL)),
    CHECK (claimed_at IS NULL OR finished)
);
