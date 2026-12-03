-- SHIP-2421: a meeting's source is a known provider (plaud or other), not free text. 'Plaud' in any case becomes plaud, a blank
-- becomes none and any other text (such as 'Teams') becomes other. A new provider is a new value here and in MeetingSource.
UPDATE meeting
SET source = CASE WHEN lower(btrim(source)) = 'plaud' THEN 'plaud' WHEN btrim(source) = '' THEN NULL ELSE 'other' END
WHERE source IS NOT NULL;

ALTER TABLE meeting ADD CONSTRAINT ck_meeting_source CHECK (source IN ('plaud', 'other'));
