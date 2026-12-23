import { describe, expect, it } from 'vitest';
import { projectKeyOfItem } from './projectKeyOfItem';

describe('projectKeyOfItem', () => {
  it('ProjectKeyOfItem_WhenGivenAnItemKey_ShouldReturnItsProjectKey', () => {
    expect(projectKeyOfItem('SHIP-189')).toBe('SHIP');
  });

  it('ProjectKeyOfItem_WhenTheProjectKeyHasAHyphen_ShouldKeepEverythingBeforeTheLastOne', () => {
    expect(projectKeyOfItem('WEB-APP-7')).toBe('WEB-APP');
  });
});
