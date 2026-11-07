import { listItemType, listType, operationById, selectableTypes, selectedType, sequenceResults } from './expression-operations';
import { getRulePropertyPaths, resolveProperty, RulePropertyPath } from './rule-property-path';
import { blockInputs, dynamicInputs, RuleBlockKind, ruleBlocks, valueInputs } from './rule-blocks';
import { RulerLambda, rulerLambdas, rulerSupport } from './ruler-support';
import { CompareOperator, RuleBinaryOperator, RuleDispatch } from '../rules/rules-program';
import {
  booleanType, canAssign, commonType, intType, isBoolean, isIdentifier, isInteger,
  isNumeric, isOrdered, isUnknown, nullType, RulesModel, stringType,
  typeRef, unknownType, numericResult, modelType, enumValues,
  CollectionType, InferredType, isType, normalize, RulesType, sameType, withNullable,
  binaryResult, canConstruct, fieldReference, isObjectType, modelFields, promote, typeConversions
} from './rules-types';

export interface RuleBlock {
  readonly id: string;
  readonly type: string;
  getFieldValue(name: string): any;
  getParent(): RuleBlock | null;
  getNextBlock(): RuleBlock | null;
  getInputTargetBlock(name: string): RuleBlock | null;
  getChildren(ordered: boolean): RuleBlock[];
}

export interface RuleBinding { name: string; type: InferredType; ownerId?: string; declarationField?: string; }
export interface ResolvedReference { type: InferredType; canWrite: boolean; isField: boolean; }
export interface RulesDiagnostic { severity: 'error' | 'warning'; message: string; blockId?: string; }

const equalityOperators: string[] = [RuleBinaryOperator.Equal, RuleBinaryOperator.NotEqual, CompareOperator.Equal, CompareOperator.NotEqual];

export function statementContainer(block: RuleBlock): RuleBlock | null {
  let child = block, parent = child.getParent();
  while (parent && parent.getNextBlock() === child) {
    child = parent;
    parent = parent.getParent();
  }
  return parent;
}

export class RulesSemantics {
  private readonly inferred = new Map<string, InferredType>();
  private readonly visiting = new Set<string>();
  private readonly resourceKeys = new Map<string, Map<string, string>>();
  constructor(readonly metadata: RulesModel) {}

  bindings(block: RuleBlock): RuleBinding[] {
    const locals: RuleBinding[] = [];
    for (let child: RuleBlock = block, parent = child.getParent(); parent; child = parent, parent = parent.getParent())
      locals.unshift(...this.declared(parent, child));
    return [{ name: 'model', type: modelType(this.metadata) }, ...locals];
  }

  private declared(parent: RuleBlock, child: RuleBlock): RuleBinding[] {
    const within = (...names: string[]) => names.some(name => parent.getInputTargetBlock(name) === child);
    const binding = (declarationField: string, type: InferredType): RuleBinding => ({ name: String(parent.getFieldValue(declarationField) ?? ''), type, ownerId: parent.id, declarationField });
    const element = () => this.elementType(this.infer(parent.getInputTargetBlock('COLLECTION')));
    const accumulator = () => parent.getFieldValue('MODE') === 'SEEDLESS' ? element() : this.infer(parent.getInputTargetBlock('SEED'));
    if (within('REDUCER')) return [binding('ACCUMULATOR', accumulator()), binding('VARIABLE', element())];
    if (within('RESULT')) return [binding('RESULT_VARIABLE', accumulator())];
    return within('PREDICATE', 'SELECTOR') || parent.type === 'ruler_foreach' && within('DO') ? [binding('VARIABLE', element())] : [];
  }

  externalMethod(block: RuleBlock) {
    const id = String(block.getFieldValue('METHOD') ?? '');
    for (const dependency of this.metadata.externalDependencies ?? []) {
      const method = dependency.methods.find(method => method.id === id);
      if (method) return { dependency, method };
    }
    return undefined;
  }

  members(type: InferredType): { name: string; type: InferredType; canWrite: boolean }[] {
    const fields = modelFields(this.metadata, type);
    if (fields.length) return fields.map(field => ({ name: field.name, type: fieldReference(this.metadata, field), canWrite: field.canWrite }));
    if (rulerSupport.countMember(type)) return [{ name: 'Count', type: intType, canWrite: false }];
    return isType(type, RulesType.String) ? [{ name: 'Length', type: intType, canWrite: false }] : [];
  }

