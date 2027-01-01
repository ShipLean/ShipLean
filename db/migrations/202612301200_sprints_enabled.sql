-- Whether the project plans in sprints (SHIP-810). On for every existing and new project; off leaves all sprint data as it is.
ALTER TABLE project ADD COLUMN sprints_enabled boolean NOT NULL DEFAULT true;
