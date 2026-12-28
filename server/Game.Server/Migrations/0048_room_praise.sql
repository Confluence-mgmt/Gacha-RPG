-- What each player did best in a fight of a room (spec 13.2), written once, with the end of the fight. The rules are in Rooms/Praises.cs,
-- the numbers come from the sim of the room (Rooms/RaidFight.cs). Null: from before this, still running, left on purpose, or cancelled.
ALTER TABLE room_fighters
    ADD COLUMN praise text,                                       -- a name of RoomPraiseKind
    ADD COLUMN praise_amount bigint CHECK (praise_amount >= 0),
    ADD CONSTRAINT room_fighters_praise_is_whole CHECK ((praise IS NULL) = (praise_amount IS NULL)),
    ADD CONSTRAINT room_fighters_praise_at_the_end CHECK (praise IS NULL OR state <> 'fighting');

-- A trigger of its own, so that guard_room_fighter() stays with those who change it.
CREATE FUNCTION guard_room_praise() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.state <> 'fighting' AND (NEW.praise, NEW.praise_amount) IS DISTINCT FROM (OLD.praise, OLD.praise_amount) THEN
        RAISE EXCEPTION 'the praise of player % in room fight % is given once', OLD.player_id, OLD.fight_id USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END
$$;
CREATE TRIGGER guard_room_praise BEFORE UPDATE ON room_fighters FOR EACH ROW EXECUTE FUNCTION guard_room_praise();
ALTER TABLE room_fighters ENABLE ALWAYS TRIGGER guard_room_praise;
