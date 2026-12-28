-- The ranking of the Masters (T-071). The rules are in server/Game.Server/Arena/, "The ranking" in its README.md.

ALTER TABLE arena_players
    ADD COLUMN ranked      boolean NOT NULL DEFAULT false, -- a Master with enough wins for the table (ArenaBook.MarkOf). A column of its own: how many are enough stands in /config, and no index can ask there
    ADD COLUMN week_at     timestamptz,                    -- the start of the week in which rating changed last. Null: never since there is a ranking
    ADD COLUMN week_rating integer;                        -- the rating with which that week began. Null: was not in the ranking then

-- The first places, the neighbours of anybody, and how many have which rating, without a look at the rows.
CREATE INDEX arena_players_ranked ON arena_players (season, rating, player_id) WHERE ranked;

-- How many had which rating when a week began: the place of any rating at that moment. One row a week, never changed.
CREATE TABLE arena_weeks (
    starts_at timestamptz PRIMARY KEY,
    season    integer NOT NULL,
    ratings   integer[] NOT NULL,                          -- each once, the highest first
    counts    integer[] NOT NULL,                          -- so many had that rating
    CHECK (cardinality(ratings) = cardinality(counts))
);
CREATE TRIGGER never_changed BEFORE UPDATE OR TRUNCATE ON arena_weeks FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE arena_weeks ENABLE ALWAYS TRIGGER never_changed;

-- The kept table by place, and what is too old by season.
CREATE INDEX arena_tables_by_place ON arena_tables (season, place, player_id);
CREATE INDEX arena_paid_by_season ON arena_paid (season);
