-- The second part of the admin page. Written only through Admin/AdminJob.cs, NumbersJob.cs and Summon/BannerPromises.cs.

-- One row for each time that something was off: the whole game, a feature, an event, a shop or a banner. Off now: on_at is null.
CREATE TABLE switches (
    id         bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    kind       text NOT NULL CHECK (kind IN ('all', 'feature', 'event', 'shop', 'banner')),
    name       text NOT NULL CHECK ((kind = 'all') = (name = '')),   -- the id in the config, or the first word of the call names
    text       text NOT NULL CHECK (text ~ '\S' AND length(text) <= 300),   -- what the players read
    until      timestamptz,                            -- when it is thought to be over. Only said, nothing opens by itself
    off_at     timestamptz NOT NULL DEFAULT clock_timestamp(),
    on_at      timestamptz,
    CHECK (on_at >= off_at)
);
-- Every change of a player asks this one, and it holds only what is off.
CREATE UNIQUE INDEX switches_off ON switches (kind, name) WHERE on_at IS NULL;

-- How long something was off decides how much later its end must be, so what is written down stays.
CREATE FUNCTION refuse_switch_change() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.on_at IS NOT NULL OR (to_jsonb(NEW) - '{text,until,on_at}'::text[]) IS DISTINCT FROM (to_jsonb(OLD) - '{text,until,on_at}'::text[]) THEN
        RAISE EXCEPTION 'the time that something was off cannot be changed' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END
$$;
CREATE TRIGGER written_once BEFORE UPDATE ON switches FOR EACH ROW EXECUTE FUNCTION refuse_switch_change();
ALTER TABLE switches ENABLE ALWAYS TRIGGER written_once;
CREATE TRIGGER never_deleted BEFORE DELETE OR TRUNCATE ON switches FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE switches ENABLE ALWAYS TRIGGER never_deleted;

-- The ends that players could see while it was off, as the config said then (ruling R52): of the thing itself, or of everything
-- that maintenance or a feature closed. Written when it goes off, and once more when it goes on for what opened in between.
CREATE TABLE switch_ends (
    switch_id  bigint NOT NULL REFERENCES switches (id),
    kind       text NOT NULL CHECK (kind IN ('event', 'shop', 'banner')),
    name       text NOT NULL,
    opened_at  timestamptz,                            -- null: it was open when it went off
    shown_end  timestamptz NOT NULL,
    PRIMARY KEY (switch_id, kind, name)
);
CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON switch_ends FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE switch_ends ENABLE ALWAYS TRIGGER append_only;

ALTER TABLE admin_log ADD COLUMN switch_id bigint REFERENCES switches (id);

-- When the banners of the newest config that a server started with open and end. A row is written only when it says something
-- else than the one before it, so that no config takes back an end that players have seen (ruling R52). As event_books.
CREATE TABLE banner_books (
    id         bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    content    jsonb NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now()
);
CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON banner_books
    FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE banner_books ENABLE ALWAYS TRIGGER append_only;

ALTER TABLE admin_log ADD COLUMN about uuid;           -- what else it was done to, such as a guild. Only an id

-- Players whose name was taken away and who still have to hear it. Without the name: it was rude, and nobody needs it again.
CREATE TABLE name_notices (
    id         bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    player_id  uuid NOT NULL REFERENCES players (id),
    at         timestamptz NOT NULL DEFAULT now(),
    told_at    timestamptz,
    given_up_at timestamptz,                           -- it did not work for so long that nobody can say whether a repeat would be a second mail
    CHECK (told_at IS NULL OR given_up_at IS NULL)
);
CREATE INDEX name_notices_waiting ON name_notices (id) WHERE told_at IS NULL AND given_up_at IS NULL;
CREATE INDEX name_notices_player ON name_notices (player_id);

-- The numbers of each finished day (spec 19.4), counted once by Admin/NumbersJob.cs. Only sums, nothing about a person.
-- No row: not counted. A zero means that somebody looked and there was nothing.
CREATE TABLE daily_numbers (
    day        date NOT NULL,                          -- UTC
    number     text NOT NULL CHECK (number ~ '^[a-z][a-z0-9_]*$'),
    about      text NOT NULL,                          -- empty: the whole game. Else a stage, a unit or a banner
    value      bigint NOT NULL CHECK (value >= 0),
    of_all     bigint CHECK (of_all >= value),         -- how many could have. Null: it is no part of anything
    PRIMARY KEY (day, number, about)
);
-- Both tables grow in the order of time, so an index of a few pages finds one day (postgresql.org/docs/16/brin-intro.html).
CREATE INDEX players_made ON players USING brin (created_at) WITH (pages_per_range = 32, autosummarize = on);
CREATE INDEX pulls_made ON pulls USING brin (created_at) WITH (pages_per_range = 32, autosummarize = on);
