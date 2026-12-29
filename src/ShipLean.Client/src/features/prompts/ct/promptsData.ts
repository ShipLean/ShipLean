import page from '../../../../../ShipLean.TestSupport/DtoFixtures/prompts/prompts-page.json' with { type: 'json' };
import project from '../../../../../ShipLean.TestSupport/DtoFixtures/projects/project.json' with { type: 'json' };
import type { ProjectDto } from '@shiplean/core/api/projects';
import type { PromptsPageDto } from '@shiplean/core/api/prompts';

/** The pinned page (admin view): issueProposal using built-in, guide built-in updated, brief custom v2 in use. */
export const adminPage = page as PromptsPageDto;

/** The same page as a member gets it: nothing can be changed. */
export const memberPage: PromptsPageDto = { ...adminPage, canEdit: false };

/** The pinned project (Storefront), as its admin and as a member sees it. */
export const adminProject: ProjectDto = { ...project, role: 'admin', estimateUnit: 'points' };
export const memberProject: ProjectDto = { ...project, role: 'member', estimateUnit: 'points' };

export const PROMPTS_URL = '**/api/projects/*/prompts';
export const PROMPTS_OPENED_URL = '**/api/projects/*/usage/prompts-opened';
