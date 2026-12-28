-- What Auto does with a unit (spec 6.9). Only the code in AutoSettings/ writes it. No row: as a new unit has it.
-- The numbers are those of Game.Sim (AutoMode by AutoSlot, AutoArts, AutoCondition, ActionSlot), which never change their meaning.
CREATE TABLE auto_settings (
    player_id  uuid NOT NULL,
    unit_id    bigint NOT NULL,
    modes      smallint[] NOT NULL CHECK (cardinality(modes) <= 5),
    arts       smallint,
    rules      jsonb NOT NULL CHECK (jsonb_typeof(rules) = 'array'), -- [{"condition", "value", "action"}], the first one is the strongest
    PRIMARY KEY (player_id, unit_id),
    -- They mean nothing without their unit, and they must never keep one from being used up.
    FOREIGN KEY (player_id, unit_id) REFERENCES units (player_id, id) ON DELETE CASCADE
);
