-- Friends, requests, blocks and whom a player met in a battle. Only the code in Social/ writes these tables.
-- The ids that go out to a phone are random ones of the row, never of the other player, and never a number that counts up.

-- One row for each player who has something to do with friends. Whoever changes anything between two players locks both rows
-- first, in the order of the ids: server/README.md, lock order, 4.
CREATE TABLE friend_books (
    player_id  uuid PRIMARY KEY REFERENCES players (id),
    code       text NOT NULL UNIQUE CHECK (code ~ '^[0-9A-HJKMNP-TV-Z]{9}$'), -- nine signs, the last one is a check
    seen_at    timestamptz                             -- the last sign of the app. Null: never
);

-- One row for two players, so it can never be there for only one of them.
CREATE TABLE friendships (
    id         uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    low        uuid NOT NULL REFERENCES players (id),
    high       uuid NOT NULL REFERENCES players (id),
    since      timestamptz NOT NULL,
    UNIQUE (low, high),
    CHECK (low < high)
);
CREATE INDEX friendships_high ON friendships (high);

CREATE TABLE friend_requests (
    id         uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    from_id    uuid NOT NULL REFERENCES players (id),
    to_id      uuid REFERENCES players (id),           -- null: nobody has this code. The one who asks must not notice
    code       text,                                   -- what was typed. Null: asked after a battle
    asked_at   timestamptz NOT NULL,
    hidden     boolean NOT NULL,                       -- the one who was asked does not see it. Never tell the other one
    dead       boolean NOT NULL,                       -- the one who asked does not want it any more: it is no yes
    taken      boolean NOT NULL DEFAULT false,         -- and took it back. The row stays, because it counts until it runs out
    UNIQUE (from_id, to_id),
    CHECK (from_id <> to_id),
    CHECK (to_id IS NOT NULL OR (code IS NOT NULL AND hidden)),
    CHECK (hidden OR NOT dead),
    CHECK (dead OR NOT taken)
);
CREATE INDEX friend_requests_to ON friend_requests (to_id, hidden);

CREATE TABLE friend_blocks (
    id         uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    player_id  uuid NOT NULL REFERENCES players (id),  -- who blocks
    other_id   uuid NOT NULL REFERENCES players (id),
    blocked_at timestamptz NOT NULL,
    UNIQUE (player_id, other_id),
    CHECK (player_id <> other_id)
);

-- Whom a player fought together with. A row with "paid" stays for ever, also after the friendship and with a new code: it is
-- what stops a second reward for the same person. The others go after a while. Belongs to player_id alone.
CREATE TABLE friend_met (
    id         uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    player_id  uuid NOT NULL REFERENCES players (id),
    other_id   uuid NOT NULL REFERENCES players (id),
    met_at     timestamptz NOT NULL,
    paid       boolean NOT NULL,
    UNIQUE (player_id, other_id),
    CHECK (player_id <> other_id)
);

-- The sum of all first battles, which has a limit. Of its own, because it counts on when the reward in the config changes.
CREATE TABLE friend_rewards (
    player_id  uuid PRIMARY KEY REFERENCES players (id),
    total      bigint NOT NULL CHECK (total BETWEEN 1 AND 1000) -- the limit that counts is in the config, this one is for a fault
);

-- What was given once stays written down while the account lives, or it could be given again. An account lives as long as
-- there is a way into it: the row in players stays for ever (server/README.md, deleting an account). ALWAYS as in 0002.
CREATE FUNCTION keep_friend_reward() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF TG_OP = 'TRUNCATE' THEN
        RAISE EXCEPTION '% refused on %', TG_OP, TG_TABLE_NAME USING ERRCODE = 'restrict_violation';
    ELSIF TG_OP = 'DELETE' THEN
        IF EXISTS (SELECT FROM logins WHERE player_id = OLD.player_id) THEN
            RAISE EXCEPTION '% keeps what was given while the account lives', TG_TABLE_NAME USING ERRCODE = 'restrict_violation';
        END IF;
        RETURN OLD;
    END IF;
    RAISE EXCEPTION '% never goes back', TG_TABLE_NAME USING ERRCODE = 'restrict_violation';
END
$$;
CREATE TRIGGER keep_paid BEFORE DELETE ON friend_met FOR EACH ROW WHEN (OLD.paid) EXECUTE FUNCTION keep_friend_reward();
CREATE TRIGGER paid_stays BEFORE UPDATE ON friend_met FOR EACH ROW
    WHEN (OLD.paid AND (NEW.player_id, NEW.other_id, NEW.paid) IS DISTINCT FROM (OLD.player_id, OLD.other_id, true)) EXECUTE FUNCTION keep_friend_reward();
CREATE TRIGGER keep_all BEFORE TRUNCATE ON friend_met FOR EACH STATEMENT EXECUTE FUNCTION keep_friend_reward();
CREATE TRIGGER keep_total BEFORE DELETE ON friend_rewards FOR EACH ROW EXECUTE FUNCTION keep_friend_reward();
CREATE TRIGGER total_grows BEFORE UPDATE ON friend_rewards FOR EACH ROW
    WHEN (NEW.player_id <> OLD.player_id OR NEW.total < OLD.total) EXECUTE FUNCTION keep_friend_reward();
CREATE TRIGGER keep_all BEFORE TRUNCATE ON friend_rewards FOR EACH STATEMENT EXECUTE FUNCTION keep_friend_reward();
ALTER TABLE friend_met ENABLE ALWAYS TRIGGER keep_paid;
ALTER TABLE friend_met ENABLE ALWAYS TRIGGER paid_stays;
ALTER TABLE friend_met ENABLE ALWAYS TRIGGER keep_all;
ALTER TABLE friend_rewards ENABLE ALWAYS TRIGGER keep_total;
ALTER TABLE friend_rewards ENABLE ALWAYS TRIGGER total_grows;
ALTER TABLE friend_rewards ENABLE ALWAYS TRIGGER keep_all;

-- No friendship beside a block. Two changes at one moment do not see each other here: against that both rows of friend_books
-- are locked first.
CREATE FUNCTION refuse_friend_beside_block() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE
    one   uuid := CASE TG_TABLE_NAME WHEN 'friendships' THEN to_jsonb(NEW) ->> 'low' ELSE to_jsonb(NEW) ->> 'player_id' END;
    other uuid := CASE TG_TABLE_NAME WHEN 'friendships' THEN to_jsonb(NEW) ->> 'high' ELSE to_jsonb(NEW) ->> 'other_id' END;
BEGIN
    IF TG_TABLE_NAME = 'friendships' AND EXISTS (SELECT FROM friend_blocks WHERE (player_id, other_id) IN ((one, other), (other, one)))
        OR TG_TABLE_NAME = 'friend_blocks' AND EXISTS (SELECT FROM friendships WHERE low = least(one, other) AND high = greatest(one, other)) THEN
        RAISE EXCEPTION 'a friendship beside a block' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END
$$;
CREATE TRIGGER no_friend_beside_block BEFORE INSERT OR UPDATE ON friendships FOR EACH ROW EXECUTE FUNCTION refuse_friend_beside_block();
CREATE TRIGGER no_friend_beside_block BEFORE INSERT OR UPDATE ON friend_blocks FOR EACH ROW EXECUTE FUNCTION refuse_friend_beside_block();