  paths(block: RuleBlock, rootName: string): RulePropertyPath[] {
    const binding = this.bindings(block).find(binding => binding.name === rootName);
    return binding ? getRulePropertyPaths(this.metadata, binding.type) : [];
  }

  reference(block: RuleBlock): ResolvedReference | undefined {
    if (block.type !== 'ruler_model_property') return undefined;
    const bindings = this.bindings(block);
    const root = String(block.getFieldValue('ROOT') ?? 'model');
    const matches = bindings.filter(binding => binding.name === root);
    if (matches.length !== 1) return undefined;
    const path = String(block.getFieldValue('PROPERTY') ?? '');
    if (path === '__self__') return { type: matches[0].type, canWrite: false, isField: false };
    const member = resolveProperty(this.metadata, matches[0].type, path);
    return member && { type: member.type, canWrite: member.canWrite, isField: true };
  }

  takesResource(parent: RuleBlock, input?: string): boolean {
    return input === 'MESSAGE' || parent.type === 'ruler_list_item' && input === 'TEXT';
  }

  resources(root: RuleBlock): RuleBlock[] {
    const result: RuleBlock[] = [];
    const visit = (first: RuleBlock | null, placed = false): void => {
      for (let block = first; block; block = block.getNextBlock()) {
        if (block.type === 'ruler_resource' && placed) result.push(block);
        for (const input of valueInputs(block, this)) visit(block.getInputTargetBlock(input), this.takesResource(block, input));
        for (const input of ['BODY', 'DO', 'ELSE']) visit(block.getInputTargetBlock(input));
      }
    };
    visit(root);
    return result;
  }

  resourceKey(block: RuleBlock): string | undefined {
    let root = block;
    for (let parent = root.getParent(); parent; parent = parent.getParent()) root = parent;
    if (root.type !== 'ruler_rules') return undefined;
    let keys = this.resourceKeys.get(root.id);
    if (!keys) {
      keys = new Map<string, string>();
      const used = new Set<string>();
      for (const resource of this.resources(root)) {
        const base = this.resourceBase(resource);
        let key = base;
        for (let count = 1; used.has(key); count++) key = base + count;
        used.add(key);
        keys.set(resource.id, key);
      }
      this.resourceKeys.set(root.id, keys);
    }
    return keys.get(block.id);
  }

  private resourceBase(resource: RuleBlock): string {
    const parent = resource.getParent();
    let operation = parent;
    while (operation && ruleBlocks.get(operation.type)?.kind === RuleBlockKind.Expression) operation = operation.getParent();
    const owner = operation?.type === 'ruler_error' ? operation : operation && this.owningRule(operation);
    const field = owner?.getInputTargetBlock(operation?.type === 'ruler_error' ? 'FIELD_0' : 'FIELD');
    const path = field?.type === 'ruler_model_property' ? String(field.getFieldValue('PROPERTY') ?? '') : '';
    const name = path === '__self__' ? String(field?.getFieldValue('ROOT') ?? '') : path.replaceAll('.', '_');
    const model = this.metadata.viewModel.name.endsWith('ViewModel') ? this.metadata.viewModel.name.slice(0, -'ViewModel'.length) : this.metadata.viewModel.name;
    const label = parent?.type === 'ruler_list_item' ? this.itemLabel(parent)
      : parent?.type === 'ruler_access' ? String(parent.getFieldValue('VALUE') ?? '').toUpperCase() : parent && ruleBlocks.get(parent.type)?.label;
    return [model, name, label].filter(part => part).join('_');
  }

  private itemLabel(item: RuleBlock): string {
    const value = item.getInputTargetBlock('VALUE');
    const text = value?.type === 'ruler_string' ? String(value.getFieldValue('VALUE') ?? '') : '';
    return /^\w+$/.test(text) ? text : 'ITEM';
  }

  elementType(type: InferredType): InferredType {
    return type?.collection ? normalize({ type: type.type, isNullable: type.isElementNullable, name: type.name }) : unknownType;
  }

  isCollection(type: InferredType): boolean { return !!type?.collection; }

  sequence(element: InferredType, collection = CollectionType.Generic): InferredType {
    return element && !element.collection ? normalize({ type: element.type, collection, isElementNullable: element.isNullable, name: element.name }) : unknownType;
  }

  assignable(from: InferredType, to: InferredType): boolean {
    if (canAssign(from, to)) return true;
    if (isType(from, RulesType.RulerListItem) && isType(to, RulesType.RulerListItemBase)) return true;
    const f = this.elementType(from), t = this.elementType(to);
    if (f && t) {
      const compatible = sameType(f, t) && (!f.isNullable || !!t.isNullable) ||
        isType(f, RulesType.RulerListItem) && isType(t, RulesType.RulerListItemBase);
      return compatible && to?.collection === CollectionType.Generic;
    }
    return false;
  }

