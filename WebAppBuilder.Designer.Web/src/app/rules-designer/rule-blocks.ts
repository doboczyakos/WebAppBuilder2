import { CompareOperator, RuleAccess, RuleBinaryOperator, RuleDispatch } from '../rules/rules-program';
import { expressionOperations, operationById } from './expression-operations';
import type { RuleBlock, RulesSemantics } from './rules-semantics';

export enum RuleBlockKind {
  Root,
  Statement,
  Operation,
  Expression
}

export interface RuleBlockArgument {
  type: string;
  name?: string;
  check?: string;
  options?: [string, string][];
  min?: number;
  max?: number;
  [option: string]: unknown;
}

export interface RuleBlockDefinition {
  kind: RuleBlockKind;
  colour: number;
  message0: string;
  args0: RuleBlockArgument[];
  label?: string;
  methods?: string[];
  [option: string]: unknown;
}

export interface RuleCategory {
  name: string;
  colour: number;
  blocks?: Record<string, RuleBlockDefinition>;
  operations?: string[];
}

type Part = string | RuleBlockArgument | (string | RuleBlockArgument)[];

export const checks = { expression: 'RuleExpression', field: 'FieldReference', resource: 'RulerResource' };

const rootStatement = 'RulerRootStatement';
const nestedStatement = 'RulerNestedStatement';
const ruleStatement = 'RulerRuleStatement';
const hue = { structure: 210, rule: 20, model: 265, logic: 120, value: 45, text: 160, collection: 290 };
const aggregates = ['Sum', 'Min', 'Max', 'Average'];
const { Equal, NotEqual, LessThan, LessThanOrEqual, GreaterThan, GreaterThanOrEqual, And, Or, Add, Subtract, Multiply, Divide, Modulo, Coalesce, BitAnd, BitOr, Xor, ShiftLeft, ShiftRight } = RuleBinaryOperator;

const symbols: Record<string, string> = {
  [Equal]: '==', [NotEqual]: '!=', [LessThan]: '<', [LessThanOrEqual]: '<=', [GreaterThan]: '>', [GreaterThanOrEqual]: '>=',
  [CompareOperator.LessThanEqual]: '<=', [CompareOperator.GreaterThanEqual]: '>=',
  [And]: 'and', [Or]: 'or', [Add]: '+', [Subtract]: '-', [Multiply]: '*', [Divide]: '/', [Modulo]: '%',
  [Coalesce]: '??', [BitAnd]: '&', [BitOr]: '|', [Xor]: '^', [ShiftLeft]: '<<', [ShiftRight]: '>>',
  SEEDLESS: 'without seed', SEEDED: 'with seed', RESULT: 'with seed and result selector'
};

const row: RuleBlockArgument = { type: 'input_dummy' };
const value = (name: string, check = checks.expression): RuleBlockArgument => ({ type: 'input_value', name, check });
const body = (name: string, check: string): RuleBlockArgument => ({ type: 'input_statement', name, check });
const text = (name: string, initial = ''): RuleBlockArgument => ({ type: 'field_input', name, text: initial });
const number = (name: string, initial: number, min: number, max: number): RuleBlockArgument => ({ type: 'field_number', name, value: initial, min, max, precision: 1 });
const label = (caption: string, name?: string): RuleBlockArgument => ({ type: 'field_label', name, text: caption, class: 'ruler-type-label' });
const options = (name: string, ...values: string[]): RuleBlockArgument => ({ type: 'field_dropdown', name, options: values.map(item => [symbols[item] ?? item, item]) });
const choice = (name: string, source: string): RuleBlockArgument => ({ type: 'ruler_choice', name, source });
const variable = (name = 'VARIABLE', initial = 'item'): RuleBlockArgument => ({ type: 'ruler_variable', name, text: initial });
const message = ['message', value('MESSAGE', checks.resource)];
const lambda = (name: string) => ['as', variable(), row, '=>', value(name)];
const count = ['count', number('COUNT', 1, 0, 32)];

