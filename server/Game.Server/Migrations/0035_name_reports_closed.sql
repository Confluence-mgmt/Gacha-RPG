-- A third way to close a report (T-175): the player had another name by then, so nobody said that the old one was fine.
ALTER TABLE name_reports
    DROP CONSTRAINT name_reports_result_check,
    ADD CONSTRAINT name_reports_result_check CHECK (result IN ('taken', 'fine', 'changed'));

-- What support found fine last, to look at it once more.
CREATE INDEX name_reports_fine ON name_reports (done_at DESC) WHERE result = 'fine';