  private descendants(block: RuleBlock): RuleBlock[] {
    const result: RuleBlock[] = [];
    for (const pending = [block]; pending.length;) {
      const current = pending.pop()!;
      result.push(current);
      pending.push(...current.getChildren(false).filter(child => child !== current.getNextBlock()));
    }
    return result;
  }

  usesScope(expression: RuleBlock | null, scope: string): boolean {
    return !!expression && this.descendants(expression).some(block => block.type === 'ruler_model_property' && String(block.getFieldValue('ROOT') ?? 'model') === scope);
  }

  dependencies(expression: RuleBlock | null): string[] {
    const types = new Set<string>();
    for (const block of expression ? this.descendants(expression) : [])
      if (block.type === 'ruler_external_call') {
        const found = this.externalMethod(block);
        if (found) types.add(found.dependency.name);
      }
    return [...types];
  }

  scopeName(statement: RuleBlock): string {
    for (let container = statementContainer(statement); container; container = statementContainer(container))
      if (container.type === 'ruler_foreach') return String(container.getFieldValue('VARIABLE') ?? '');
    return 'model';
  }

  private restrict(block: RuleBlock, input: string, lambda: RulerLambda, scope: string, error: (message: string) => void, minimumDependencies = 0): void {
    const expression = block.getInputTargetBlock(input);
    if (!expression) return;
    const dependencies = this.dependencies(expression).length;
    if (dependencies > lambda.dependencies) error(`${input} may use at most ${lambda.dependencies} external dependencies in RuLeR.`);
    if (this.usesScope(expression, scope) && !lambda.currentScope(dependencies, minimumDependencies)) error(`${input} cannot reference '${scope}' in this RuLeR overload.`);
  }

  infer(block: RuleBlock | null): InferredType {
    if (!block) return unknownType;
    if (this.inferred.has(block.id)) return this.inferred.get(block.id);
    if (this.visiting.has(block.id)) return unknownType;
    this.visiting.add(block.id);
    const type = this.typeOf(block);
    this.visiting.delete(block.id);
    this.inferred.set(block.id, type);
    return type;
  }

  private typeOf(block: RuleBlock): InferredType {
    const input = (name: string) => this.infer(block.getInputTargetBlock(name));
    const selected = () => selectedType(block.getFieldValue('TYPE'));
    const methods = ruleBlocks.get(block.type)?.methods;
    if (methods) return this.sequenceType(block, block.getFieldValue('METHOD') ?? methods[0]);
    switch (block.type) {
      case 'ruler_model_property': return this.reference(block)?.type;
      case 'ruler_string': case 'ruler_resource': return stringType;
      case 'ruler_char': return typeRef(RulesType.Char);
      case 'ruler_number': return this.literalType(block);
      case 'ruler_boolean': case 'ruler_comparison': case 'ruler_logic_operation': case 'ruler_logic_not': return booleanType;
      case 'ruler_null': return nullType;
      case 'ruler_enum': {
        const name = String(block.getFieldValue('TYPE'));
        return enumValues(this.metadata, name).includes(String(block.getFieldValue('VALUE'))) ? { type: RulesType.Enum, name } : unknownType;
      }
      case 'ruler_arithmetic': return binaryResult(block.getFieldValue('OPERATOR'), input('LEFT'), input('RIGHT'));
      case 'ruler_binary': {
        const left = input('LEFT'), right = input('RIGHT'), operator: RuleBinaryOperator = block.getFieldValue('OPERATOR');
        if (operator === RuleBinaryOperator.Coalesce)
          return left === nullType ? right : left && (left.isNullable || isType(left, RulesType.String) || this.isCollection(left) || isObjectType(this.metadata, left)) ? commonType(withNullable(left, false), right) : unknownType;
        if ([RuleBinaryOperator.ShiftLeft, RuleBinaryOperator.ShiftRight].includes(operator))
          return isInteger(left) && canAssign(right, intType) ? promote(left) : unknownType;
        return binaryResult(operator, left, right);
      }
      case 'ruler_conditional': return commonType(input('TRUE_VALUE'), input('FALSE_VALUE'));
      case 'ruler_call': return operationById.get(String(block.getFieldValue('OPERATION')))?.resultType ?? unknownType;
      case 'ruler_external_call': return this.externalMethod(block)?.method.returnType ?? unknownType;
      case 'ruler_convert': case 'ruler_object': return selected();
      case 'ruler_array': return this.sequence(selected());
      case 'ruler_member': return this.members(input('TARGET')).find(member => member.name === block.getFieldValue('MEMBER'))?.type ?? unknownType;
      case 'ruler_index': return isType(input('COLLECTION'), RulesType.String) ? typeRef(RulesType.Char) : this.elementType(input('COLLECTION'));
      case 'ruler_new_list': return listType;
      case 'ruler_list_item': return listItemType;
      default: return unknownType;
    }
  }