function block(kind: RuleBlockKind, colour: number, parts: Part[], connections: Partial<RuleBlockDefinition> = {}): RuleBlockDefinition {
  const flat = parts.flat();
  let position = 0;
  return {
    kind,
    colour,
    message0: flat.map(part => typeof part === 'string' ? part : '%' + ++position).join(' '),
    args0: flat.filter((part): part is RuleBlockArgument => typeof part !== 'string'),
    ...connections
  };
}

function statement(title: string, ...parts: Part[]): RuleBlockDefinition {
  const anywhere = [rootStatement, nestedStatement];
  return block(RuleBlockKind.Statement, hue.structure, [title, ...parts], { label: title, previousStatement: anywhere, nextStatement: anywhere });
}

function operation(title: string, ...parts: Part[]): RuleBlockDefinition {
  return block(RuleBlockKind.Operation, hue.rule, [title, ...parts], { label: title, previousStatement: ruleStatement, nextStatement: ruleStatement });
}

function expression(colour: number, ...parts: Part[]): RuleBlockDefinition {
  return block(RuleBlockKind.Expression, colour, parts, { output: checks.expression });
}

function binary(colour: number, ...operators: string[]): RuleBlockDefinition {
  return expression(colour, value('LEFT'), options('OPERATOR', ...operators), value('RIGHT'));
}

function sequence(colour: number, methods: string[], ...parts: Part[]): RuleBlockDefinition {
  const method = methods.length > 1 ? options('METHOD', ...methods) : methods[0];
  return { ...expression(colour, method, value('COLLECTION'), ...parts), methods };
}

