-- Pulls, the counters behind the guarantee, and the free choice. Only the code in Summon/ writes these tables.

-- One row for each player and group of banners. It goes on to the next banner of the group and never runs out.
-- The kind is part of the key, so a wrong group in the config cannot carry a guarantee from equipment to units.
CREATE TABLE summon_counters (
    player_id     uuid NOT NULL REFERENCES players (id),
    kind          smallint NOT NULL,                       -- the number of Game.Config.BannerKind
    carry_group   text NOT NULL,
    since_best    integer NOT NULL CHECK (since_best >= 0),
    featured_sure boolean NOT NULL,
    pulls         integer NOT NULL CHECK (pulls >= 0),
    PRIMARY KEY (player_id, kind, carry_group),
    CHECK (since_best <= pulls)
);

-- Every pull there ever was. The counters are those that it was rolled with, before it.
CREATE TABLE pulls (
    player_id      uuid NOT NULL REFERENCES players (id),
    id             bigint NOT NULL CHECK (id >= 1),        -- counted for each player: one count for all would tell everybody how many are made
    request_id     uuid NOT NULL,
    place          smallint NOT NULL CHECK (place >= 1),   -- 1 up to the size of a multi pull
    banner         text NOT NULL CHECK (banner <> ''),
    banner_version text NOT NULL CHECK (banner_version <> ''),
    kind           smallint NOT NULL,
    carry_group    text NOT NULL,
    since_best     integer NOT NULL CHECK (since_best >= 0),
    featured_sure  boolean NOT NULL,
    pulls_before   integer NOT NULL CHECK (pulls_before >= 0),
    result         text NOT NULL CHECK (result <> ''),     -- the id in the config
    tier           smallint NOT NULL,                      -- the number of Contracts.SummonTier
    featured       boolean NOT NULL,
    created_at     timestamptz NOT NULL,
    PRIMARY KEY (player_id, id),
    UNIQUE (player_id, request_id, place),
    UNIQUE (player_id, kind, carry_group, pulls_before)    -- no counter is ever rolled with twice
);

-- The free choice of a unit: once for each account, whatever the banner (ruling R44). The key is what holds it.
CREATE TABLE summon_choices (
    player_id      uuid PRIMARY KEY REFERENCES players (id),
    request_id     uuid NOT NULL,
    banner         text NOT NULL CHECK (banner <> ''),
    banner_version text NOT NULL CHECK (banner_version <> ''),
    pulls_before   integer NOT NULL CHECK (pulls_before >= 1),
    result         text NOT NULL CHECK (result <> ''),
    created_at     timestamptz NOT NULL
);

CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON pulls
    FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE pulls ENABLE ALWAYS TRIGGER append_only;
CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON summon_choices
    FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE summon_choices ENABLE ALWAYS TRIGGER append_only;
