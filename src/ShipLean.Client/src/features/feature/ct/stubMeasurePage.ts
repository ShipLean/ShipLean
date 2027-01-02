import type { FeatureMeasureDto, WorkItemDto } from '@shiplean/core/api/workItems';
import { priya } from '../../workItem/ct/fixtures';
import { stubApi } from '../../workItem/ct/stubApi';
import { stubComments } from '../../workItem/ct/stubDetails';
import { stubSide } from '../../workItem/ct/stubSide';
import { feature, stubFeature } from './stubFeature';

type StubbedPage = Parameters<typeof stubApi>[0] &
  Parameters<typeof stubSide>[0] &
  Parameters<typeof stubComments>[0] &
  Parameters<typeof stubFeature>[0];

export const checkoutMeasure: FeatureMeasureDto = {
  what: 'Share of live talks that use one of the new question types',
  today: '0%, they are new',
  target: '20%',
  by: '30 days after release',
  source: 'Findings event question.opened',
  result: null,
};

export const measuredResult = { value: '24%', on: '2027-01-31', onLabel: '31 Jan', met: true };

/** The whole Feature page with the given measure. The result's `patches` collects what Save sends. */
export async function stubMeasurePage(
  page: StubbedPage,
  measure: FeatureMeasureDto | null,
  respondToPatch?: Parameters<typeof stubApi>[2],
) {
  const item: WorkItemDto = { ...feature, measure };
  const api = await stubApi(page, item, respondToPatch);
  await stubSide(page, priya, [], []);
  await stubComments(page, priya, []);
  await stubFeature(page);
  return api;
}
