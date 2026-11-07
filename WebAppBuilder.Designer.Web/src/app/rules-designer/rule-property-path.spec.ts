import { getRulePropertyPaths, resolveProperty } from './rule-property-path';
import { rulesFixture } from './testing/rules-fixture';
import { RulesType, typeRef } from './rules-types';

describe('rules property paths', () => {
  it('retains enum identity and nullability', () => {
    expect(getRulePropertyPaths(rulesFixture).find(p => p.path === 'Status')?.type).toEqual({ type: RulesType.Enum, isNullable: true, name: 'Status' });
  });
  it('keeps collections as endpoints', () => {
    const paths = getRulePropertyPaths(rulesFixture);
    expect(paths.find(p => p.path === 'People')?.isCollection).toBeTrue();
    expect(paths.some(p => p.path === 'People.Age')).toBeFalse();
  });
  it('resolves recursive paths without serializing recursive objects', () => {
    expect(resolveProperty(rulesFixture, { type: RulesType.Complex, name: 'Person' }, 'Parent.Age')?.type).toEqual(typeRef(RulesType.Int32));
  });
});
