-- The Arena. The rules are in server/Game.Server/Arena/, here is what they need to find again.

-- One row for each player who has opened the Arena. A fight that ends can change the rows of two players: ArenaStore.LockAsync.
CREATE TABLE arena_players (
    player_id     uuid PRIMARY KEY REFERENCES players (id),
    season        integer NOT NULL,                      -- all below belongs to it. Twelve a year: SeasonCalendar
    class         smallint NOT NULL CHECK (class BETWEEN 0 AND 2), -- ArenaClass
    wins          integer NOT NULL CHECK (wins >= 0),    -- of a Beginner
    rank          integer NOT NULL CHECK (rank >= 0),    -- of a Fighter
    badges        integer NOT NULL CHECK (badges >= 0),
    rating        integer CHECK (rating >= 0),           -- null: has never been a Master
    ranks_paid    integer NOT NULL CHECK (ranks_paid >= 0),
    season_fights integer NOT NULL CHECK (season_fights >= 0),
    season_wins   integer NOT NULL CHECK (season_wins BETWEEN 0 AND season_fights),
    tries         integer NOT NULL CHECK (tries >= 0),   -- right for tries_at only
    tries_at      timestamptz NOT NULL,
    tries_ms      integer NOT NULL CHECK (tries_ms > 0), -- how long one took when this was saved, and how many could be kept
    tries_cap     integer NOT NULL CHECK (tries_cap > 0),
    defense       jsonb,                                 -- TeamUnit[]: which units it was saved from. Null: none yet
    defense_copy  integer NOT NULL CHECK (defense_copy >= 0),
    power         bigint NOT NULL CHECK (power >= 0),    -- of that copy. 0: none
    lost_count    integer CHECK (lost_count > 0),        -- lost defenses since the player came back last
    lost_at       timestamptz,
    offers_at     timestamptz NOT NULL,
    met           jsonb NOT NULL,                        -- Meeting[] of the last day
    seen_at       timestamptz NOT NULL,                  -- the last time the player did something here
    shuffle       bigint NOT NULL DEFAULT (random() * 9e18)::bigint, -- so that a list can be drawn anywhere among very many
    CHECK (class < 2 OR rating IS NOT NULL),
    CHECK ((lost_count IS NULL) = (lost_at IS NULL)),
    CHECK ((defense IS NULL) = (power = 0))
);
CREATE INDEX arena_players_by_power ON arena_players (season, power) WHERE power > 0;
CREATE INDEX arena_players_by_rating ON arena_players (season, rating) WHERE class = 2 AND power > 0;
CREATE INDEX arena_players_shuffled ON arena_players (season, shuffle) INCLUDE (power, class, rating) WHERE power > 0;
CREATE INDEX arena_players_of_season ON arena_players (season, player_id); -- for the job at the end of it

-- Saved defense teams with all their numbers. A row never changes. Gone when it is not the newest and no list names it.
CREATE TABLE arena_defenses (
    player_id uuid NOT NULL REFERENCES players (id),
    copy      integer NOT NULL CHECK (copy > 0),
    power     bigint NOT NULL CHECK (power > 0),
    team      jsonb NOT NULL CHECK (jsonb_typeof(team) = 'array'), -- BattleUnit[]
    saved_at  timestamptz NOT NULL,
    PRIMARY KEY (player_id, copy)
);
CREATE TRIGGER never_changed BEFORE UPDATE OR TRUNCATE ON arena_defenses FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE arena_defenses ENABLE ALWAYS TRIGGER never_changed;

-- Who can be fought now. The id is all that the phone gets of another player.
CREATE TABLE arena_offers (
    id        uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    player_id uuid NOT NULL REFERENCES players (id),
    place     smallint NOT NULL,
    rival_id  uuid,
    house     text,
    copy      integer,
    power     bigint NOT NULL CHECK (power > 0),
    rating    integer,
    too_weak  boolean NOT NULL,
    units     text[] NOT NULL,                           -- ids of the config, for the pictures
    UNIQUE (player_id, place),
    CHECK ((rival_id IS NULL) <> (house IS NULL) AND (rival_id IS NULL) = (copy IS NULL)),
    CHECK (rival_id <> player_id),
    FOREIGN KEY (rival_id, copy) REFERENCES arena_defenses (player_id, copy) -- so the copy stays as long as it is offered
);
CREATE INDEX arena_offers_of_copy ON arena_offers (rival_id, copy) WHERE rival_id IS NOT NULL;