  private sequenceType(block: RuleBlock, method: string): InferredType {
    const input = (name: string) => this.infer(block.getInputTargetBlock(name));
    const element = this.elementType(input('COLLECTION'));
    const value = blockInputs(block.type).includes('SELECTOR') ? input('SELECTOR') : element;
    const result = sequenceResults.get(method);
    switch (result) {
      case 'Boolean': return booleanType;
      case 'Int32': return intType;
      case 'Element': return element;
      case 'Sequence': return this.sequence(element);
      case 'List': return this.sequence(element, CollectionType.List);
      case 'Projection': return this.sequence(value);
      case 'TypeArgument': return this.sequence(selectedType(block.getFieldValue('TYPE')));
      case 'Fold': return block.getFieldValue('MODE') === 'RESULT' ? input('RESULT') : block.getFieldValue('MODE') === 'SEEDLESS' ? element : input('SEED');
      default: {
        const summable = [RulesType.Int32, RulesType.Int64, RulesType.Single, RulesType.Double, RulesType.Decimal].some(numeric => isType(value, numeric));
        if (!(['Min', 'Max'].includes(method) ? isOrdered(value) : summable)) return unknownType;
        return result === 'Average' && isInteger(value) ? typeRef(RulesType.Double, value?.isNullable) : value;
      }
    }
  }

  expected(block: RuleBlock): InferredType {
    const parent = block.getParent();
    const input = parent && this.inputOf(parent, block);
    return parent && input ? this.expectedFor(parent, input, block) : undefined;
  }

  inputOf(parent: RuleBlock, child: RuleBlock): string | undefined {
    return valueInputs(parent, this).find(name => parent.getInputTargetBlock(name) === child);
  }

  expectedFor(parent: RuleBlock, input: string, child?: RuleBlock): InferredType {
    const other = (name: string) => {
      const sibling = parent.getInputTargetBlock(name);
      if (!sibling || sibling === child || sibling.type === 'ruler_number') return undefined;
      const type = this.infer(sibling);
      return isUnknown(type) ? undefined : type;
    };
    switch (parent.type) {
      case 'ruler_arithmetic': case 'ruler_comparison': return other(input === 'LEFT' ? 'RIGHT' : 'LEFT');
      case 'ruler_binary': {
        const operator: RuleBinaryOperator = parent.getFieldValue('OPERATOR');
        if ([RuleBinaryOperator.ShiftLeft, RuleBinaryOperator.ShiftRight].includes(operator)) return input === 'RIGHT' ? intType : undefined;
        const sibling = other(input === 'LEFT' ? 'RIGHT' : 'LEFT');
        return sibling && operator === RuleBinaryOperator.Coalesce ? withNullable(sibling, false) : sibling;
      }
      case 'ruler_conditional': return input === 'TRUE_VALUE' ? other('FALSE_VALUE') : input === 'FALSE_VALUE' ? other('TRUE_VALUE') : undefined;
      case 'ruler_set_value': case 'ruler_min': case 'ruler_max': case 'ruler_range': case 'ruler_compare_validation': {
        const field = this.owningRule(parent)?.getInputTargetBlock('FIELD');
        return field ? this.reference(field)?.type : undefined;
      }
      case 'ruler_call': {
        const operation = operationById.get(String(parent.getFieldValue('OPERATION')));
        if (!operation) return undefined;
        if (input === 'TARGET') return typeRef(operation.owner);
        return operation.parameters[Number(input.replace('ARG_', ''))]?.type;
      }
      case 'ruler_external_call': return this.externalMethod(parent)?.method.parameters[Number(input.replace('ARG_', ''))]?.type;
      case 'ruler_array': return input.startsWith('ITEM_') ? selectedType(parent.getFieldValue('TYPE')) : undefined;
      case 'ruler_new_list': return input.startsWith('ITEM_') ? listItemType : undefined;
      case 'ruler_object': {
        if (!input.startsWith('VALUE_')) return undefined;
        const name = String(parent.getFieldValue('MEMBER_' + input.substring(6)));
        return this.members(selectedType(parent.getFieldValue('TYPE'))).find(member => member.name === name)?.type;
      }
      case 'ruler_index': case 'ruler_collection_element_at': return input === 'INDEX' ? intType : undefined;
      case 'ruler_collection_skip_take': return input === 'COUNT' ? intType : undefined;
      case 'ruler_collection_contains': return input === 'VALUE' ? this.elementType(this.infer(parent.getInputTargetBlock('COLLECTION'))) : undefined;
      case 'ruler_list_item': return stringType;
      default: return undefined;
    }
  }

