-- Which rules of the fight (SimInfo.Version) the server had that began it (T-074). A server with others judges it with care: Battles/README.md, "An app that is too old".

-- 1 is what every server from before this file had, and a server that does not know the column yet goes on writing that while the servers are being replaced.
ALTER TABLE battles ADD COLUMN sim_version integer NOT NULL DEFAULT 1;
ALTER TABLE arena_fights ADD COLUMN sim_version integer NOT NULL DEFAULT 1; -- its guard looks at every column

-- As in 0009, and one column more is fixed at the start.
CREATE OR REPLACE FUNCTION guard_battle() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.ended_at IS NOT NULL THEN
        RAISE EXCEPTION 'battle % has ended', OLD.id USING ERRCODE = 'restrict_violation';
    END IF;
    IF (NEW.player_id, NEW.id, NEW.stage, NEW.config_hash, NEW.seed, NEW.seed_since, NEW.paid, NEW.team, NEW.start_hash, NEW.start_request, NEW.started_at, NEW.finish_by, NEW.sim_version)
        IS DISTINCT FROM (OLD.player_id, OLD.id, OLD.stage, OLD.config_hash, OLD.seed, OLD.seed_since, OLD.paid, OLD.team, OLD.start_hash, OLD.start_request, OLD.started_at, OLD.finish_by, OLD.sim_version) THEN
        RAISE EXCEPTION 'the start of battle % is fixed', OLD.id USING ERRCODE = 'restrict_violation';
    END IF;
    IF NEW.replays NOT IN (OLD.replays, OLD.replays + 1) THEN
        RAISE EXCEPTION 'the replays of battle % are counted one by one', OLD.id USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END
$$;
