-- The two accounts that a phone was shown, for some minutes. Only the code in AccountChoice/ writes it.
CREATE TABLE account_choices (
    login_id   bigint PRIMARY KEY, -- the phone, of logins. One choice for each: a new look takes the place of the old one. No foreign key, see 0025_links.sql
    id         uuid NOT NULL UNIQUE,
    player_id  uuid NOT NULL REFERENCES players (id),
    other_id   uuid NOT NULL REFERENCES players (id),
    login_hash bytea NOT NULL CHECK (octet_length(login_hash) = 32), -- of the login that was proven, with the id in it
    younger_to smallint CHECK (younger_to BETWEEN 0 AND 3), -- the number of Privacy.AgeBand: what the player was told that the other account becomes. Null: nothing
    ends_at    timestamptz NOT NULL,
    CHECK (player_id <> other_id)
);
CREATE INDEX account_choices_ends_at ON account_choices (ends_at);
CREATE INDEX account_choices_player_id ON account_choices (player_id);
CREATE INDEX account_choices_other_id ON account_choices (other_id);

CREATE FUNCTION forget_account_choice() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    DELETE FROM account_choices WHERE login_id = OLD.id;
    RETURN NULL;
END
$$;
CREATE TRIGGER forget_account_choice AFTER DELETE ON logins FOR EACH ROW EXECUTE FUNCTION forget_account_choice();
