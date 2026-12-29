-- Big delays of a Feature: who closed a sprint and when, whether its demo waits for the retro analysis, and what an analysis said about each delay.
ALTER TABLE sprint ADD COLUMN closed_by uuid;
ALTER TABLE sprint ADD COLUMN closed_at timestamptz;
ALTER TABLE sprint ADD COLUMN demo_waits_for_analysis boolean NOT NULL DEFAULT false;

CREATE TABLE retro_analysis_delay (
    id                  uuid PRIMARY KEY,
    analysis_id         uuid NOT NULL REFERENCES retro_analysis (id),
    feature_id          uuid NOT NULL REFERENCES work_item (id),
    kind                text NOT NULL CHECK (kind IN ('waitingForMerge', 'betweenTasks', 'blocked')),
    hours               double precision NOT NULL,
    share_of_build      double precision NOT NULL,
    label               text NOT NULL,
    cause_ref           text,
    cause               text,                                  -- null: unexplained
    evidence            text,
    proposed_change     text,
    action_work_item_id uuid REFERENCES work_item (id),
    question_id         uuid,
    UNIQUE (analysis_id, feature_id, kind),
    CONSTRAINT ck_retro_analysis_delay_unexplained CHECK (
        cause IS NOT NULL OR (cause_ref IS NULL AND evidence IS NULL AND proposed_change IS NULL))
);