export const ruleToolbox: RuleCategory[] = [
  {
    name: 'Statements',
    colour: hue.structure,
    blocks: {
      ruler_rule: statement('RULE', value('FIELD', checks.field), 'do', body('BODY', ruleStatement)),
      ruler_if: statement('IF', value('CONDITION'), 'do', body('DO', nestedStatement), 'else', body('ELSE', nestedStatement)),
      ruler_foreach: statement('FOREACH', variable(), 'in', value('COLLECTION', checks.field), 'do', body('DO', nestedStatement)),
      ruler_error: {
        ...statement('ERROR', 'message', value('MESSAGE'), 'targets', number('TARGET_COUNT', 1, 1, 32)),
        previousStatement: nestedStatement,
        nextStatement: nestedStatement
      }
    }
  },
  {
    name: 'Rules',
    colour: hue.rule,
    blocks: {
      ruler_access: operation('ACCESS', options('VALUE', ...Object.values(RuleAccess))),
      ruler_list: operation('LIST', value('VALUE')),
      ruler_set_value: operation('SET_VALUE', value('VALUE')),
      ruler_max_length: operation('MAXLENGTH', number('VALUE', 100, 1, 4294967295), row, message),
      ruler_regex: operation('REGEX', value('PATTERN'), message),
      ruler_compare_validation: operation('COMPARE', options('OPERATOR', ...Object.values(CompareOperator)), value('VALUE'), message),
      ruler_min: operation('MIN', value('VALUE'), message),
      ruler_max: operation('MAX', value('VALUE'), message),
      ruler_range: operation('RANGE', 'from', value('MIN'), 'to', value('MAX'), message),
      ruler_resource: {
        ...expression(hue.value, 'resource', label('', 'KEY'), row, { type: 'field_label_serializable', name: 'TEXT', text: '' }),
        output: [checks.expression, checks.resource]
      }
    }
  },
  {
    name: 'Model',
    colour: hue.model,
    blocks: {
      ruler_model_property: {
        ...expression(hue.model, 'FIELD', choice('ROOT', 'bindings'), '.', choice('PROPERTY', 'paths')),
        output: [checks.expression, checks.field],
        tooltip: 'Choose an in-scope model/iterator and a metadata property path. Missing references are kept and diagnosed, not silently replaced.'
      }
    }
  },
  {
    name: 'Literals',
    colour: hue.value,
    blocks: {
      ruler_number: {
        ...expression(hue.value, 'number', text('VALUE', '0'), label('int', 'TYPE')),
        tooltip: 'The literal takes the type its place expects: the rule field, the other operand or the parameter.'
      },
      ruler_string: expression(hue.value, 'text', text('VALUE')),
      ruler_char: expression(hue.model, 'char', text('VALUE', 'a')),
      ruler_boolean: expression(hue.logic, options('VALUE', 'true', 'false')),
      ruler_null: expression(hue.value, 'null'),
      ruler_enum: expression(hue.value, 'enum', choice('TYPE', 'enums'), choice('VALUE', 'enumValues'))
    }
  },
  {
    name: 'Operators',
    colour: hue.logic,
    blocks: {
      ruler_comparison: { ...binary(hue.logic, Equal, NotEqual, LessThan, LessThanOrEqual, GreaterThan, GreaterThanOrEqual), inputsInline: true },
      ruler_logic_operation: { ...binary(hue.logic, And, Or), inputsInline: true },
      ruler_logic_not: expression(hue.logic, 'not', value('VALUE')),
      ruler_arithmetic: { ...binary(hue.logic, Add, Subtract, Multiply, Divide, Modulo), inputsInline: true },
      ruler_binary: binary(hue.model, Coalesce, BitAnd, BitOr, Xor, ShiftLeft, ShiftRight),
      ruler_conditional: expression(hue.logic, 'if', value('CONDITION'), 'then', value('TRUE_VALUE'), 'else', value('FALSE_VALUE')),
      ruler_convert: expression(hue.model, 'convert to', choice('TYPE', 'nullableTypes'), value('VALUE')),
      ruler_member: expression(hue.model, 'member', choice('MEMBER', 'members'), row, 'of', value('TARGET'))
    }
  },
  { name: 'String', colour: hue.text, operations: ['Text'] },
  { name: 'Math', colour: hue.text, operations: ['Numbers', 'Math'] },
  { name: 'Date and time', colour: hue.text, operations: ['DateTime', 'DateTimeOffset', 'TimeSpan'] },
  { name: 'Guid', colour: hue.text, operations: ['Guid'] },
  {
    name: 'Collections',
    colour: hue.collection,
    blocks: {
      ruler_collection_any: sequence(hue.collection, ['Any']),
      ruler_collection_any_where: sequence(hue.collection, ['Any'], lambda('PREDICATE')),
      ruler_collection_all: sequence(hue.collection, ['All'], lambda('PREDICATE')),
      ruler_collection_count: sequence(hue.collection, ['Count']),
      ruler_collection_count_where: sequence(hue.collection, ['Count'], lambda('PREDICATE')),
      ruler_collection_contains: sequence(hue.collection, ['Contains'], 'value', value('VALUE')),
      ruler_collection_first_last: sequence(hue.collection, ['First', 'Last']),
      ruler_collection_first_last_where: sequence(hue.collection, ['First', 'Last'], lambda('PREDICATE')),
      ruler_collection_where: sequence(hue.collection, ['Where'], lambda('PREDICATE')),
      ruler_collection_select: sequence(hue.collection, ['Select'], lambda('SELECTOR')),
      ruler_collection_element_at: sequence(hue.collection, ['ElementAt'], 'index', value('INDEX')),
      ruler_collection_skip_take: sequence(hue.collection, ['Skip', 'Take'], 'count', value('COUNT')),
      ruler_collection_aggregate: sequence(hue.collection, aggregates),
      ruler_collection_aggregate_select: sequence(hue.collection, aggregates, lambda('SELECTOR')),
      ruler_collection_materialize: sequence(hue.collection, ['ToArray', 'ToList']),
      ruler_collection_set: sequence(hue.model, ['Concat', 'Except', 'Intersect', 'Union', 'SequenceEqual'], 'other', value('OTHER')),
      ruler_collection_cast: { ...expression(hue.model, 'Cast', choice('TYPE', 'nullableTypes'), value('COLLECTION')), methods: ['Cast'] },
      ruler_collection_skip_while: sequence(hue.model, ['SkipWhile'], lambda('PREDICATE')),
      ruler_collection_fold: {
        ...expression(hue.model, 'Aggregate', options('MODE', 'SEEDLESS', 'SEEDED', 'RESULT'), row,
          'accumulator', variable('ACCUMULATOR', 'acc'), 'item', variable(), 'result parameter', variable('RESULT_VARIABLE', 'result'), row,
          'COLLECTION', value('COLLECTION'), 'REDUCER', value('REDUCER')),
        methods: ['Aggregate']
      },
      ruler_array: expression(hue.model, 'new array of', choice('TYPE', 'nullableTypes'), row, count),
      ruler_index: expression(hue.model, 'index', value('COLLECTION'), 'at', value('INDEX')),
      ruler_object: expression(hue.model, 'new object', choice('TYPE', 'types'), row, count),
      ruler_new_list: expression(hue.model, 'new', label('List'), 'of', label('ListItem'), row, count),
      ruler_list_item: expression(hue.model, 'ListItem value', value('VALUE'), 'text', value('TEXT', checks.resource))
    }
  },
  {
    name: 'Dependencies',
    colour: hue.model,
    blocks: {
      ruler_external_call: expression(hue.model, 'external', choice('METHOD', 'externalMethods'), row, 'arguments (from signature)', number('ARG_COUNT', 0, 0, 32))
    }
  }
];

