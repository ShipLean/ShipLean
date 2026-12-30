-- The folders that hold a project's user interface code, each a path from the repository root (SHIP-3175). capture_plan treats a
-- task whose brief names a path under one of them as UI work, which needs a mock-up. Empty for none, so the check doesn't run.
ALTER TABLE project
    ADD COLUMN ui_source_folders text[] NOT NULL DEFAULT '{}';
