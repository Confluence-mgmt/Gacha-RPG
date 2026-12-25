-- Guilds, who is in them, invitations, requests, the weekly goal and reports. Only the code in Social/ writes these tables.
-- Needs 0010_friends.sql: the lock of a player is the row in friend_books, and whoever blocks is in friend_blocks.
-- Lock order: friend_books of the players, sorted, then the one row of guilds (server/README.md, 4). Whatever belongs to a
-- guild changes only under the lock of that row.

-- A guild that is closed keeps its row, because wins, rewards and reports point at it. Its words go when it closes.
CREATE TABLE guilds (
    id         uuid PRIMARY KEY DEFAULT gen_random_uuid(), -- random, and so nobody can count guilds
    name       text NOT NULL CHECK (octet_length(name) BETWEEN 1 AND 200),
    about      text NOT NULL CHECK (octet_length(about) <= 2000),
    open       boolean NOT NULL,                       -- anybody can come in without a question
    mark       uuid NOT NULL DEFAULT gen_random_uuid(), -- another one after each change of name, text or open. What a player saw
    edit_from  timestamptz NOT NULL,                   -- name and text cannot be changed before: after a reset
    week       date,                                   -- of the goal. Null: never won anything
    wins       bigint NOT NULL DEFAULT 0 CHECK (wins >= 0),
    reached    timestamptz[] NOT NULL DEFAULT '{}',    -- for each step, when
    members    integer NOT NULL DEFAULT 0 CHECK (members >= 0), -- how many rows guild_members has for it. Only the trigger below writes it
    made_at    timestamptz NOT NULL,
    closed_at  timestamptz
);
-- For "some open guilds with places": one step into this index for each number of members, however many guilds are full.
CREATE INDEX guilds_free ON guilds (members, id) WHERE open AND closed_at IS NULL;

-- The names in use. A row of its own, so that two guilds who want one name at the same moment do not both get it.
CREATE TABLE guild_names (
    key        text PRIMARY KEY CHECK (key ~ '^[a-z0-9]+$'), -- the same one for names that look alike
    guild_id   uuid NOT NULL REFERENCES guilds (id)
);
CREATE INDEX guild_names_guild ON guild_names (guild_id);
CREATE INDEX guild_names_start ON guild_names (key text_pattern_ops);

-- One row for each player who ever was in a guild, so nobody can be in two. The week goes along into the next guild.
CREATE TABLE guild_members (
    player_id  uuid PRIMARY KEY REFERENCES players (id),
    guild_id   uuid REFERENCES guilds (id),            -- null: in none
    entry_id   uuid UNIQUE,                            -- what the others say for this member. A new one each time
    role       smallint NOT NULL DEFAULT 0 CHECK (role BETWEEN 0 AND 2), -- member, officer, leader
    joined_at  timestamptz,
    left_at    timestamptz,                            -- null also for somebody who was removed: no wait then
    week       date,
    wins       bigint NOT NULL DEFAULT 0 CHECK (wins >= 0), -- own ones, for the guild of now
    paid       integer[] NOT NULL DEFAULT '{}',        -- the steps of the week, from any guild
    CHECK ((guild_id IS NULL) = (entry_id IS NULL) AND (guild_id IS NULL) = (joined_at IS NULL)),
    CHECK (guild_id IS NOT NULL OR role = 0)
);
CREATE INDEX guild_members_guild ON guild_members (guild_id);
CREATE UNIQUE INDEX guild_members_one_leader ON guild_members (guild_id) WHERE role = 2;

-- Whoever changes who is in a guild has the lock of its row already.
CREATE FUNCTION count_guild_members() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF TG_OP <> 'INSERT' AND OLD.guild_id IS NOT NULL THEN
        UPDATE guilds SET members = members - 1 WHERE id = OLD.guild_id;
    END IF;
    IF TG_OP <> 'DELETE' AND NEW.guild_id IS NOT NULL THEN
        UPDATE guilds SET members = members + 1 WHERE id = NEW.guild_id;
    END IF;
    RETURN NULL;
END $$;
CREATE TRIGGER count_in AFTER INSERT OR DELETE ON guild_members FOR EACH ROW EXECUTE FUNCTION count_guild_members();
CREATE TRIGGER count_move AFTER UPDATE ON guild_members FOR EACH ROW WHEN (OLD.guild_id IS DISTINCT FROM NEW.guild_id) EXECUTE FUNCTION count_guild_members();
ALTER TABLE guild_members ENABLE ALWAYS TRIGGER count_in;
ALTER TABLE guild_members ENABLE ALWAYS TRIGGER count_move;

CREATE TABLE guild_invites (
    id         uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    guild_id   uuid NOT NULL REFERENCES guilds (id),
    player_id  uuid REFERENCES players (id),           -- null: nobody has this code. The guild must not notice
    code       text,                                   -- what was typed. Null: from a list
    by_id      uuid NOT NULL REFERENCES players (id),
    invited_at timestamptz NOT NULL,
    hidden     boolean NOT NULL,                       -- the player does not see it. Never tell the guild
    dead       boolean NOT NULL,                       -- the one who invited may not any more: it lets nobody in
    UNIQUE (guild_id, player_id),
    CHECK (player_id IS NOT NULL OR (code IS NOT NULL AND hidden)),
    CHECK (hidden OR NOT dead)
);
CREATE INDEX guild_invites_player ON guild_invites (player_id);