const signatures = expressionOperations.map((item): [string, string] => {
  const parameters = item.parameters.map(parameter => parameter.type.type + (parameter.type.collection ? '[]' : ''));
  return [`${item.owner}.${item.name}(${parameters.join(', ')})`, item.id];
});

export const ruleBlocks = new Map<string, RuleBlockDefinition>([
  ['ruler_rules', block(RuleBlockKind.Root, hue.structure, ['RULES', row, 'do', body('BODY', rootStatement)])],
  ['ruler_call', expression(hue.model, 'operation', { type: 'field_dropdown', name: 'OPERATION', options: signatures })],
  ...ruleToolbox.flatMap(category => Object.entries(category.blocks ?? {}))
]);

export function blockFields(type: string): RuleBlockArgument[] {
  return (ruleBlocks.get(type)?.args0 ?? []).filter(argument => argument.name && argument.type !== 'field_label' && !argument.type.startsWith('input_'));
}

export function blockInputs(type: string, kind = 'input_value'): string[] {
  return (ruleBlocks.get(type)?.args0 ?? []).flatMap(argument => argument.type === kind && argument.name ? [argument.name] : []);
}

function numbered(prefix: string, count: unknown): string[] {
  const length = Number(count ?? 0);
  return Number.isInteger(length) && length >= 0 && length <= 32 ? Array.from({ length }, (_, index) => prefix + index) : [];
}

export const dynamicInputs = new Map(Object.entries<(block: RuleBlock, semantics?: RulesSemantics) => string[]>({
  ruler_error: block => numbered('FIELD_', block.getFieldValue('TARGET_COUNT') ?? 1),
  ruler_access: block => block.getFieldValue('VALUE') === RuleAccess.Required ? ['MESSAGE'] : [],
  ruler_call: block => {
    const operation = operationById.get(String(block.getFieldValue('OPERATION')));
    const target = operation && [RuleDispatch.Instance, RuleDispatch.Member].includes(operation.kind) ? ['TARGET'] : [];
    return [...target, ...numbered('ARG_', operation?.parameters.length)];
  },
  ruler_external_call: (block, semantics) => numbered('ARG_', semantics ? semantics.externalMethod(block)?.method.parameters.length : block.getFieldValue('ARG_COUNT')),
  ruler_array: block => numbered('ITEM_', block.getFieldValue('COUNT')),
  ruler_new_list: block => numbered('ITEM_', block.getFieldValue('COUNT')),
  ruler_object: block => numbered('VALUE_', block.getFieldValue('COUNT')),
  ruler_collection_fold: block => [...(block.getFieldValue('MODE') === 'SEEDLESS' ? [] : ['SEED']), ...(block.getFieldValue('MODE') === 'RESULT' ? ['RESULT'] : [])]
}));

export function valueInputs(block: RuleBlock, semantics?: RulesSemantics): string[] {
  return [...blockInputs(block.type), ...(dynamicInputs.get(block.type)?.(block, semantics) ?? [])];
}
