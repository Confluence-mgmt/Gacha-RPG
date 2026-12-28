-- For support, which has to tell an owner from a thief before it ends a login for good (ruling R93). LoginDesk/ reads both tables.

-- First of all, in the order in which a sign-in takes them. Else one that runs at this moment and this file wait for each other in a circle.
LOCK TABLE players, logins, account_links IN SHARE ROW EXCLUSIVE MODE;

-- On which days a login was linked, taken off and came back. One row for each day, however often it was: a thief who comes back again
-- and again fills nothing. It stays when the login has run out, or a thief could wait until theirs looks like the first one. No user number.
CREATE TABLE link_days (
    player_id uuid NOT NULL REFERENCES players (id),
    link_id   bigint NOT NULL,                                        -- of account_links, which may be gone by now
    provider  text NOT NULL CHECK (provider IN ('apple', 'google')),
    day       date NOT NULL DEFAULT (now() AT TIME ZONE 'UTC')::date,
    what      smallint NOT NULL CHECK (what BETWEEN 1 AND 5),         -- the numbers of LoginDesk.LinkDay
    times     integer NOT NULL DEFAULT 1 CHECK (times > 0),
    PRIMARY KEY (player_id, link_id, day, what)
);

-- Linking and coming back happen under the lock of the player whose row it is, so nobody waits here. A row that is deleted says nothing:
-- another player may do that once it has run out, and support writes its own line.
CREATE FUNCTION write_link_day() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO link_days AS d (player_id, link_id, provider, what)
    VALUES (NEW.player_id, NEW.id, NEW.provider, CASE WHEN TG_OP = 'INSERT' THEN 1 WHEN NEW.kept_until IS NULL THEN 3 ELSE 2 END)
    ON CONFLICT (player_id, link_id, day, what) DO UPDATE SET times = d.times + 1;
    RETURN NULL;
END
$$;
-- What is there already has a line too, linked or taken off: else, once it has run out, a later login would look like the first one.
INSERT INTO link_days (player_id, link_id, provider, what) SELECT player_id, id, provider, 5 FROM account_links;
CREATE TRIGGER write_link_day AFTER INSERT ON account_links FOR EACH ROW EXECUTE FUNCTION write_link_day();
CREATE TRIGGER write_link_day_of_change AFTER UPDATE ON account_links FOR EACH ROW
    WHEN ((OLD.kept_until IS NULL) <> (NEW.kept_until IS NULL)) EXECUTE FUNCTION write_link_day();

-- Which phones came in by which login. All of them, not only the last: else a phone could sign in with another login to hide it.
CREATE TABLE link_phones (
    login_id  bigint NOT NULL, -- of logins. No foreign key, see 0025_links.sql
    link_id   bigint NOT NULL, -- of account_links, which may be gone by now
    player_id uuid NOT NULL REFERENCES players (id),
    PRIMARY KEY (login_id, link_id)
);
CREATE INDEX link_phones_player_id ON link_phones (player_id);
CREATE FUNCTION forget_link_phones() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    DELETE FROM link_phones WHERE login_id = OLD.id;
    RETURN NULL;
END
$$;
CREATE TRIGGER forget_link_phones AFTER DELETE ON logins FOR EACH ROW EXECUTE FUNCTION forget_link_phones();
