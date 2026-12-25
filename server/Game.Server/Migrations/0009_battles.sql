-- The content of each config that a server ran with, once for each hash, and the battles that were begun with it.

-- Exactly the bytes that were hashed, so the row proves itself. Never deleted: a battle, a room or a fight of the Arena may
-- still need it, and there are few. config_versions does not point here, because a server from before this file publishes
-- without a content while the servers are being replaced.
CREATE TABLE config_contents (
    content_hash bytea PRIMARY KEY,
    content      bytea NOT NULL,
    stored_at    timestamptz NOT NULL DEFAULT now(),
    CHECK (content_hash = sha256(content))
);
CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON config_contents
    FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE config_contents ENABLE ALWAYS TRIGGER append_only;

-- Fights that run on the phone. The first part is fixed at the start, the second is written once, at the end.
CREATE TABLE battles (
    player_id     uuid NOT NULL REFERENCES players (id),
    id            uuid NOT NULL UNIQUE,                -- the token
    stage         text NOT NULL,                       -- the id in the config
    config_hash   bytea NOT NULL REFERENCES config_contents (content_hash),
    seed          bigint NOT NULL,                     -- the same 64 bits, read as a signed number
    team          jsonb NOT NULL CHECK (jsonb_typeof(team) = 'array'), -- BattleUnit[] with all numbers, as the phone got them
    start_hash    bigint NOT NULL,
    start_request uuid NOT NULL,
    started_at    timestamptz NOT NULL DEFAULT clock_timestamp(), -- not now(): that is before the wait for the player's lock
    finish_by     timestamptz NOT NULL,
    replays       integer NOT NULL DEFAULT 0 CHECK (replays >= 0), -- begun, also those that came to no end

    ended_at      timestamptz,
    result        text CHECK (result IN ('won', 'lost', 'differs', 'cannot_check', 'given_up', 'too_late')),
    end_request   uuid,
    ticks         integer CHECK (ticks >= 0),          -- what the server came to, like the next one
    end_hash      bigint,
    phone_log     bytea,                               -- only when it differs, to find out why
    checked_refund boolean NOT NULL DEFAULT false,     -- the cost came back although the server had work with it. Only some a day

    PRIMARY KEY (player_id, id),
    CHECK (finish_by > started_at),
    CHECK ((ended_at IS NULL) = (result IS NULL) AND (ended_at IS NULL) = (end_request IS NULL)),
    CHECK (result NOT IN ('won', 'lost') OR (ticks IS NOT NULL AND end_hash IS NOT NULL)),
    CHECK (phone_log IS NULL OR result = 'differs'),
    CHECK (NOT checked_refund OR (ended_at IS NOT NULL AND result NOT IN ('won', 'lost')))
);
CREATE UNIQUE INDEX battles_one_open ON battles (player_id) WHERE ended_at IS NULL;
CREATE INDEX battles_newest ON battles (player_id, stage, started_at DESC);
-- For the limits of each player. They hold few rows, however many battles there are.
CREATE INDEX battles_logs ON battles (player_id, ended_at) WHERE phone_log IS NOT NULL;
CREATE INDEX battles_checked_refunds ON battles (player_id, ended_at) WHERE checked_refund;
CREATE INDEX battles_without_result ON battles (player_id, started_at) WHERE result NOT IN ('won', 'lost');
CREATE INDEX battles_old ON battles (ended_at) WHERE ended_at IS NOT NULL; -- for BattleCleanup

-- No battle ends twice, and nobody gets another team or seed on the way.
CREATE FUNCTION guard_battle() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.ended_at IS NOT NULL THEN
        RAISE EXCEPTION 'battle % has ended', OLD.id USING ERRCODE = 'restrict_violation';
    END IF;
    IF (NEW.player_id, NEW.id, NEW.stage, NEW.config_hash, NEW.seed, NEW.team, NEW.start_hash, NEW.start_request, NEW.started_at, NEW.finish_by)
        IS DISTINCT FROM (OLD.player_id, OLD.id, OLD.stage, OLD.config_hash, OLD.seed, OLD.team, OLD.start_hash, OLD.start_request, OLD.started_at, OLD.finish_by) THEN
        RAISE EXCEPTION 'the start of battle % is fixed', OLD.id USING ERRCODE = 'restrict_violation';
    END IF;
    IF NEW.replays NOT IN (OLD.replays, OLD.replays + 1) THEN
        RAISE EXCEPTION 'the replays of battle % are counted one by one', OLD.id USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END
$$;
CREATE TRIGGER guard_battle BEFORE UPDATE ON battles FOR EACH ROW EXECUTE FUNCTION guard_battle();
ALTER TABLE battles ENABLE ALWAYS TRIGGER guard_battle;

-- Only BattleCleanup deletes, and only what nobody needs: long over, and not the row whose seed the next battle of the stage gets.
CREATE FUNCTION guard_old_battles() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF EXISTS (SELECT FROM gone WHERE ended_at IS NULL OR ended_at > now() - interval '7 days') THEN
        RAISE EXCEPTION 'a battle that is open or young stays' USING ERRCODE = 'restrict_violation';
    END IF;
    IF EXISTS (SELECT FROM gone g WHERE result NOT IN ('won', 'lost')
        AND NOT EXISTS (SELECT FROM battles b WHERE (b.player_id, b.stage) = (g.player_id, g.stage) AND b.started_at > g.started_at)
        AND NOT EXISTS (SELECT FROM gone b WHERE (b.player_id, b.stage) = (g.player_id, g.stage) AND b.started_at > g.started_at)) THEN
        RAISE EXCEPTION 'the seed of a battle without a result is still needed' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NULL;
END
$$;
CREATE TRIGGER guard_old_battles AFTER DELETE ON battles
    REFERENCING OLD TABLE AS gone FOR EACH STATEMENT EXECUTE FUNCTION guard_old_battles();
ALTER TABLE battles ENABLE ALWAYS TRIGGER guard_old_battles;
CREATE TRIGGER never_all BEFORE TRUNCATE ON battles FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE battles ENABLE ALWAYS TRIGGER never_all;
