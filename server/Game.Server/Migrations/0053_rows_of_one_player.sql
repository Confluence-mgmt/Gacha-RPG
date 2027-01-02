-- The export and the deletion of an account look for the rows of one player in every table (Privacy/PlayerTables.cs). These had no index for that, so each time the rows
-- of everybody were read. drop_fights only grows, by every fight that is won.
CREATE INDEX drop_fights_players ON drop_fights USING gin (players);
CREATE INDEX room_fights_players ON room_fights USING gin (players);
CREATE INDEX room_fights_payer ON room_fights (payer_id);
CREATE INDEX guild_invites_by ON guild_invites (by_id);
CREATE INDEX admin_gifts_player ON admin_gifts (player_id) WHERE player_id IS NOT NULL;
CREATE INDEX admin_log_player ON admin_log (player_id) WHERE player_id IS NOT NULL;
