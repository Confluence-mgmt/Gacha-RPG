-- What a deletion does to the logins at Apple and Google, and what is known of the links on their side. Only Linking/LinkDesk.cs writes the
-- tables of links.

-- From this moment on no login runs out before the deletion does (ruling R94): what opened the account then opens it until it is gone, or
-- until the deletion is taken back. Asked for a second time it stays the first moment.
ALTER TABLE privacy_deletions ADD COLUMN asked_at timestamptz NOT NULL DEFAULT now();

-- The provider has ended it on its side, by our call or by its own word. It still opens the account here. A new sign-in makes it live again.
-- With provider_gone the account there is to be deleted, so perhaps nobody can sign in with it again: it stands in the way of no new login.
ALTER TABLE account_links
    ADD COLUMN provider_ended boolean NOT NULL DEFAULT false,
    ADD COLUMN provider_gone  boolean NOT NULL DEFAULT false,
    ADD CHECK (provider_ended OR NOT provider_gone);

-- A login is gone from account_links, and nobody has said that the link ended at the provider. So whoever deletes the account later is told
-- to look there. Whose login it was is not known any more.
CREATE TABLE link_left (
    player_id uuid NOT NULL REFERENCES players (id),
    provider  text NOT NULL CHECK (provider IN ('apple', 'google')),
    PRIMARY KEY (player_id, provider)
);
