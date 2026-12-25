-- Never edit a migration that is on main. Add the next number instead.

CREATE TABLE players (
    id         uuid PRIMARY KEY,
    rank       integer NOT NULL DEFAULT 1 CHECK (rank >= 1),
    created_at timestamptz NOT NULL DEFAULT now()
);

-- One row for each way into an account. Today that is a device secret. Only hashes are kept, never the secret or the token.
CREATE TABLE logins (
    id                 bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    player_id          uuid NOT NULL REFERENCES players (id) ON DELETE CASCADE,
    secret_hash        bytea NOT NULL UNIQUE CHECK (octet_length(secret_hash) = 32),
    session_hash       bytea UNIQUE CHECK (octet_length(session_hash) = 32),
    session_expires_at timestamptz,
    created_at         timestamptz NOT NULL DEFAULT now(),
    CHECK ((session_hash IS NULL) = (session_expires_at IS NULL))
);
CREATE INDEX logins_player_id ON logins (player_id);

-- Each changing request and its first answer. The key starts with the player, so two players may use the same id.
CREATE TABLE requests (
    player_id   uuid NOT NULL REFERENCES players (id) ON DELETE CASCADE,
    request_id  uuid NOT NULL,
    call        text NOT NULL,
    fingerprint bytea NOT NULL CHECK (octet_length(fingerprint) = 32),
    answer      bytea NOT NULL,
    created_at  timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (player_id, request_id)
);
CREATE INDEX requests_created_at ON requests (created_at);

CREATE TABLE config_versions (
    version      integer PRIMARY KEY CHECK (version >= 1),
    content_hash bytea NOT NULL CHECK (octet_length(content_hash) = 32),
    published_at timestamptz NOT NULL DEFAULT now()
);
