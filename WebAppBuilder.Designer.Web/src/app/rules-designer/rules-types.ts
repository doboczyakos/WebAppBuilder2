import { CollectionType, RuleBinaryOperator, RulesType, RulesTypeReference, ExternalDependencyDescriptor, ComplexModelDescriptorForRules, FieldDescriptorForRules, PropertyDefinition, ViewModelDescriptorForRules } from '../rules/rules-program';
export { CollectionType, RulesType, RulesTypeReference, ExternalDependencyDescriptor, ExternalMethodDescriptor, ExternalParameterDescriptor } from '../rules/rules-program';
import conversions from '../../../../WebAppBuilder.Designer.Core/SourceCode/Rules/type-conversions.json';

export interface RulesModel {
  viewModel: ViewModelDescriptorForRules;
  externalDependencies: ExternalDependencyDescriptor[];
  runtimeTypes: ComplexModelDescriptorForRules[];
}

export const unknownType = undefined;
export const nullType = null;
export type InferredType = RulesTypeReference | typeof nullType | typeof unknownType;

const clrTypes: Record<string, RulesType> = {
  'System.Object': RulesType.Object, 'System.String': RulesType.String, 'System.Boolean': RulesType.Boolean, 'System.Char': RulesType.Char,
  'System.Byte': RulesType.Byte, 'System.SByte': RulesType.SByte, 'System.Int16': RulesType.Int16, 'System.UInt16': RulesType.UInt16,
  'System.Int32': RulesType.Int32, 'System.UInt32': RulesType.UInt32, 'System.Int64': RulesType.Int64, 'System.UInt64': RulesType.UInt64,
  'System.Single': RulesType.Single, 'System.Double': RulesType.Double, 'System.Decimal': RulesType.Decimal,
  'System.DateTime': RulesType.DateTime, 'System.DateTimeOffset': RulesType.DateTimeOffset, 'System.DateOnly': RulesType.DateOnly,
  'System.TimeOnly': RulesType.TimeOnly, 'System.TimeSpan': RulesType.TimeSpan, 'System.Guid': RulesType.Guid,
  'RuLeR.Runtime.Lists.List': RulesType.RulerList, 'RuLeR.Runtime.Lists.ListItem': RulesType.RulerListItem, 'RuLeR.Runtime.Lists.ListItemBase': RulesType.RulerListItemBase
};

export function normalize(type: RulesTypeReference): RulesTypeReference {
  const result: RulesTypeReference = { type: type.type };
  if (type.isNullable) result.isNullable = true;
  if (type.collection) result.collection = type.collection;
  if (type.isElementNullable) result.isElementNullable = true;
  if (type.name) result.name = type.name;
  return result;
}

export const typeRef = (type: RulesType, isNullable = false): RulesTypeReference => normalize({ type, isNullable });
export const withNullable = (type: RulesTypeReference, isNullable: boolean): RulesTypeReference => normalize({ ...type, isNullable });
export const typeKey = (type: RulesTypeReference): string => JSON.stringify(normalize(type));
export const booleanType = typeRef(RulesType.Boolean);
export const intType = typeRef(RulesType.Int32);
export const stringType = typeRef(RulesType.String);

export function modelType(model: RulesModel): RulesTypeReference {
  return { type: RulesType.Complex, name: model.viewModel.className ?? model.viewModel.name };
}

export function fieldReference(model: RulesModel, field: PropertyDefinition): InferredType {
  const name = field.type.definitionType === 'builtIn' ? field.type.fullName
    : field.type.definitionType === 'enum' ? field.type.enumDefinition.name
      : field.type.definitionType === 'complex' ? field.type.name : undefined;
  if (!name) return unknownType;
  const { objects, enums } = index(model);
  const element: InferredType = clrTypes[name] ? { type: clrTypes[name] }
    : enums.has(name) ? { type: RulesType.Enum, name }
      : objects.has(name) ? { type: RulesType.Complex, name } : unknownType;
  if (!element || !field.isCollection) return element && withNullable(element, field.isNullable);
  const collection = (field as FieldDescriptorForRules).collectionType ?? CollectionType.List;
  return normalize({ ...element, isNullable: field.isNullable, collection, isElementNullable: field.isCollectionElementNullable });
}