  private literalType(block: RuleBlock): InferredType {
    const expected = this.expected(block);
    if (expected && isNumeric(expected)) return withNullable(expected, false);
    return /^[+-]?\d+$/.test(String(block.getFieldValue('VALUE') ?? '')) ? intType : typeRef(RulesType.Double);
  }

  describe(type: InferredType): string {
    if (!type) return type === nullType ? 'null' : 'unknown';
    if (this.isCollection(type)) return `IEnumerable<${this.describe(this.elementType(type))}>`;
    return (type.name ?? type.type) + (type.isNullable ? '?' : '');
  }

  validate(block: RuleBlock): RulesDiagnostic[] {
    const issues: RulesDiagnostic[] = [];
    const error = (message: string) => issues.push({ severity: 'error', blockId: block.id, message });
    const input = (name: string) => this.infer(block.getInputTargetBlock(name));
    const expect = (name: string, predicate: (type: InferredType) => boolean, description: string) => {
      if (block.getInputTargetBlock(name) && !predicate(input(name)))
        error(`${name} must be ${description}, not ${this.describe(input(name))}.`);
    };
    if (block.getFieldValue('VARIABLE') !== null && block.getFieldValue('VARIABLE') !== undefined) {
      const name = String(block.getFieldValue('VARIABLE'));
      if (!isIdentifier(name)) error('The iterator must have a valid, non-keyword C# identifier (not model).');
      if (this.bindings(block).some(binding => binding.name === name)) error(`The name '${name}' is already in scope.`);
    }
    if (block.type === 'ruler_model_property' && isUnknown(this.infer(block)))
      error('The selected variable/property is missing, out of scope, or has an unresolved type.');
    if (block.type === 'ruler_enum' && isUnknown(this.infer(block))) error('Select an existing enum type and member.');
    if (block.type === 'ruler_resource') {
      const parent = block.getParent();
      if (parent && !this.takesResource(parent, this.inputOf(parent, block))) error('A resource belongs in the message input of a validation or ERROR, or in the text of a ListItem.');
      if (!String(block.getFieldValue('TEXT') ?? '').trim()) error('Enter the resource text in the Resources panel.');
    }
    if (ruleBlocks.get(block.type)?.kind === RuleBlockKind.Operation && block.getInputTargetBlock('MESSAGE') && block.getInputTargetBlock('MESSAGE')!.type !== 'ruler_resource')
      error('The message must be a resource.');
    if (block.type === 'ruler_access' && block.getInputTargetBlock('MESSAGE') && block.getFieldValue('VALUE') !== 'Required')
      error('Only Required takes a message.');
    if (block.type === 'ruler_number') {
      const value = String(block.getFieldValue('VALUE'));
      const type = this.infer(block);
      if (!isNumeric(type) || !/^[+-]?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?$/.test(value) || !Number.isFinite(Number(value))) {
        error('Enter a finite numeric literal.');
      } else if (isInteger(type)) {
        if (!/^[+-]?\d+$/.test(value)) {
          error('An integer literal is required.');
        } else {
          const limits: Partial<Record<RulesType, (number | bigint)[]>> = {
            ...typeConversions.limits,
            [RulesType.UInt64]: [0n, 18446744073709551615n],
            [RulesType.Int64]: [-9223372036854775808n, 9223372036854775807n]
          };
          const range = type && limits[type.type];
          if (range && (BigInt(value) < range[0] || BigInt(value) > range[1])) error('Integer literal is outside the selected type range.');
        }
      } else if (isType(type, RulesType.Single) && !Number.isFinite(Math.fround(Number(value)))) {
        error('Single literal is outside the selected type range.');
      } else if (isType(type, RulesType.Decimal)) {
        const parts = value.replace(/^[+-]/, '').toLowerCase().split('e');
        const point = parts[0].indexOf('.');
        let scale = (point < 0 ? 0 : parts[0].length - point - 1) - Number(parts[1] || 0);
        let digits = parts[0].replace('.', '').replace(/^0+/, '') || '0';
        while (scale > 0 && digits.endsWith('0')) {
          digits = digits.slice(0, -1) || '0';
          scale--;
          if (digits === '0') {
            scale = 0;
            break;
          }
        }
        if (scale < 0) {
          if (scale < -29 && digits !== '0') error('Decimal literal is outside the selected type range.');
          else digits += '0'.repeat(Math.min(-scale, 29));
          scale = 0;
        }
        if (scale > 28 || digits.length > 29 || BigInt(digits) > 79228162514264337593543950335n)
          error('Decimal literal is outside the exact 96-bit coefficient / 0..28 scale range.');
      }
    }
    if (block.type === 'ruler_foreach') {
      const reference = block.getInputTargetBlock('COLLECTION');
      if (reference && (!this.reference(reference)?.isField || !this.isCollection(this.infer(reference))))
        error('FOREACH requires a collection property reference, not an arbitrary expression.');
      else if (reference && !rulerSupport.forEachCollection(this.infer(reference)))
        error('RuLeR exposes FOREACH for List<T> only.');
    }
    if (block.type === 'ruler_rule') {
      const field = block.getInputTargetBlock('FIELD');
      if (field && !this.reference(field)?.isField) error('RULE requires a model property reference.');
      else if (field && String(field.getFieldValue('ROOT') ?? 'model') !== this.scopeName(block))
        error(`RULE must target the current scope '${this.scopeName(block)}'.`);
    }
    if (block.type === 'ruler_error') {
      const count = Number(block.getFieldValue('TARGET_COUNT') ?? 1);
      for (let i = 0; i < count; i++) {
        const target = block.getInputTargetBlock(`FIELD_${i}`);
        if (target && !this.reference(target)?.isField) error(`Target ${i + 1} must be a model property reference.`);
      }
      if (block.getInputTargetBlock('MESSAGE')?.type !== 'ruler_string')
        this.restrict(block, 'MESSAGE', rulerLambdas['ERROR'], this.scopeName(block), error);
    }
    if (block.type === 'ruler_if') this.restrict(block, 'CONDITION', rulerLambdas['IF'], this.scopeName(block), error);
    if (block.type === 'ruler_if' || block.type === 'ruler_conditional') expect('CONDITION', isBoolean, 'Boolean');
    if (block.type === 'ruler_logic_operation') {
      expect('LEFT', isBoolean, 'Boolean');
      expect('RIGHT', isBoolean, 'Boolean');
    }
    if (block.type === 'ruler_logic_not') expect('VALUE', isBoolean, 'Boolean');
    if (block.type === 'ruler_arithmetic') {
      if (block.getInputTargetBlock('LEFT') && block.getInputTargetBlock('RIGHT') && isUnknown(this.infer(block)))
        error('The numeric operands are incompatible (for example decimal and double).');
    }
    if (block.type === 'ruler_comparison' && block.getInputTargetBlock('LEFT') && block.getInputTargetBlock('RIGHT') && !this.comparable(input('LEFT'), input('RIGHT'), String(block.getFieldValue('OPERATOR'))))
      error('The operands are not compatible with the selected comparison.');
    if (block.type === 'ruler_conditional' && block.getInputTargetBlock('TRUE_VALUE') && block.getInputTargetBlock('FALSE_VALUE') && isUnknown(this.infer(block)))
      error('The two conditional branches must have compatible types.');
    if (block.type === 'ruler_error') expect('MESSAGE', type => isType(type, RulesType.String), 'String');
    if (ruleBlocks.get(block.type)?.methods) {
      expect('COLLECTION', type => this.isCollection(type), 'a typed collection');
      expect('PREDICATE', isBoolean, 'Boolean');
      const element = this.elementType(input('COLLECTION'));
      if (block.type === 'ruler_collection_contains') expect('VALUE', type => canAssign(type, element), this.describe(element));
      if (block.type === 'ruler_collection_element_at') expect('INDEX', type => canAssign(type, intType), 'Int32');
      if (block.type === 'ruler_collection_skip_take') expect('COUNT', type => canAssign(type, intType), 'Int32');
      if (block.type.startsWith('ruler_collection_aggregate') && !isUnknown(element) && isUnknown(this.infer(block)))
        error('Sum/Average require Int32, Int64, Single, Double or Decimal values; Min/Max also accept supported ordered types.');
    }
    const rule = this.owningRule(block);
    const fieldBlock = rule?.getInputTargetBlock('FIELD');
    const field = fieldBlock && this.reference(fieldBlock);
    if (rule && field) {
      const type = field.type;
      const scope = this.scopeName(rule);
      if (block.type === 'ruler_max_length') {
        if (!isType(type, RulesType.String)) error('MAXLENGTH requires a String target.');
        const value = Number(block.getFieldValue('VALUE'));
        if (!Number.isInteger(value) || value < 1 || value > 4294967295) error('MAXLENGTH must be between 1 and UInt32.MaxValue.');
      }
      if (block.type === 'ruler_regex') {
        if (!isType(type, RulesType.String)) error('REGEX requires a String target.');
        const pattern = block.getInputTargetBlock('PATTERN');
        if (pattern && pattern.type !== 'ruler_string') error('REGEX takes a string literal in the current RuLeR API, not a runtime expression.');
      }
      if (block.type === 'ruler_set_value') {
        if (!field.canWrite) error('SET_VALUE requires a writable target property.');
        expect('VALUE', value => this.assignable(value, type), this.describe(type));
        this.restrict(block, 'VALUE', rulerLambdas['SET_VALUE'], scope, error);
      }
      if (['ruler_min', 'ruler_max', 'ruler_range'].includes(block.type)) {
        if (!isOrdered(type)) error('Range validation requires an ordered target type.');
        for (const name of block.type === 'ruler_range' ? ['MIN', 'MAX'] : ['VALUE'])
          expect(name, value => this.assignable(value, type), this.describe(type));
      }
      if (block.type === 'ruler_min') this.restrict(block, 'VALUE', rulerLambdas['MIN'], scope, error);
      if (block.type === 'ruler_max') this.restrict(block, 'VALUE', rulerLambdas['MAX'], scope, error);
      if (block.type === 'ruler_range') {
        this.restrict(block, 'MIN', rulerLambdas['RANGE_MINIMUM'], scope, error);
        this.restrict(block, 'MAX', rulerLambdas['RANGE_MAXIMUM'], scope, error, this.dependencies(block.getInputTargetBlock('MIN')).length);
      }
      if (block.type === 'ruler_compare_validation') {
        expect('VALUE', value => this.comparable(type, value, String(block.getFieldValue('OPERATOR'))), 'comparable to ' + this.describe(type));
        this.restrict(block, 'VALUE', rulerLambdas['COMPARE'], scope, error);
      }
      if (block.type === 'ruler_list') {
        const source = input('VALUE'), element = this.elementType(source);
        if (block.getInputTargetBlock('VALUE') && !isType(source, RulesType.RulerList) &&
          !isType(element, RulesType.RulerListItem) && !isType(element, RulesType.RulerListItemBase))
          error('LIST requires a RuLeR List or a sequence of ListItem values.');
        this.restrict(block, 'VALUE', rulerLambdas['LIST'], scope, error);
      }
    }
    const assign = (name: string, type: InferredType) => {
      if (block.getInputTargetBlock(name) && !this.assignable(input(name), type)) error(`${name} is not assignable to ${this.describe(type)}.`);
    };
    if (block.type === 'ruler_char' && String(block.getFieldValue('VALUE') ?? '').length !== 1) error('A Char literal must contain exactly one UTF-16 code unit.');
    if (['ruler_convert', 'ruler_array', 'ruler_object', 'ruler_collection_cast'].includes(block.type)) {
      const type = selectedType(block.getFieldValue('TYPE'));
      if (!type || !selectableTypes(this.metadata).some(candidate => sameType(candidate, type))) error('Select an available CLR type.');
    }
    if (block.type === 'ruler_call') {
      const operation = operationById.get(String(block.getFieldValue('OPERATION')));
      if (!operation) {
        error('Select a whitelisted operation.');
      } else {
        if ([RuleDispatch.Instance, RuleDispatch.Member].includes(operation.kind)) assign('TARGET', typeRef(operation.owner, operation.owner === RulesType.String));
        operation.parameters.forEach((parameter, i) => assign(`ARG_${i}`, withNullable(parameter.type, isType(parameter.type, RulesType.Object) || isType(parameter.type, RulesType.String))));
      }
    }
    if (block.type === 'ruler_external_call') {
      const found = this.externalMethod(block);
      if (!found) {
        error('The external method is not in the dependency catalogue.');
      } else {
        if (Number(block.getFieldValue('ARG_COUNT')) !== found.method.parameters.length) error('The argument count must match the external method signature.');
        found.method.parameters.forEach((parameter, i) => assign(`ARG_${i}`, parameter.type));
      }
    }
    if (block.type === 'ruler_member' && !this.members(input('TARGET')).some(member => member.name === block.getFieldValue('MEMBER')))
      error('Select an existing member of the target type.');
    if (block.type === 'ruler_convert') {
      const from = input('VALUE'), to = selectedType(block.getFieldValue('TYPE'));
      if (!isUnknown(from) && to && !rulerSupport.conversion(from, to)) error('RuLeR.Web cannot translate this conversion.');
    }
    if (['ruler_array', 'ruler_object', 'ruler_new_list'].includes(block.type)) {
      const count = Number(block.getFieldValue('COUNT'));
      if (!Number.isInteger(count) || count < 0 || count > 32) error('Count must be between 0 and 32.');
      const type = block.type === 'ruler_new_list' ? listItemType : selectedType(block.getFieldValue('TYPE'));
      if (block.type === 'ruler_object' && type?.isNullable) error('An object initializer requires a non-nullable constructed type.');
      const members = this.members(type), used = new Set<string>();
      if (block.type === 'ruler_object' && !canConstruct(this.metadata, type)) error('Object initialization requires a public parameterless constructor.');
      (dynamicInputs.get(block.type)?.(block) ?? []).forEach((slot, i) => {
        if (block.type !== 'ruler_object') {
          assign(slot, type);
        } else {
          const name = String(block.getFieldValue(`MEMBER_${i}`)), member = members.find(m => m.name === name && m.canWrite);
          if (!member || used.has(name)) error('Initializer members must be writable, existing and unique.');
          else assign(slot, member.type);
          used.add(name);
        }
      });
    }
    if (block.type === 'ruler_list_item') {
      assign('VALUE', stringType);
      assign('TEXT', stringType);
      const text = block.getInputTargetBlock('TEXT');
      if (text && text.type !== 'ruler_resource') error('The text of a ListItem must be a resource.');
    }
    if (block.type === 'ruler_index') {
      assign('INDEX', intType);
      const target = input('COLLECTION');
      if (!isUnknown(target) && !rulerSupport.indexedCollection(target)) error('Only List<T> can be indexed; use ElementAt for other collections.');
    }
    if (block.type === 'ruler_binary' && isUnknown(this.infer(block))) error('The operands are incompatible with this operator.');
    if (block.type === 'ruler_collection_set') {
      const element = this.elementType(input('COLLECTION')), other = this.elementType(input('OTHER'));
      const same = !!element && !!other && sameType(other, element) && (!other.isNullable === !element.isNullable || isType(other, RulesType.String) || isObjectType(this.metadata, other));
      if (!same && !(isType(other, RulesType.RulerListItem) && isType(element, RulesType.RulerListItemBase))) error('Both sequences must have compatible element types.');
    }
    if (block.type === 'ruler_collection_fold') {
      const names = [String(block.getFieldValue('ACCUMULATOR')), String(block.getFieldValue('VARIABLE'))];
      for (const name of names)
        if (!isIdentifier(name) || this.bindings(block).some(binding => binding.name === name)) error('Aggregate parameter names must be valid and must not shadow an outer binding.');
      if (names[0] === names[1]) error('Aggregate parameters must have distinct names.');
      const acc = block.getFieldValue('MODE') === 'SEEDLESS' ? this.elementType(input('COLLECTION')) : input('SEED');
      assign('REDUCER', acc);
      if (block.getFieldValue('MODE') === 'RESULT') {
        const name = String(block.getFieldValue('RESULT_VARIABLE'));
        if (!isIdentifier(name) || this.bindings(block).some(b => b.name === name)) error('Invalid Aggregate result parameter.');
      }
    }
    return issues;
  }

  private comparable(left: InferredType, right: InferredType, operator: string): boolean {
    if (isUnknown(left) || isUnknown(right)) return false;
    if (equalityOperators.includes(operator)) {
      if (left === nullType) return right === nullType || !!right.isNullable;
      if (right === nullType) return !!left.isNullable;
      return !isUnknown(isNumeric(left) && isNumeric(right) ? numericResult(left, right) : commonType(left, right));
    }
    return isOrdered(left) && isOrdered(right) && !isUnknown(isNumeric(left) && isNumeric(right) ? numericResult(left, right) : commonType(left, right));
  }

  private owningRule(block: RuleBlock): RuleBlock | undefined {
    const owner = statementContainer(block);
    return owner?.type === 'ruler_rule' ? owner : undefined;
  }
}
