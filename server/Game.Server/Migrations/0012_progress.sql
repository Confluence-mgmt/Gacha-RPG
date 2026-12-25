-- The first session, the story and what is unlocked. Only the code in Progress/ writes these tables. What it means: ProgressState there.
-- Nothing that was won, paid, opened, chosen or kept is ever taken back. The triggers hold that, whoever writes.

-- No row: a new player at the first step.
CREATE TABLE progress (
    player_id  uuid PRIMARY KEY REFERENCES players (id),
    step       text NOT NULL,                       -- the name of Progress.FirstStep
    starter    text CHECK (starter <> ''),
    draws      integer NOT NULL CHECK (draws >= 0), -- used up
    rolls      integer NOT NULL,                    -- with those that replaced a lost draw and used up none
    drawn      jsonb NOT NULL CHECK (jsonb_typeof(drawn) = 'array'), -- DrawnUnit[] of the last draw. Older ones are nowhere
    drawn_with integer NOT NULL CHECK (drawn_with >= 0), -- config_versions.version of the server that made the last draw
    kept       boolean NOT NULL,
    leveled_up boolean NOT NULL,
    equipped   boolean NOT NULL,
    CHECK ((starter IS NULL) = (step IN ('AgeQuestion', 'OpeningFight', 'StoryScene', 'Starter'))),
    CHECK (kept = (step NOT IN ('AgeQuestion', 'OpeningFight', 'StoryScene', 'Starter', 'FreeSummon'))),
    CHECK (rolls >= draws AND (rolls = 0) = (draws = 0)),
    CHECK ((draws = 0) = (jsonb_array_length(drawn) = 0)),
    CHECK (draws > 0 OR NOT kept),
    CHECK (draws = 0 OR starter IS NOT NULL)
);

CREATE FUNCTION guard_progress() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.starter IS NOT NULL AND NEW.starter IS DISTINCT FROM OLD.starter THEN
        RAISE EXCEPTION 'the starter of % is chosen for ever', OLD.player_id USING ERRCODE = 'restrict_violation';
    END IF;
    IF OLD.kept AND (NEW.kept, NEW.rolls) IS DISTINCT FROM (OLD.kept, OLD.rolls) THEN
        RAISE EXCEPTION 'the free summon of % is over', OLD.player_id USING ERRCODE = 'restrict_violation';
    END IF;
    -- Without a new roll nothing of the draw changes. A roll uses up a draw, or replaces one that a newer config has lost.
    IF (NEW.rolls = OLD.rolls AND (NEW.draws, NEW.drawn, NEW.drawn_with) IS DISTINCT FROM (OLD.draws, OLD.drawn, OLD.drawn_with))
        OR (NEW.rolls <> OLD.rolls AND (NEW.kept OR NEW.rolls <> OLD.rolls + 1 OR NEW.drawn_with < OLD.drawn_with
            OR NEW.draws NOT IN (OLD.draws, OLD.draws + 1) OR (NEW.draws = OLD.draws AND NEW.drawn_with = OLD.drawn_with))) THEN
        RAISE EXCEPTION 'the draws of % are counted one by one, and only a saved one is kept', OLD.player_id USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END
$$;
CREATE TRIGGER guard_progress BEFORE UPDATE ON progress FOR EACH ROW EXECUTE FUNCTION guard_progress();
ALTER TABLE progress ENABLE ALWAYS TRIGGER guard_progress;

-- Each stage of the story that was open once. Also one that has left the config.
CREATE TABLE progress_stages (
    player_id uuid NOT NULL REFERENCES players (id),
    stage     text NOT NULL CHECK (stage <> ''),    -- the id in the config
    opened_at timestamptz NOT NULL DEFAULT now(),
    won_at    timestamptz,                          -- the first win
    PRIMARY KEY (player_id, stage)
);

CREATE FUNCTION guard_progress_stage() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF (NEW.player_id, NEW.stage, NEW.opened_at) IS DISTINCT FROM (OLD.player_id, OLD.stage, OLD.opened_at)
        OR (OLD.won_at IS NOT NULL AND NEW.won_at IS DISTINCT FROM OLD.won_at) THEN
        RAISE EXCEPTION 'stage % of % was won or opened before', OLD.stage, OLD.player_id USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END
$$;
CREATE TRIGGER guard_progress_stage BEFORE UPDATE ON progress_stages FOR EACH ROW EXECUTE FUNCTION guard_progress_stage();
ALTER TABLE progress_stages ENABLE ALWAYS TRIGGER guard_progress_stage;

-- Bonus goals that were paid. The key is what keeps one from being paid twice.
CREATE TABLE progress_goals (
    player_id uuid NOT NULL REFERENCES players (id),
    stage     text NOT NULL CHECK (stage <> ''),
    goal      text NOT NULL CHECK (goal <> ''),     -- the id within its stage
    paid_at   timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (player_id, stage, goal)
);
CREATE TRIGGER never_changed BEFORE UPDATE ON progress_goals FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE progress_goals ENABLE ALWAYS TRIGGER never_changed;

CREATE TABLE progress_features (
    player_id uuid NOT NULL REFERENCES players (id),
    feature   text NOT NULL CHECK (feature <> ''),  -- the name of Progress.Feature
    opened_at timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (player_id, feature)
);
CREATE TRIGGER never_changed BEFORE UPDATE ON progress_features FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE progress_features ENABLE ALWAYS TRIGGER never_changed;

-- Chapters that were won once, together with all before them. A stage that comes into one later does not take it back.
CREATE TABLE progress_chapters (
    player_id uuid NOT NULL REFERENCES players (id),
    chapter   integer NOT NULL CHECK (chapter >= 1),
    won_at    timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (player_id, chapter)
);
CREATE TRIGGER never_changed BEFORE UPDATE ON progress_chapters FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE progress_chapters ENABLE ALWAYS TRIGGER never_changed;
