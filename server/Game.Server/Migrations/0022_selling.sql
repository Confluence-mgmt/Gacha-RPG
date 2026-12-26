-- Which copies a player lets the game sell when they drop. Only the code in Selling/ writes it. No row: none.
-- What was sold is in wallet_ledger, and for a sale by hand also in box_history.
CREATE TABLE selling_choices (
    player_id   uuid PRIMARY KEY REFERENCES players (id),
    three_stars boolean NOT NULL,
    four_stars  boolean NOT NULL
);
