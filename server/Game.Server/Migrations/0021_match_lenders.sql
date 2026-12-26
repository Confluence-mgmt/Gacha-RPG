-- The unit with which each player last began a raid, for strangers who are too few: Matching/README.md. A copy, so nothing that the
-- player does with the real unit reaches it. Only the code in Matching/ writes it. No row: nothing to lend, as for every child.
CREATE TABLE match_lenders (
    player_id   uuid PRIMARY KEY REFERENCES players (id),
    unit        jsonb NOT NULL, -- a BattleUnit without its id in the box and without its Luck
    power       integer NOT NULL CHECK (power > 0),
    config_hash bytea NOT NULL CHECK (octet_length(config_hash) = 32), -- the numbers in it are those of this config
    saved_at    timestamptz NOT NULL
);

CREATE INDEX match_lenders_newest ON match_lenders (config_hash, saved_at DESC) INCLUDE (power);
