-- Pulls that are bought directly with money. Only the code in DirectPulls/ writes this table.

-- One row for each start of such a purchase: what the player was shown, and later what was rolled for it. A row without a result was not paid,
-- or gave its price in crystals: purchase_payments.crystals says so.
CREATE TABLE direct_pulls (
    start_id       uuid PRIMARY KEY REFERENCES purchase_starts (id),  -- so one start is never rolled twice
    player_id      uuid NOT NULL REFERENCES players (id),
    banner         text NOT NULL CHECK (banner <> ''),                -- the id in banners.json
    banner_version text NOT NULL CHECK (banner_version <> ''),        -- of the page that was seen
    odds           text NOT NULL CHECK (odds <> ''),                  -- a check sum of its chances alone
    seen_pulls     integer NOT NULL CHECK (seen_pulls >= 0),          -- the player's pulls on that counter
    pulls          integer NOT NULL CHECK (pulls > 0),                -- so many were bought, whatever the offer sells by now
    worth          bigint NOT NULL CHECK (worth > 0),                 -- the price of the same pull in crystals then: what a refund takes
    request_id     uuid,                                              -- the pulls are in the table pulls under it
    result         bytea,                                             -- PullReply as the app gets it, until it is seen and after
    rolled_at      timestamptz,
    seen_at        timestamptz,
    CHECK ((rolled_at IS NULL) = (request_id IS NULL) AND (rolled_at IS NULL) = (result IS NULL)),
    CHECK (seen_at IS NULL OR rolled_at IS NOT NULL)
);
CREATE INDEX direct_pulls_player_id ON direct_pulls (player_id);
CREATE INDEX direct_pulls_waiting ON direct_pulls (player_id, rolled_at) WHERE rolled_at IS NOT NULL AND seen_at IS NULL;
-- What was shown never changes, a result comes once, and so does the note that it was seen.
CREATE TRIGGER only_forward BEFORE UPDATE ON direct_pulls FOR EACH ROW
    WHEN ((OLD.start_id, OLD.player_id, OLD.banner, OLD.banner_version, OLD.odds, OLD.seen_pulls, OLD.pulls, OLD.worth)
            IS DISTINCT FROM (NEW.start_id, NEW.player_id, NEW.banner, NEW.banner_version, NEW.odds, NEW.seen_pulls, NEW.pulls, NEW.worth)
        OR (OLD.rolled_at IS NOT NULL AND (OLD.request_id, OLD.result, OLD.rolled_at) IS DISTINCT FROM (NEW.request_id, NEW.result, NEW.rolled_at))
        OR OLD.seen_at IS NOT NULL)
    EXECUTE FUNCTION refuse_change();
ALTER TABLE direct_pulls ENABLE ALWAYS TRIGGER only_forward;
CREATE TRIGGER never_gone BEFORE DELETE OR TRUNCATE ON direct_pulls FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE direct_pulls ENABLE ALWAYS TRIGGER never_gone;
