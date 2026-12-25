-- Units and pieces of equipment, each a row of its own, the teams, the mail, and how each thing came and went.
-- Only the code in Box/ writes these tables. No ON DELETE CASCADE, because the history could not follow.

-- What a player bought on top of the places that everybody has. How many those are is in the config.
ALTER TABLE players
    ADD COLUMN unit_places_bought integer NOT NULL DEFAULT 0 CHECK (unit_places_bought >= 0),
    ADD COLUMN item_places_bought integer NOT NULL DEFAULT 0 CHECK (item_places_bought >= 0);

-- One row of numbers for units, equipment and mail together. So the id of one can never be taken for another.
CREATE SEQUENCE box_id;

-- The player is part of every key. So nothing can point at a thing of somebody else, not even by a mistake of ours.
CREATE TABLE units (
    player_id  uuid NOT NULL REFERENCES players (id),
    id         bigint NOT NULL UNIQUE,
    unit       text NOT NULL,                          -- the id in the config
    tier       smallint NOT NULL CHECK (tier BETWEEN 0 AND 4), -- what it is now, the number of Growth.UnitTier. How far it can go is in the config
    level      integer NOT NULL DEFAULT 1 CHECK (level >= 1),
    xp         integer NOT NULL DEFAULT 0 CHECK (xp >= 0), -- since the last level
    breaks     integer NOT NULL DEFAULT 0 CHECK (breaks >= 0),
    luck       integer NOT NULL CHECK (luck >= 0),
    boost_hp   integer NOT NULL DEFAULT 0 CHECK (boost_hp >= 0),
    boost_atk  integer NOT NULL DEFAULT 0 CHECK (boost_atk >= 0),
    boost_def  integer NOT NULL DEFAULT 0 CHECK (boost_def >= 0),
    locked     boolean NOT NULL DEFAULT false,
    PRIMARY KEY (player_id, id)
);

CREATE TABLE equipment (
    player_id  uuid NOT NULL REFERENCES players (id),
    id         bigint NOT NULL UNIQUE,
    item       text NOT NULL,                          -- the id in the config
    level      integer NOT NULL CHECK (level >= 1),
    breaks     integer NOT NULL CHECK (breaks >= 0),
    locked     boolean NOT NULL DEFAULT false,
    worn_by    bigint,
    worn_slot  smallint CHECK (worn_slot >= 0),
    PRIMARY KEY (player_id, id),
    CHECK ((worn_by IS NULL) = (worn_slot IS NULL)),
    UNIQUE (player_id, worn_by, worn_slot),            -- one item in one slot
    FOREIGN KEY (player_id, worn_by) REFERENCES units (player_id, id) -- a unit that wears something cannot be deleted
);

-- One row for each place that is taken.
CREATE TABLE teams (
    player_id  uuid NOT NULL REFERENCES players (id),
    team       smallint NOT NULL CHECK (team >= 1),
    place      smallint NOT NULL CHECK (place >= 1),
    unit_id    bigint NOT NULL,
    PRIMARY KEY (player_id, team, place),
    UNIQUE (player_id, team, unit_id),
    FOREIGN KEY (player_id, unit_id) REFERENCES units (player_id, id) -- nor one that is in a team
);

-- Mail that was claimed stays, with the request that claimed it.
CREATE TABLE mail (
    player_id       uuid NOT NULL REFERENCES players (id),
    id              bigint NOT NULL UNIQUE,
    contents        jsonb NOT NULL,
    reason          text NOT NULL CHECK (reason <> ''),
    request_id      uuid NOT NULL,
    created_at      timestamptz NOT NULL DEFAULT now(),
    claimed_at      timestamptz,
    claimed_request uuid,
    PRIMARY KEY (player_id, id),
    CHECK ((claimed_at IS NULL) = (claimed_request IS NULL))
);
CREATE INDEX mail_waiting ON mail (player_id, id) WHERE claimed_at IS NULL;

-- What happened to each unit and item: came, was changed, was used up. The row in units or equipment is always the newest
-- state here, and a thing that was used up is still here with all it had.
CREATE TABLE box_history (
    id         bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    player_id  uuid NOT NULL REFERENCES players (id),
    event      text NOT NULL CHECK (event IN ('given', 'changed', 'used', 'tokens')),
    thing_id   bigint,                                 -- null only for a duplicate that became tokens and never was in the box
    kind       text NOT NULL,                          -- the id in the config
    state      jsonb NOT NULL,
    reason     text NOT NULL CHECK (reason <> ''),
    request_id uuid NOT NULL,
    mail_id    bigint,                                 -- the mail it was claimed from
    created_at timestamptz NOT NULL DEFAULT now(),
    CHECK ((thing_id IS NULL) = (event = 'tokens'))
);
CREATE INDEX box_history_player ON box_history (player_id, id);
CREATE INDEX box_history_thing ON box_history (thing_id, id);
CREATE UNIQUE INDEX box_history_once ON box_history (thing_id, event) WHERE event IN ('given', 'used');

CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON box_history
    FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE box_history ENABLE ALWAYS TRIGGER append_only;
