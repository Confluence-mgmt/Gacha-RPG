-- A login that was taken off an account still opens it for some days (ruling R81): somebody with the open phone may have done it.

-- It stays the same row, so that the one index on the login goes on deciding between two accounts, also for a login that is only kept.
-- The order in which logins came and were taken off, of all accounts together. No time: nobody needs to know when a login was linked.
CREATE SEQUENCE link_order;
ALTER TABLE account_links
    ADD COLUMN linked_no  bigint NOT NULL DEFAULT nextval('link_order'),
    ADD COLUMN off_no     bigint,      -- its place in the same order, when it was taken off. Null: it is linked
    ADD COLUMN kept_until timestamptz, -- after that it opens nothing, and any account can have the login
    ADD CHECK ((off_no IS NULL) = (kept_until IS NULL)),
    ADD CHECK (off_no > linked_no),
    DROP CONSTRAINT account_links_pkey,
    DROP CONSTRAINT account_links_provider_subject_key,
    ADD PRIMARY KEY (provider, subject); -- one login leads to one account
ALTER SEQUENCE link_order OWNED BY account_links.linked_no;
-- One account still has at most one login of each provider, but for those that are only kept.
CREATE UNIQUE INDEX account_links_one_each ON account_links (player_id, provider) WHERE kept_until IS NULL;
CREATE INDEX account_links_player_id ON account_links (player_id);
CREATE INDEX account_links_kept_until ON account_links (kept_until) WHERE kept_until IS NOT NULL;

-- Taking off and coming back change the row. The login and its account still cannot be changed.
DROP TRIGGER never_moves ON account_links;
CREATE TRIGGER never_moves BEFORE UPDATE ON account_links FOR EACH ROW
    WHEN ((OLD.player_id, OLD.provider, OLD.subject, OLD.linked_no) IS DISTINCT FROM (NEW.player_id, NEW.provider, NEW.subject, NEW.linked_no))
    EXECUTE FUNCTION refuse_change();
ALTER TABLE account_links ENABLE ALWAYS TRIGGER never_moves;

-- One that is only kept runs out, so it does not count as the last way in.
CREATE OR REPLACE FUNCTION refuse_last_way_in() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF NOT EXISTS (SELECT FROM logins WHERE player_id = OLD.player_id)
        AND NOT EXISTS (SELECT FROM account_links WHERE player_id = OLD.player_id AND kept_until IS NULL)
        AND NOT EXISTS (SELECT FROM privacy_deletions WHERE player_id = OLD.player_id AND gone_at IS NOT NULL) THEN
        RAISE EXCEPTION 'the last way into an account stays' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NULL;
END
$$;
DROP TRIGGER last_way_in ON account_links;
CREATE CONSTRAINT TRIGGER last_way_in AFTER DELETE OR UPDATE ON account_links DEFERRABLE INITIALLY DEFERRED
    FOR EACH ROW WHEN (OLD.kept_until IS NULL) EXECUTE FUNCTION refuse_last_way_in();
