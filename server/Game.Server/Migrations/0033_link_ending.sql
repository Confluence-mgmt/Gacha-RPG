-- What a deletion does to the logins at Apple and Google, and what is known of the links on their side. Only Linking/LinkDesk.cs writes the
-- tables of links.

-- First of all, in the order in which a sign-in takes them, and as the next file does, which may run in the same transaction. Else one that
-- runs at this moment and these files wait for each other in a circle.
LOCK TABLE players, logins, account_links IN SHARE ROW EXCLUSIVE MODE;

-- From this moment on no login runs out before the deletion does (ruling R94): what opened the account then opens it until it is gone, or
-- until the deletion is taken back. Asked for a second time it stays the first moment.
ALTER TABLE privacy_deletions ADD COLUMN asked_at timestamptz NOT NULL DEFAULT now();

-- When somebody last signed in with it, by the clock of the provider, and since when the link is over on its side, by our call or by its own
-- word. Null: it lives there, as far as anybody knows. Messages overtake each other, so only what is later than the last sign-in ends it, and
-- only a later sign-in makes it live again. It opens the account here in both cases.
-- With provider_gone the account there is to be deleted, so perhaps nobody can sign in with it again: it stands in the way of no new login.
ALTER TABLE account_links
    ADD COLUMN signed_in_at      timestamptz NOT NULL DEFAULT now(),
    ADD COLUMN provider_ended_at timestamptz,
    ADD COLUMN provider_gone     boolean NOT NULL DEFAULT false,
    ADD CHECK (provider_ended_at IS NOT NULL OR NOT provider_gone);

-- A login is gone from account_links, and nobody has said that the link ended at the provider. So whoever deletes the account later is told
-- to look there. Whose login it was is not known any more.
CREATE TABLE link_left (
    player_id uuid NOT NULL REFERENCES players (id),
    provider  text NOT NULL CHECK (provider IN ('apple', 'google')),
    PRIMARY KEY (player_id, provider)
);
