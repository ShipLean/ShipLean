-- SHIP-2418: the ID a meeting has in the tool it came from (a recording ID), so an import can find a meeting it already added.
-- At most one meeting that is not removed per external ID in a project; the store checks that under the project row lock, since
-- the project lives on work_item. The partial index serves that check and the list_meetings filter.
ALTER TABLE meeting ADD COLUMN external_id text;

CREATE INDEX ix_meeting_external_id ON meeting (external_id) WHERE external_id IS NOT NULL;
