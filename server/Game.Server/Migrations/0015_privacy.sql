-- Age band, countries, the monthly limit, deleting an account and its export. Only the code in Privacy/ writes these tables.

-- No row: nothing was ever said, which counts as a child. There is no date here, no age and no time of the answer.
CREATE TABLE privacy_players (
    player_id         uuid PRIMARY KEY REFERENCES players (id),
    band              smallint CHECK (band BETWEEN 0 AND 3),              -- the number of Privacy.AgeBand. Null: no answer
    correction        integer NOT NULL DEFAULT 0 CHECK (correction >= 0), -- how often support has put it right
    country_looked_at timestamptz,
    country_known     boolean NOT NULL DEFAULT false,                     -- at the last look every sign was a country
    limit_cents       bigint CHECK (limit_cents >= 0),                    -- a month. Null: none
    raise_to          bigint CHECK (raise_to >= 0),                       -- with raise_from. Null: to no limit
    raise_from        timestamptz,
    CHECK (band IS NOT NULL OR correction = 0),
    CHECK (country_looked_at IS NOT NULL OR NOT country_known),
    CHECK (raise_from IS NOT NULL OR raise_to IS NULL),
    CHECK (raise_from IS NULL OR limit_cents IS NOT NULL),
    CHECK (raise_to IS NULL OR raise_to > limit_cents)
);

-- Where a player was in the last days, nothing finer than the country.
CREATE TABLE privacy_countries (
    player_id uuid NOT NULL REFERENCES players (id),
    country   text NOT NULL CHECK (country ~ '^[A-Z]{2}$'),
    last      timestamptz NOT NULL,
    PRIMARY KEY (player_id, country)
);
CREATE INDEX privacy_countries_last ON privacy_countries (last);

-- What the monthly limit counts. It is not the book of what was bought: that comes with the shop for money.
CREATE TABLE privacy_purchases (
    player_id uuid NOT NULL REFERENCES players (id),
    id        text NOT NULL CHECK (id <> ''),
    cents     bigint NOT NULL CHECK (cents >= 1),
    month     date NOT NULL CHECK (extract(day FROM month) = 1),
    step      smallint NOT NULL CHECK (step BETWEEN 0 AND 3),             -- the number of Privacy.PurchaseStep
    PRIMARY KEY (player_id, id)
);

-- The last export. It goes when the next one may be made.
CREATE TABLE privacy_exports (
    player_id uuid PRIMARY KEY REFERENCES players (id),
    id        uuid NOT NULL UNIQUE,
    made_at   timestamptz NOT NULL,
    content   bytea NOT NULL
);
CREATE INDEX privacy_exports_made_at ON privacy_exports (made_at);
ALTER TABLE privacy_exports ALTER COLUMN content SET STORAGE EXTERNAL; -- a part of it can then be read without the rest

-- No row: nobody asked, or it was taken back. A row with gone_at stays for ever and says nothing about who it was.
CREATE TABLE privacy_deletions (
    player_id uuid PRIMARY KEY REFERENCES players (id),
    ends_at   timestamptz NOT NULL,
    latest_at timestamptz NOT NULL,
    is_final  boolean NOT NULL,
    gone_at   timestamptz,
    gone_in   xid8,                                                       -- the transaction that removed everything
    CHECK (latest_at >= ends_at),
    CHECK ((gone_at IS NULL) = (gone_in IS NULL)),
    CHECK (gone_at IS NULL OR is_final)
);
-- That an account is gone is as fixed as the ledger, and as well guarded (0002_wallet.sql).
CREATE TRIGGER gone_stays BEFORE UPDATE OR DELETE ON privacy_deletions
    FOR EACH ROW WHEN (OLD.gone_at IS NOT NULL) EXECUTE FUNCTION refuse_change();
ALTER TABLE privacy_deletions ENABLE ALWAYS TRIGGER gone_stays;
CREATE TRIGGER never_all BEFORE TRUNCATE ON privacy_deletions FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE privacy_deletions ENABLE ALWAYS TRIGGER never_all;
CREATE INDEX privacy_deletions_due ON privacy_deletions (ends_at, player_id) WHERE gone_at IS NULL;

-- So that nobody becomes older by deleting the account and starting again on the same device. It names no player: the key is
-- a hash of the hash of a random secret that only the phone has.
CREATE TABLE privacy_devices (
    device     bytea PRIMARY KEY CHECK (octet_length(device) = 32),
    band       smallint NOT NULL CHECK (band BETWEEN 0 AND 3),
    correction integer NOT NULL CHECK (correction >= 0),
    kept_month date NOT NULL CHECK (extract(day FROM kept_month) = 1), -- the first month after the deletion. The moment itself is
                                                          -- in privacy_deletions, and would lead from a new account to the old one
    is_new     boolean NOT NULL DEFAULT true              -- until the job has written the row anew, outside that transaction
);
CREATE INDEX privacy_devices_kept_month ON privacy_devices (kept_month);

-- Every change ends with a row in "requests". So a call or a job that was already on its way when the account went, or a live
-- connection that is still open, cannot write anything for it: the whole change is undone.
CREATE FUNCTION refuse_gone_player() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE
    went xid8;
BEGIN
    SELECT gone_in INTO went FROM privacy_deletions WHERE player_id = NEW.player_id AND gone_at IS NOT NULL;
    IF NOT FOUND THEN
        RETURN NEW;
    END IF;
    IF went = pg_current_xact_id() THEN
        RETURN NULL; -- the change that removed everything. Its answer is not kept: nobody could ask for it again
    END IF;
    -- The app gets "try_again", and then "not_logged_in", because the login is gone too.
    RAISE EXCEPTION 'this account was deleted' USING ERRCODE = 'lock_not_available';
END
$$;
CREATE TRIGGER gone_player BEFORE INSERT ON requests FOR EACH ROW EXECUTE FUNCTION refuse_gone_player();
ALTER TABLE requests ENABLE ALWAYS TRIGGER gone_player;

-- And no way in. "No login" is the sign for the guards of other tables that an account is gone.
CREATE FUNCTION refuse_login_of_gone() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF EXISTS (SELECT FROM privacy_deletions WHERE player_id = NEW.player_id AND gone_at IS NOT NULL) THEN
        RAISE EXCEPTION 'this account was deleted' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END
$$;
CREATE TRIGGER gone_player BEFORE INSERT OR UPDATE OF player_id ON logins FOR EACH ROW EXECUTE FUNCTION refuse_login_of_gone();
ALTER TABLE logins ENABLE ALWAYS TRIGGER gone_player;

-- The guard of 0009_battles.sql, which keeps open and young battles, lets them go with the account. The sign is that no login
-- is left, as in 0010_friends.sql: a living account always has one, and AccountEraser removes them first.
CREATE OR REPLACE FUNCTION guard_old_battles() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF EXISTS (
        SELECT FROM gone WHERE (ended_at IS NULL OR ended_at > now() - interval '7 days') AND EXISTS (SELECT FROM logins WHERE logins.player_id = gone.player_id)
    ) THEN
        RAISE EXCEPTION 'a battle that is open or young stays' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NULL;
END
$$;