const indexes = new WeakMap<RulesModel, { objects: Map<string, ComplexModelDescriptorForRules>; enums: Map<string, string[]> }>();
function index(model: RulesModel) {
  const cached = indexes.get(model);
  if (cached) return cached;
  const objects = new Map<string, ComplexModelDescriptorForRules>();
  const enums = new Map<string, string[]>();
  function visit(descriptor: ComplexModelDescriptorForRules, name: string): void {
    if (objects.has(name)) return;
    objects.set(name, descriptor);
    for (const field of descriptor.fields) {
      if (field.type.definitionType === 'enum') enums.set(field.type.enumDefinition.name, field.type.enumDefinition.members);
      if (field.type.definitionType === 'complex') visit({ name: field.type.name, fields: field.type.properties }, field.type.name);
    }
  }
  visit(model.viewModel, model.viewModel.className ?? model.viewModel.name);
  for (const type of model.runtimeTypes) visit(type, type.name);
  const result = { objects, enums };
  indexes.set(model, result);
  return result;
}

function find(model: RulesModel, type: InferredType): ComplexModelDescriptorForRules | undefined {
  if (!type || type.collection || type.type === RulesType.Enum) return undefined;
  const name = type.type === RulesType.Complex ? type.name : Object.keys(clrTypes).find(name => clrTypes[name] === type.type);
  return index(model).objects.get(name ?? '');
}

export function modelFields(model: RulesModel, type: InferredType): PropertyDefinition[] { return find(model, type)?.fields ?? []; }
export function isObjectType(model: RulesModel, type: InferredType): boolean { return !!find(model, type); }
export function canConstruct(model: RulesModel, type: InferredType): boolean { const object = find(model, type); return !!object && object.canConstruct !== false; }
export function enumValues(model: RulesModel, name: string): string[] { return index(model).enums.get(name) ?? []; }
export function enumNames(model: RulesModel): string[] { return [...index(model).enums.keys()]; }
export function modelTypes(model: RulesModel): RulesTypeReference[] {
  const { objects, enums } = index(model);
  return [
    ...[...objects.keys()].map(name => clrTypes[name] ? typeRef(clrTypes[name]) : { type: RulesType.Complex, name }),
    ...[...enums.keys()].map(name => ({ type: RulesType.Enum, name })),
    ...[...objects.values()].flatMap(descriptor => descriptor.fields).map(field => fieldReference(model, field))
      .filter((type): type is RulesTypeReference => !!type).map(type => normalize({ type: type.type, name: type.name }))
  ];
}
export function modelDiagnostics(model: RulesModel): string[] {
  return [...index(model).objects.values()].flatMap(descriptor => descriptor.fields
    .filter(field => isUnknown(fieldReference(model, field)))
    .map(field => `${descriptor.name}.${field.name} has an unsupported type and cannot be used in rules`));
}

interface TypeConversions {
  numeric: RulesType[];
  integer: RulesType[];
  limits: Partial<Record<RulesType, number[]>>;
  ordered: RulesType[];
  widening: Partial<Record<RulesType, RulesType[]>>;
  binaryNumeric: Record<string, RulesType>;
  promotion: Partial<Record<RulesType, RulesType>>;
  arithmetic: Partial<Record<RuleBinaryOperator, { left?: RulesType; right?: RulesType; result: RulesType }[]>>;
}

export const typeConversions = conversions as TypeConversions;

export function isType(type: InferredType, expected: RulesType): boolean { return !!type && !type.collection && type.type === expected; }
export function sameType(a: RulesTypeReference, b: RulesTypeReference): boolean { return typeKey(withNullable(a, false)) === typeKey(withNullable(b, false)); }
export function isNumeric(type: InferredType): boolean { return !!type && !type.collection && typeConversions.numeric.includes(type.type); }
export function isInteger(type: InferredType): boolean { return !!type && !type.collection && typeConversions.integer.includes(type.type); }
export function isOrdered(type: InferredType): boolean { return isNumeric(type) || !!type && !type.collection && typeConversions.ordered.includes(type.type); }
export function isUnknown(type: InferredType): type is typeof unknownType { return type === unknownType; }
export function isBoolean(type: InferredType): boolean { return isType(type, RulesType.Boolean) && !type?.isNullable; }

