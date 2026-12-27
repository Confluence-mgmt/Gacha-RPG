-- Which login at Apple or Google opens which account. Only the code in Linking/ writes these tables.

-- The provider and the number by which it calls the user ("sub"), and nothing else: no name, no email, no token, no time.
CREATE TABLE account_links (
    player_id uuid NOT NULL REFERENCES players (id),
    provider  text NOT NULL CHECK (provider IN ('apple', 'google')),
    subject   text COLLATE "C" NOT NULL CHECK (subject ~ '^[!-~]{1,255}$'), -- "a maximum length of 255 case-sensitive ASCII characters" (Google)
    PRIMARY KEY (player_id, provider), -- one account has at most one login of each provider
    UNIQUE (provider, subject)         -- one login leads to one account. Two phones that link at once meet here
);
-- A login is never pulled away from its account (ruling R68). It goes and comes, it does not move.
CREATE TRIGGER never_moves BEFORE UPDATE ON account_links FOR EACH ROW EXECUTE FUNCTION refuse_change();
ALTER TABLE account_links ENABLE ALWAYS TRIGGER never_moves;
CREATE TRIGGER gone_player BEFORE INSERT ON account_links FOR EACH ROW EXECUTE FUNCTION refuse_login_of_gone();
ALTER TABLE account_links ENABLE ALWAYS TRIGGER gone_player;

-- The last way in cannot be taken away. Asked at the commit, because deleting an account takes the logins, then the links, and
-- says last that the account is gone.
CREATE FUNCTION refuse_last_way_in() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF NOT EXISTS (SELECT FROM logins WHERE player_id = OLD.player_id)
        AND NOT EXISTS (SELECT FROM account_links WHERE player_id = OLD.player_id)
        AND NOT EXISTS (SELECT FROM privacy_deletions WHERE player_id = OLD.player_id AND gone_at IS NOT NULL) THEN
        RAISE EXCEPTION 'the last way into an account stays' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NULL;
END
$$;
CREATE CONSTRAINT TRIGGER last_way_in AFTER DELETE ON account_links DEFERRABLE INITIALLY DEFERRED
    FOR EACH ROW EXECUTE FUNCTION refuse_last_way_in();

-- The one-time numbers. They live for minutes. Only a hash is kept: the number itself is with the phone that asked for it.
CREATE TABLE link_numbers (
    number_hash bytea PRIMARY KEY CHECK (octet_length(number_hash) = 32),
    provider    text NOT NULL CHECK (provider IN ('apple', 'google')),
    player_id   uuid REFERENCES players (id),                       -- for whom, or
    device      bytea CHECK (octet_length(device) = 32),            -- for which new phone: a hash of its secret
    ends_at     timestamptz NOT NULL,
    used_by     bytea CHECK (octet_length(used_by) = 32),           -- a hash of the one request that used it
    CHECK ((player_id IS NULL) <> (device IS NULL))
);
CREATE INDEX link_numbers_ends_at ON link_numbers (ends_at);
CREATE INDEX link_numbers_player_id ON link_numbers (player_id);

-- What the other phones of a player have not seen yet. One row for each phone: it goes when it was read, and with the phone.
CREATE TABLE link_news (
    id        bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    player_id uuid NOT NULL REFERENCES players (id),
    login_id  bigint NOT NULL, -- of logins, and not a foreign key: see below
    kind      smallint NOT NULL CHECK (kind > 0),                   -- the number of LinkNewsKind in the contracts
    provider  text NOT NULL CHECK (provider IN ('', 'apple', 'google')),
    at        timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX link_news_login_id ON link_news (login_id, id);
CREATE INDEX link_news_player_id ON link_news (player_id);
-- When an account goes, its logins must go before everything else: that is the sign for other triggers that they may let their rows go
-- (Privacy/README.md). A foreign key to logins would turn that order round.
CREATE FUNCTION forget_link_news() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    DELETE FROM link_news WHERE login_id = OLD.id;
    RETURN NULL;
END
$$;
CREATE TRIGGER forget_link_news AFTER DELETE ON logins FOR EACH ROW EXECUTE FUNCTION forget_link_news();
