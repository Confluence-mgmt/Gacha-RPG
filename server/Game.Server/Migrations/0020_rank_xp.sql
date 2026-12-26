-- The XP of each player since the rank in players.rank began. Only the code in Ranks/ writes it.
-- No row: 0. So everybody who was here before begins at the rank they have, with none.
CREATE TABLE rank_xp (
    player_id uuid PRIMARY KEY REFERENCES players (id),
    xp        bigint NOT NULL CHECK (xp >= 0)
);
