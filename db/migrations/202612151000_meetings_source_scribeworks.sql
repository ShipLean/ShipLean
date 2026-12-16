-- A meeting's source can be scribeworks: a recording on a ScribeWorks server, which links to <SHIPLEAN_SCRIBEWORKS_URL>/recordings/<id>.
ALTER TABLE meeting DROP CONSTRAINT ck_meeting_source;

ALTER TABLE meeting ADD CONSTRAINT ck_meeting_source CHECK (source IN ('plaud', 'scribeworks', 'other'));