export function canAssign(from: InferredType, to: InferredType): boolean {
  if (isUnknown(from) || !to) return false;
  if (from === nullType) return !!to.isNullable;
  if (sameType(from, to)) return true;
  if (isType(to, RulesType.Object)) return true;
  return !from.collection && !to.collection && (typeConversions.widening[from.type]?.includes(to.type) ?? false);
}

export function commonType(a: InferredType, b: InferredType): InferredType {
  if (a === nullType && b) return withNullable(b, true);
  if (b === nullType && a) return withNullable(a, true);
  if (!a || !b) return unknownType;
  const nullable = !!a.isNullable || !!b.isNullable;
  const left = withNullable(a, false), right = withNullable(b, false);
  if (canAssign(left, right)) return withNullable(right, nullable);
  if (canAssign(right, left)) return withNullable(left, nullable);
  return unknownType;
}

export function numericResult(a: InferredType, b: InferredType): InferredType {
  if (!a || !b || a.collection || b.collection) return unknownType;
  const result = typeConversions.binaryNumeric[`${a.type}|${b.type}`];
  return result ? typeRef(result, a.isNullable || b.isNullable) : unknownType;
}

export function promote(operand: InferredType): InferredType {
  if (!operand || operand.collection) return unknownType;
  const result = typeConversions.promotion[operand.type];
  return result ? typeRef(result, operand.isNullable) : unknownType;
}

export function binaryResult(operator: RuleBinaryOperator, left: InferredType, right: InferredType): InferredType {
  if (!left || !right) return unknownType;
  const nullable = left.isNullable || right.isNullable;
  if ([RuleBinaryOperator.BitAnd, RuleBinaryOperator.BitOr, RuleBinaryOperator.Xor].includes(operator)) {
    if (isType(left, RulesType.Boolean) && isType(right, RulesType.Boolean)) return typeRef(RulesType.Boolean, nullable);
    return isInteger(left) && isInteger(right) ? numericResult(left, right) : unknownType;
  }
  if (isNumeric(left) && isNumeric(right)) return numericResult(left, right);
  if (left.collection || right.collection) return unknownType;
  const rule = (typeConversions.arithmetic[operator] ?? []).find(candidate =>
    (!candidate.left || candidate.left === left.type) && (!candidate.right || candidate.right === right.type));
  return rule ? typeRef(rule.result, nullable) : unknownType;
}

export function isIdentifier(name: string): boolean {
  return /^[A-Za-z_][A-Za-z0-9_]*$/.test(name) && !keywords.has(name) && !name.startsWith('__ruler');
}

const keywords = new Set(('abstract as base bool break byte case catch char checked class const continue decimal default delegate do double else enum event explicit extern false finally fixed float for foreach goto if implicit in int interface internal is lock long namespace new null object operator out override params private protected public readonly ref return sbyte sealed short sizeof stackalloc static string struct switch this throw true try typeof uint ulong unchecked unsafe ushort using virtual void volatile while var dynamic await async model').split(' '));

export const numericKeywords: Partial<Record<RulesType, string>> = {
  [RulesType.Int32]: 'int', [RulesType.Int64]: 'long', [RulesType.Byte]: 'byte', [RulesType.SByte]: 'sbyte', [RulesType.Int16]: 'short', [RulesType.UInt16]: 'ushort',
  [RulesType.UInt32]: 'uint', [RulesType.UInt64]: 'ulong', [RulesType.Decimal]: 'decimal', [RulesType.Double]: 'double', [RulesType.Single]: 'float'
};

export function numericKeyword(type: InferredType): string {
  return type ? numericKeywords[type.type] ?? type.type : '?';
}
