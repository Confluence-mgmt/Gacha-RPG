-- Heroes who are away, and the chest that waits for the player afterwards (T-232). Only the code in Expedition/ writes it. Opening the chest deletes the row
-- in the same change that gives, so what is not here any more cannot be given again.
CREATE TABLE expeditions (
    player_id  uuid NOT NULL REFERENCES players (id),
    place      text NOT NULL,                                                  -- an id of expedition.json
    left_at    timestamptz NOT NULL,                                           -- both by the clock of the server
    back_at    timestamptz NOT NULL CHECK (back_at > left_at),
    unit_ids   bigint[] NOT NULL CHECK (cardinality(unit_ids) > 0),            -- of the box. No key to it: they stay usable, and may be used up meanwhile
    units      text[] NOT NULL CHECK (cardinality(units) = cardinality(unit_ids)), -- who they are, for the page, also when they are gone by then
    chest      jsonb NOT NULL CHECK (jsonb_typeof(chest) = 'array'),           -- what was promised when they left, as in a mail
    PRIMARY KEY (player_id, place)
);
