-- SHIP's repository: the public one, so the design screens have a real design system to read and a local copy has something on them.
-- No agent connection here: its secret is encrypted with each host's own key, so LocalHost adds it and tests have none.
UPDATE project SET repo_url = 'https://github.com/ShipLean/ShipLean', repo_base_branch = 'main' WHERE key = 'SHIP';
