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
    started_at    timestamptz NOT NULL DEFAULT now(),
    finish_by     timestamptz NOT NULL,

    ended_at      timestamptz,
    result        text CHECK (result IN ('won', 'lost', 'differs', 'cannot_check', 'given_up', 'too_late')),
    end_request   uuid,
    ticks         integer CHECK (ticks >= 0),          -- what the server came to, like the next one
    end_hash      bigint,
    phone_log     bytea,                               -- only when it differs, to find out why

    PRIMARY KEY (player_id, id),
    CHECK (finish_by > started_at),
    CHECK ((ended_at IS NULL) = (result IS NULL) AND (ended_at IS NULL) = (end_request IS NULL)),
    CHECK (result NOT IN ('won', 'lost') OR (ticks IS NOT NULL AND end_hash IS NOT NULL)),
    CHECK (phone_log IS NULL OR result = 'differs')
);
CREATE UNIQUE INDEX battles_one_open ON battles (player_id) WHERE ended_at IS NULL;
CREATE INDEX battles_newest ON battles (player_id, stage, started_at DESC);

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
    RETURN NEW;
END
$$;
CREATE TRIGGER guard_battle BEFORE UPDATE ON battles FOR EACH ROW EXECUTE FUNCTION guard_battle();
ALTER TABLE battles ENABLE ALWAYS TRIGGER guard_battle;
