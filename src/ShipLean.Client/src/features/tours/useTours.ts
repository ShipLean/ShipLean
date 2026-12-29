import type { RouteId } from '../../routes';

/** A page calls this once its data has loaded (`ready`), so the tour's targets exist. */
// TODO: the Driver.js runner replaces this no-op
export const useTours: (screen: RouteId, ready: boolean) => void = () => {};
