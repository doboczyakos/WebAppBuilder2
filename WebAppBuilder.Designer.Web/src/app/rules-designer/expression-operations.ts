import catalogue from '../../../../WebAppBuilder.Designer.Core/SourceCode/Rules/expression-operations.json';
import sequences from '../../../../WebAppBuilder.Designer.Core/SourceCode/Rules/sequence-operations.json';
import conversions from '../../../../WebAppBuilder.Designer.Core/SourceCode/Rules/type-conversions.json';
import { RuleDispatch } from '../rules/rules-program';
import { CollectionType, InferredType, RulesModel, RulesType, RulesTypeReference, modelTypes, normalize, typeKey, unknownType } from './rules-types';
import { typeRef } from './rules-types';

export interface ExpressionOperation {
  id: string;
  owner: RulesType;
  name: string;
  kind: RuleDispatch;
  category: string;
  parameters: {
    name: string;
    type: RulesTypeReference;
  }[];
  resultType: RulesTypeReference;
}

export const expressionOperations = catalogue as ExpressionOperation[];
export const operationById = new Map(expressionOperations.map(operation => [operation.id, operation]));
export const sequenceResults = new Map(sequences.map(operation => [operation.name, operation.result]));
export const listItemType = typeRef(RulesType.RulerListItem);
export const listItemsType: RulesTypeReference = { type: RulesType.RulerListItem, collection: CollectionType.Generic };
export const listType = typeRef(RulesType.RulerList);

export const scalarTypes = [...new Set([
  ...conversions.numeric, ...conversions.ordered,
  ...expressionOperations.flatMap(operation => [operation.resultType, ...operation.parameters.map(parameter => parameter.type)])
    .filter(type => !type.collection).map(type => type.type)
])] as RulesType[];

export function selectableTypes(metadata?: RulesModel): RulesTypeReference[] {
  const types = [...scalarTypes.map(type => typeRef(type)), ...(metadata ? modelTypes(metadata) : [listItemType, listType])];
  return [...new Map(types.map(type => [typeKey(type), type])).values()];
}

export function selectedType(value: unknown): InferredType {
  try {
    const type = JSON.parse(String(value ?? '')) as RulesTypeReference;
    return Object.values(RulesType).includes(type.type) ? normalize(type) : unknownType;
  } catch {
    return unknownType;
  }
}

