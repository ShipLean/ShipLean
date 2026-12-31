-- The Feature demo video prompt (SHIP-810): the key checks let 'featureDemo' through.
ALTER TABLE prompt_built_in DROP CONSTRAINT prompt_built_in_prompt_check;
ALTER TABLE prompt_built_in ADD CONSTRAINT prompt_built_in_prompt_check CHECK (prompt IN ('issueProposal', 'work', 'guide', 'planReviewer', 'lead', 'brief', 'report', 'codeReviewer', 'fix', 'retro', 'retroAnalysis', 'sprintDemo', 'design', 'featureDemo'));
ALTER TABLE prompt_version DROP CONSTRAINT prompt_version_prompt_check;
ALTER TABLE prompt_version ADD CONSTRAINT prompt_version_prompt_check CHECK (prompt IN ('issueProposal', 'work', 'guide', 'planReviewer', 'lead', 'brief', 'report', 'codeReviewer', 'fix', 'retro', 'retroAnalysis', 'sprintDemo', 'design', 'featureDemo'));
ALTER TABLE project_prompt DROP CONSTRAINT project_prompt_prompt_check;
ALTER TABLE project_prompt ADD CONSTRAINT project_prompt_prompt_check CHECK (prompt IN ('issueProposal', 'work', 'guide', 'planReviewer', 'lead', 'brief', 'report', 'codeReviewer', 'fix', 'retro', 'retroAnalysis', 'sprintDemo', 'design', 'featureDemo'));
ALTER TABLE prompt_serving DROP CONSTRAINT prompt_serving_prompt_check;
ALTER TABLE prompt_serving ADD CONSTRAINT prompt_serving_prompt_check CHECK (prompt IN ('issueProposal', 'work', 'guide', 'planReviewer', 'lead', 'brief', 'report', 'codeReviewer', 'fix', 'retro', 'retroAnalysis', 'sprintDemo', 'design', 'featureDemo'));