CREATE TABLE guild_requests (
    id         uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    guild_id   uuid NOT NULL REFERENCES guilds (id),
    player_id  uuid NOT NULL REFERENCES players (id),
    asked_at   timestamptz NOT NULL,
    hidden     boolean NOT NULL,                       -- declined. Never tell the player
    taken      boolean NOT NULL,                       -- the player took it back. It stays, else asking again would undo a no
    UNIQUE (guild_id, player_id)
);
CREATE INDEX guild_requests_player ON guild_requests (player_id);

CREATE TABLE guild_removals (
    guild_id   uuid NOT NULL REFERENCES guilds (id),
    player_id  uuid NOT NULL REFERENCES players (id),
    removed_at timestamptz NOT NULL,
    day        date NOT NULL,                          -- of the game
    PRIMARY KEY (guild_id, player_id, removed_at)
);

-- One raid of one player, from its beginning. A raid only writes the rows of its own players and waits for no guild. Whoever
-- next has the lock of the guild counts them.
CREATE TABLE guild_wins (
    player_id  uuid NOT NULL REFERENCES players (id),
    fight_id   uuid NOT NULL,
    guild_id   uuid NOT NULL REFERENCES guilds (id),   -- when the fight began
    begun_at   timestamptz NOT NULL,
    won_at     timestamptz,
    counted_at timestamptz,
    PRIMARY KEY (player_id, fight_id),
    CHECK (won_at IS NOT NULL OR counted_at IS NULL)
);
CREATE INDEX guild_wins_old ON guild_wins (begun_at); -- for the night, which takes away old ones
CREATE INDEX guild_wins_open ON guild_wins (guild_id, won_at) WHERE won_at IS NOT NULL AND counted_at IS NULL;

-- What a player gets for a step of a week: one row whatever the guild, so it cannot be there twice. The mail comes after it.
CREATE TABLE guild_pays (
    player_id  uuid NOT NULL REFERENCES players (id),
    week       date NOT NULL,
    step       integer NOT NULL CHECK (step >= 0),
    guild_id   uuid NOT NULL REFERENCES guilds (id),
    gives      jsonb NOT NULL,                         -- as it was promised then, also when the config changes
    due_at     timestamptz NOT NULL,
    mailed_at  timestamptz,
    PRIMARY KEY (player_id, week, step)
);
CREATE INDEX guild_pays_open ON guild_pays (player_id, week, step) WHERE mailed_at IS NULL;

-- keep_friend_reward: 0010. What was mailed never becomes open again, and nothing else of a row changes.
CREATE TRIGGER keep_pay BEFORE DELETE ON guild_pays FOR EACH ROW EXECUTE FUNCTION keep_friend_reward();
CREATE TRIGGER pay_stays BEFORE UPDATE ON guild_pays FOR EACH ROW
    WHEN (OLD.mailed_at IS NOT NULL OR (NEW.player_id, NEW.week, NEW.step, NEW.guild_id, NEW.gives) IS DISTINCT FROM (OLD.player_id, OLD.week, OLD.step, OLD.guild_id, OLD.gives))
    EXECUTE FUNCTION keep_friend_reward();
CREATE TRIGGER keep_all BEFORE TRUNCATE ON guild_pays FOR EACH STATEMENT EXECUTE FUNCTION keep_friend_reward();
ALTER TABLE guild_pays ENABLE ALWAYS TRIGGER keep_pay;
ALTER TABLE guild_pays ENABLE ALWAYS TRIGGER pay_stays;
ALTER TABLE guild_pays ENABLE ALWAYS TRIGGER keep_all;

-- With the words as they were seen: they may be changed by the time somebody looks.
CREATE TABLE guild_reports (
    id          uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    guild_id    uuid NOT NULL REFERENCES guilds (id),
    mark        uuid NOT NULL,
    by_id       uuid NOT NULL REFERENCES players (id),
    reason      smallint NOT NULL CHECK (reason IN (1, 2)), -- the name, the text
    name        text NOT NULL,
    about       text NOT NULL,
    reported_at timestamptz NOT NULL,
    day         date NOT NULL,                         -- of the game
    done_at     timestamptz,
    UNIQUE (by_id, guild_id, mark)
);
CREATE INDEX guild_reports_open ON guild_reports (reported_at, id) WHERE done_at IS NULL;

-- Who took a name away, and which. For support, never for a phone.
CREATE TABLE guild_resets (
    id         uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    guild_id   uuid NOT NULL REFERENCES guilds (id),
    name       text NOT NULL,
    about      text NOT NULL,
    by_admin   text NOT NULL CHECK (by_admin <> ''),
    reset_at   timestamptz NOT NULL
);
CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON guild_resets FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE guild_resets ENABLE ALWAYS TRIGGER append_only;
