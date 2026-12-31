-- Files next to a prompt's text (SHIP-3102), as [{"name","text"}]. Rows from before read as no files.
ALTER TABLE prompt_built_in
    ADD COLUMN files jsonb NOT NULL DEFAULT '[]' CONSTRAINT prompt_built_in_files_check CHECK (jsonb_typeof(files) = 'array');

ALTER TABLE prompt_version
    ADD COLUMN files jsonb NOT NULL DEFAULT '[]' CONSTRAINT prompt_version_files_check CHECK (jsonb_typeof(files) = 'array');

-- The file an agent opened; NULL when it was served the prompt itself.
ALTER TABLE prompt_serving ADD COLUMN file text;
