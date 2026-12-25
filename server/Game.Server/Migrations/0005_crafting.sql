-- How often a player used a recipe, so that a second tap can be told from the first. Only the code in Equipment/ writes it.
-- What came out is in box_history, what it cost in the ledger. The items themselves belong to the box.
CREATE TABLE crafting (
    player_id  uuid NOT NULL REFERENCES players (id),
    recipe     text NOT NULL CHECK (recipe <> ''),
    times      bigint NOT NULL CHECK (times >= 1),
    PRIMARY KEY (player_id, recipe)
);
