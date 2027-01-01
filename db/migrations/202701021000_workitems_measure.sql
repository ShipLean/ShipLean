-- How a Feature is measured: {what, today, target, by, source, result: {value, on, met} | null}, written with the persisted JSON options.
-- Existing Features keep null: nobody has decided their measure.
ALTER TABLE work_item ADD COLUMN measure jsonb
    CONSTRAINT ck_work_item_measure CHECK (measure IS NULL OR (type = 'feature' AND jsonb_typeof(measure) = 'object'));
