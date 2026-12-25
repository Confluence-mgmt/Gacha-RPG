-- What was done on the admin page, and the gifts sent from there. Only Admin/AdminJob.cs writes these tables.

-- A gift is sent by a job, so it is written down first. One row for each form that was sent.
CREATE TABLE admin_gifts (
    id         uuid PRIMARY KEY,                       -- comes with the form, so the same form counts once
    player_id  uuid REFERENCES players (id),           -- null: everybody whose account was made before "until"
    until      timestamptz NOT NULL,                   -- a little before the order, so that no account can still appear with an older time
    players    bigint NOT NULL CHECK (players >= 1),   -- how many were shown before it was sent
    contents   jsonb NOT NULL,
    note       text NOT NULL DEFAULT '',               -- why, for the founder. The players never see it
    made_at    timestamptz NOT NULL DEFAULT now(),
    ordered_at timestamptz,                            -- null: waits for the second yes
    ended_at   timestamptz,
    given      bigint,                                 -- how many got it, once it has ended
    CHECK (ended_at IS NULL OR ordered_at IS NOT NULL),
    CHECK ((ended_at IS NULL) = (given IS NULL))
);
CREATE INDEX admin_gifts_running ON admin_gifts (ordered_at) WHERE ordered_at IS NOT NULL AND ended_at IS NULL;
CREATE INDEX admin_gifts_newest ON admin_gifts (made_at);

-- Who got it. Written in the change that sends the mail, and the key is what makes "once each" true for ever: a request id
-- is forgotten after some days, this is not.
CREATE TABLE admin_gift_players (
    gift_id    uuid NOT NULL REFERENCES admin_gifts (id),
    player_id  uuid NOT NULL REFERENCES players (id),
    given_at   timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (gift_id, player_id)
);

-- Every action on the admin page, also a refused one. Nothing that anybody typed is in here, because no row can ever go.
CREATE TABLE admin_log (
    id         bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    at         timestamptz NOT NULL DEFAULT now(),
    session_id uuid,                                   -- the login it was done with. Null: nobody was logged in, or the server did it
    address    text NOT NULL DEFAULT '',               -- where the call came from
    action     text NOT NULL CHECK (action ~ '^[a-z]+\.[a-z_]+$'),
    done       boolean NOT NULL,                       -- false: refused
    why        text NOT NULL DEFAULT '' CHECK (why ~ '^[a-z_]*$'),
    player_id  uuid REFERENCES players (id),
    gift_id    uuid REFERENCES admin_gifts (id),
    CHECK (done OR why <> '')
);

CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON admin_log
    FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE admin_log ENABLE ALWAYS TRIGGER append_only;
CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON admin_gift_players
    FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();
ALTER TABLE admin_gift_players ENABLE ALWAYS TRIGGER append_only;
