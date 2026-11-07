import { fieldReference, InferredType, isObjectType, modelFields, modelType, RulesModel } from './rules-types';

export interface RulePropertyPath {
  label: string;
  path: string;
  type: InferredType;
  isCollection: boolean;
  canWrite: boolean;
}

export function getRulePropertyPaths(metadata: RulesModel, root: InferredType = modelType(metadata)): RulePropertyPath[] {
  const result: RulePropertyPath[] = [];
  function visit(type: InferredType, prefix: string, depth: number): void {
    if (depth > 8 || result.length >= 2000) return;
    for (const field of modelFields(metadata, type)) {
      const path = prefix ? `${prefix}.${field.name}` : field.name;
      const reference = fieldReference(metadata, field);
      result.push({ label: path, path, type: reference, isCollection: field.isCollection, canWrite: field.canWrite });
      if (!field.isCollection && isObjectType(metadata, reference)) visit(reference, path, depth + 1);
      if (result.length >= 2000) break;
    }
  }
  visit(root, '', 0);
  return result;
}

export function resolveProperty(metadata: RulesModel, root: InferredType, path: string) {
  if (!path || path === '__no_property__' || path === '__self__') return undefined;
  let type = root;
  let field;
  for (const name of path.split('.')) {
    field = modelFields(metadata, type).find(item => item.name === name);
    if (!field) return undefined;
    type = fieldReference(metadata, field);
  }
  return field && { name: field.name, type, canWrite: field.canWrite };
}
