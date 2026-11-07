import { CollectionType, InferredType, RulesType, RulesTypeReference, isNumeric, isType, nullType, sameType } from './rules-types';

export interface RulerLambda {
  dependencies: number;
  currentScope: (dependencies: number, minimumDependencies: number) => boolean;
}

export const rulerLambdas: Record<string, RulerLambda> = {
  IF: { dependencies: 3, currentScope: () => true },
  SET_VALUE: { dependencies: 3, currentScope: () => true },
  COMPARE: { dependencies: 3, currentScope: () => true },
  LIST: { dependencies: 3, currentScope: () => true },
  MIN: { dependencies: 3, currentScope: dependencies => dependencies <= 1 },
  MAX: { dependencies: 3, currentScope: () => false },
  RANGE_MINIMUM: { dependencies: 1, currentScope: () => false },
  RANGE_MAXIMUM: { dependencies: 1, currentScope: (dependencies, minimumDependencies) => minimumDependencies === 0 && dependencies === 1 },
  ERROR: { dependencies: 1, currentScope: () => false }
};

export const rulerSupport = {
  forEachCollection: (type: InferredType) => type?.collection === CollectionType.List,
  indexedCollection: (type: InferredType) => type?.collection === CollectionType.List,
  countMember: (type: InferredType) => type?.collection === CollectionType.List,
  conversion: (from: RulesTypeReference | typeof nullType, to: RulesTypeReference) =>
    from === nullType ? !!to.isNullable
      : sameType(from, to)
      || isNumeric(from) && isNumeric(to)
      || isType(from, RulesType.Int32) && isType(to, RulesType.Char)
      || isType(from, RulesType.Char) && isType(to, RulesType.Int32)
      || isType(to, RulesType.String)
      || isType(to, RulesType.Object)
      || isType(from, RulesType.DateTime) && !from.isNullable && isType(to, RulesType.DateTimeOffset) && !to.isNullable
};