-- Begun fights with both teams in them, so nothing that happens to a unit, a copy or the config changes one.
CREATE TABLE arena_fights (
    player_id      uuid NOT NULL REFERENCES players (id),
    id             uuid NOT NULL UNIQUE,                 -- the token
    season         integer NOT NULL,
    rival_id       uuid REFERENCES players (id),
    house          text,
    copy           integer,
    too_weak       boolean NOT NULL,
    rating         integer,                              -- of both when it began. Null: it moves none
    against_rating integer,
    against_power  bigint NOT NULL,
    config_hash    bytea NOT NULL REFERENCES config_contents (content_hash),
    damage_bp      integer NOT NULL,
    healing_bp     integer NOT NULL,
    seed           bigint NOT NULL,                      -- the same 64 bits, read as a signed number
    start_hash     bigint NOT NULL,
    mine           jsonb NOT NULL CHECK (jsonb_typeof(mine) = 'array'),   -- BattleUnit[]
    theirs         jsonb NOT NULL CHECK (jsonb_typeof(theirs) = 'array'),
    started_at     timestamptz NOT NULL,
    deadline       timestamptz NOT NULL,
    replays        integer NOT NULL DEFAULT 0 CHECK (replays >= 0),
    cut_short      boolean NOT NULL DEFAULT false,       -- our own time limit ended one of them. Too many are then no loss

    ended_at       timestamptz,
    result         text CHECK (result IN ('won', 'lost', 'differs', 'too_many_replays', 'given_up', 'too_late', 'not_counted')),
    rating_moved   integer,
    end_request    uuid,
    PRIMARY KEY (player_id, id),
    CHECK ((rival_id IS NULL) <> (house IS NULL)),
    CHECK (deadline > started_at),
    CHECK ((ended_at IS NULL) = (result IS NULL) AND (ended_at IS NULL) = (rating_moved IS NULL) AND (ended_at IS NULL) = (end_request IS NULL))
);
CREATE UNIQUE INDEX arena_fights_one_open ON arena_fights (player_id) WHERE ended_at IS NULL;
CREATE INDEX arena_fights_overdue ON arena_fights (deadline, id) WHERE ended_at IS NULL;
CREATE INDEX arena_fights_old ON arena_fights (ended_at) WHERE ended_at IS NOT NULL;

-- No fight ends twice, and nobody gets another team, seed or opponent on the way.
CREATE FUNCTION guard_arena_fight() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.ended_at IS NOT NULL THEN
        RAISE EXCEPTION 'fight % has ended', OLD.id USING ERRCODE = 'restrict_violation';
    END IF;
    IF to_jsonb(NEW) - '{replays,cut_short,ended_at,result,rating_moved,end_request}'::text[]
        IS DISTINCT FROM to_jsonb(OLD) - '{replays,cut_short,ended_at,result,rating_moved,end_request}'::text[] THEN
        RAISE EXCEPTION 'the start of fight % is fixed', OLD.id USING ERRCODE = 'restrict_violation';
    END IF;
    IF NEW.replays NOT IN (OLD.replays, OLD.replays + 1) THEN
        RAISE EXCEPTION 'the replays of fight % are counted one by one', OLD.id USING ERRCODE = 'restrict_violation';
    END IF;
    IF OLD.cut_short AND NOT NEW.cut_short THEN
        RAISE EXCEPTION 'the mark of fight % stays', OLD.id USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END
$$;
CREATE TRIGGER guard_arena_fight BEFORE UPDATE ON arena_fights FOR EACH ROW EXECUTE FUNCTION guard_arena_fight();
ALTER TABLE arena_fights ENABLE ALWAYS TRIGGER guard_arena_fight;

-- One row for each season that is over, made together with its table. Without it no Master is paid.
CREATE TABLE arena_seasons (
    season  integer PRIMARY KEY,
    made_at timestamptz NOT NULL,
    masters integer NOT NULL CHECK (masters >= 0),
    done_at timestamptz                                  -- everybody who played in it is settled. Only to save work
);

-- The kept table of a season: ArenaBook.Table.
CREATE TABLE arena_tables (
    season    integer NOT NULL REFERENCES arena_seasons (season),
    player_id uuid NOT NULL REFERENCES players (id),
    place     integer NOT NULL CHECK (place > 0),
    rating    integer NOT NULL,
    PRIMARY KEY (season, player_id)
);
CREATE TRIGGER never_changed BEFORE UPDATE OR TRUNCATE ON arena_tables FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE arena_tables ENABLE ALWAYS TRIGGER never_changed;

-- The mark "paid": one row for a player and a season, in the change that gives the reward and moves the player on.
CREATE TABLE arena_paid (
    player_id  uuid NOT NULL REFERENCES players (id),
    season     integer NOT NULL,
    class      smallint NOT NULL,                        -- as the season ended, like the next three
    rank       integer NOT NULL,
    rating     integer,
    place      integer CHECK (place > 0),                -- null: not in the table
    gives      jsonb NOT NULL,                           -- ItemAmount[]. Empty: there was nothing for it
    request_id uuid NOT NULL,
    paid_at    timestamptz NOT NULL,
    PRIMARY KEY (player_id, season)
);
CREATE TRIGGER never_changed BEFORE UPDATE OR TRUNCATE ON arena_paid FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE arena_paid ENABLE ALWAYS TRIGGER never_changed;
