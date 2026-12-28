-- Names of players that others reported (T-174). Written by NameReports in PlayerNames/, and nowhere else.
CREATE TABLE name_reports (
    id          uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    number      bigint GENERATED ALWAYS AS IDENTITY, -- the page of a player goes through them by it
    by_id       uuid NOT NULL REFERENCES players (id),
    about_id    uuid NOT NULL REFERENCES players (id),
    mark        uuid NOT NULL,                       -- player_names.mark of then: another name has another one
    name        text NOT NULL CHECK (octet_length(name) BETWEEN 1 AND 200), -- as it was. The player may have another one a minute later
    place       smallint NOT NULL CHECK (place > 0), -- NamePlace
    reported_at timestamptz NOT NULL,
    done_at     timestamptz,                         -- null: open
    result      text CHECK (result IN ('taken', 'fine')),
    UNIQUE (by_id, about_id, mark),
    CHECK (by_id <> about_id),
    CHECK ((done_at IS NULL) = (result IS NULL))
);
CREATE INDEX name_reports_open ON name_reports (about_id, mark) WHERE done_at IS NULL;
CREATE INDEX name_reports_about ON name_reports (about_id, number);
CREATE INDEX name_reports_by ON name_reports (by_id, number);
CREATE INDEX name_reports_done ON name_reports (done_at) WHERE done_at IS NOT NULL;
