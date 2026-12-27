-- The names that players give themselves. Only the code in PlayerNames/ writes here. No row: never chosen one.
-- Two players can have the same name. What it was before is kept nowhere.
CREATE TABLE player_names (
    player_id  uuid PRIMARY KEY REFERENCES players (id),
    name       text CHECK (octet_length(name) BETWEEN 1 AND 200),      -- as it is shown. Null: support took it away
    key        text CHECK (octet_length(key) BETWEEN 1 AND 400),       -- the same for names that look alike (NameFilter). For the search of support
    mark       uuid NOT NULL DEFAULT gen_random_uuid(),                -- a new one with each name, so support takes away only what was on the page
    chosen_at  timestamptz NOT NULL,                                   -- this name
    changed_at timestamptz,                                            -- the last time that one name was put in the place of another. Null: never
    CHECK ((name IS NULL) = (key IS NULL))
);
CREATE INDEX player_names_key ON player_names (key) WHERE key IS NOT NULL;
