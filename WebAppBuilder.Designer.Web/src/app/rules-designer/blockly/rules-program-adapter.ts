import { CallRuleExpression, LambdaRuleExpression, RuleDispatch, RuleExpression, RuleMethodReference, RuleOperation, RuleStatement, RuleUnaryOperator, RulesProgram, RulesTypeReference } from '../../rules/rules-program';
import { RuleBlock, RulesDiagnostic, RulesSemantics } from '../rules-semantics';
import { InferredType, isType, normalize, RulesModel, RulesType, typeKey } from '../rules-types';
import { readSerializedWorkspace } from '../rules-serialization';
import { validateRulesStructure } from '../rules-structure';
import { expressionOperations, listItemsType, listItemType, listType, operationById, selectedType } from '../expression-operations';
import { blockFields, blockInputs, dynamicInputs, RuleBlockKind, ruleBlocks } from '../rule-blocks';

export interface RulesProgramResult {
  program?: RulesProgram;
  diagnostics: RulesDiagnostic[];
}

type RuleNode = RuleStatement | RuleOperation | RuleExpression;

const literals: Partial<Record<RulesType, string>> = { [RulesType.String]: 'ruler_string', [RulesType.Char]: 'ruler_char', [RulesType.Boolean]: 'ruler_boolean' };
const binary = { OPERATOR: 'operator', LEFT: 'left', RIGHT: 'right' };
const discriminators: Partial<Record<RuleBlockKind, string>> = { [RuleBlockKind.Statement]: 'statementType', [RuleBlockKind.Operation]: 'ruleType', [RuleBlockKind.Expression]: 'expressionType' };

const shapes: Record<string, [kind: string, properties: Record<string, string>]> = {
  ruler_rule: ['fieldRule', { FIELD: 'field', BODY: 'operations' }],
  ruler_if: ['if', { CONDITION: 'condition', DO: 'then', ELSE: 'else' }],
  ruler_foreach: ['forEach', { VARIABLE: 'variable', COLLECTION: 'collection', DO: 'body' }],
  ruler_access: ['access', { VALUE: 'access', MESSAGE: 'message' }],
  ruler_max_length: ['maxLength', { VALUE: 'length', MESSAGE: 'message' }],
  ruler_regex: ['regex', { PATTERN: 'pattern', MESSAGE: 'message' }],
  ruler_compare_validation: ['compare', { OPERATOR: 'operator', VALUE: 'value', MESSAGE: 'message' }],
  ruler_min: ['min', { VALUE: 'value', MESSAGE: 'message' }],
  ruler_max: ['max', { VALUE: 'value', MESSAGE: 'message' }],
  ruler_range: ['range', { MIN: 'minimum', MAX: 'maximum', MESSAGE: 'message' }],
  ruler_list: ['list', { VALUE: 'value' }],
  ruler_set_value: ['setValue', { VALUE: 'value' }],
  ruler_comparison: ['binary', binary],
  ruler_logic_operation: ['binary', binary],
  ruler_arithmetic: ['binary', binary],
  ruler_binary: ['binary', binary],
  ruler_conditional: ['conditional', { CONDITION: 'condition', TRUE_VALUE: 'whenTrue', FALSE_VALUE: 'whenFalse' }],
  ruler_member: ['member', { TARGET: 'target', MEMBER: 'name' }],
  ruler_index: ['index', { COLLECTION: 'target', INDEX: 'index' }]
};

export function createRulesProgram(workspace: Record<string, unknown>, metadata: RulesModel): RulesProgramResult {
  try {
    const graph = readSerializedWorkspace(workspace);
    const semantics = new RulesSemantics(metadata);
    const diagnostics = [
      ...validateRulesStructure(graph.blocks),
      ...graph.blocks.flatMap(block => semantics.validate(block))
    ];
    for (const block of graph.blocks) {
      const disabled = block.state['enabled'] === false ||
        Array.isArray(block.state['disabledReasons']) && block.state['disabledReasons'].length > 0;
      if (disabled) {
        diagnostics.push({
          severity: 'error',
          blockId: block.id,
          message: 'Disabled blocks cannot be saved as rules.'
        });
      }
    }
    if (diagnostics.some(diagnostic => diagnostic.severity === 'error'))
      return { diagnostics };
    const program: RulesProgram = {
      statements: readChain(graph.roots[0].getInputTargetBlock('BODY'))
    };
    return {
      program,
      diagnostics
    };

    function readChain(first: RuleBlock | null): any[] {
      const nodes = [];
      for (let block = first; block; block = block.getNextBlock()) {
        nodes.push(block.type === 'ruler_error' ? {
          statementType: 'error',
          message: readExpression(block.getInputTargetBlock('MESSAGE')!),
          fields: dynamic(block)
        } : shaped(block));
      }
      return nodes;
    }

    function shaped(block: RuleBlock, typed: object = {}): any {
      const [kind, properties] = shapes[block.type];
      const node: Record<string, unknown> = { [discriminators[ruleBlocks.get(block.type)!.kind]!]: kind, ...typed };
      const fields = blockFields(block.type).map(field => field.name);
      const bodies = blockInputs(block.type, 'input_statement');
      for (const [name, property] of Object.entries(properties)) {
        const child = block.getInputTargetBlock(name);
        if (fields.includes(name))
          node[property] = block.getFieldValue(name);
        else if (bodies.includes(name))
          node[property] = readChain(child);
        else if (child)
          node[property] = readExpression(child);
      }
      return node;
    }

    function dynamic(block: RuleBlock): RuleExpression[] {
      return (dynamicInputs.get(block.type)?.(block, semantics) ?? []).map(name => readExpression(block.getInputTargetBlock(name)!));
    }

    function readExpression(block: RuleBlock): RuleExpression {
      if (block.type === 'ruler_null') {
        return {
          expressionType: 'constant',
          value: null
        };
      }
      const resultType = normalizeType(semantics.infer(block));
      const field = (name: string) => String(block.getFieldValue(name) ?? '');
      const input = (name: string) => readExpression(block.getInputTargetBlock(name)!);
      const call = (method: RuleMethodReference, target: RuleExpression | null, args: RuleExpression[]): CallRuleExpression => ({ expressionType: 'call', resultType, method, target, arguments: args });
      switch (block.type) {
        case 'ruler_model_property':
          return {
            expressionType: 'reference',
            resultType,
            variable: field('ROOT'),
            path: field('PROPERTY') === '__self__' ? [] : field('PROPERTY').split('.')
          };
        case 'ruler_string':
        case 'ruler_char':
        case 'ruler_number':
        case 'ruler_boolean':
          return {
            expressionType: 'constant',
            resultType,
            value: field('VALUE')
          };
        case 'ruler_enum':
          return {
            expressionType: 'enum',
            resultType,
            member: field('VALUE')
          };
        case 'ruler_resource': {
          const key = semantics.resourceKey(block);
          if (!key)
            throw new Error('The resource is not attached to the rules.');
          return {
            expressionType: 'resource',
            resultType,
            key,
            text: field('TEXT').trim()
          };
        }
        case 'ruler_logic_not':
          return {
            expressionType: 'unary',
            resultType,
            operator: RuleUnaryOperator.Not,
            operand: input('VALUE')
          };
        case 'ruler_convert':
          return {
            expressionType: 'convert',
            resultType,
            operand: input('VALUE')
          };
        case 'ruler_array':
          return {
            expressionType: 'array',
            resultType,
            elementType: normalizeType(selectedType(field('TYPE'))),
            items: dynamic(block)
          };
        case 'ruler_object':
          return {
            expressionType: 'object',
            resultType,
            members: dynamic(block).map((value, index) => ({ name: field('MEMBER_' + index), value }))
          };
        case 'ruler_new_list':
          return {
            expressionType: 'object',
            resultType,
            members: [{
              name: 'Items',
              value: {
                expressionType: 'array',
                resultType: listItemsType,
                elementType: listItemType,
                items: dynamic(block)
              }
            }]
          };
        case 'ruler_list_item':
          return {
            expressionType: 'object',
            resultType,
            members: [{
              name: 'Value',
              value: input('VALUE')
            }, {
              name: 'Text',
              value: input('TEXT')
            }]
          };
        case 'ruler_call': {
          const operation = operationById.get(field('OPERATION'))!;
          const args = dynamic(block);
          const target = [RuleDispatch.Instance, RuleDispatch.Member].includes(operation.kind) ? args.shift()! : null;
          return call({
            declaringType: operation.owner,
            name: operation.name,
            dispatch: operation.kind,
            parameterTypes: operation.parameters.map(parameter => parameter.type),
            typeArguments: []
          }, target, args);
        }
        case 'ruler_external_call': {
          const { dependency, method } = semantics.externalMethod(block)!;
          return call({
            name: method.name,
            dispatch: RuleDispatch.External,
            parameterTypes: method.parameters.map(parameter => normalizeType(parameter.type)),
            typeArguments: [],
            dependency: dependency.name
          }, null, dynamic(block));
        }
        default:
          return shapes[block.type] ? shaped(block, { resultType }) : sequenceCall();
      }

      function sequenceCall(): CallRuleExpression {
        const [collection, ...rest] = blockInputs(block.type);
        const elementType = normalizeType(semantics.elementType(semantics.infer(block.getInputTargetBlock(collection))));
        const lambda = (body: string, ...parameters: [string, RulesTypeReference][]): LambdaRuleExpression => ({
          expressionType: 'lambda',
          parameters: parameters.map(([name, type]) => ({ name: field(name), type })),
          body: input(body)
        });
        const iterates = blockFields(block.type).some(argument => argument.name === 'VARIABLE');
        const seed = block.getInputTargetBlock('SEED');
        const accumulatorType = seed ? normalizeType(semantics.infer(seed)) : elementType;
        const args = block.type !== 'ruler_collection_fold' ? rest.map(name => iterates ? lambda(name, ['VARIABLE', elementType]) : input(name)) : [
          ...(seed ? [readExpression(seed)] : []),
          lambda('REDUCER', ['ACCUMULATOR', accumulatorType], ['VARIABLE', elementType]),
          ...(block.getInputTargetBlock('RESULT') ? [lambda('RESULT', ['RESULT_VARIABLE', accumulatorType])] : [])
        ];
        return call({
          declaringType: RulesType.Enumerable,
          name: field('METHOD') || ruleBlocks.get(block.type)!.methods![0],
          dispatch: RuleDispatch.Sequence,
          parameterTypes: [],
          typeArguments: block.getFieldValue('TYPE') ? [normalizeType(selectedType(field('TYPE')))] : []
        }, input(collection), args);
      }
    }
  } catch (error) {
    return {
      diagnostics: [{
        severity: 'error',
        message: error instanceof Error ? error.message : String(error)
      }]
    };
  }

  function normalizeType(type: InferredType): RulesTypeReference {
    if (!type)
      throw new Error('The expression has no type.');
    return normalize(type);
  }
}

interface SerializedBlock {
  type: string;
  fields?: Record<string, unknown>;
  inputs?: Record<string, {
    block: SerializedBlock;
  }>;
  next?: {
    block: SerializedBlock;
  };
  x?: number;
  y?: number;
}

export function createBlocklyWorkspace(program: RulesProgram, metadata: RulesModel): Record<string, unknown> {
  if (!Array.isArray(program.statements))
    throw new Error('Unsupported rules program.');
  const root = block('ruler_rules', {}, { BODY: chain(program.statements) });
  root.x = 40;
  root.y = 40;
  return {
    blocks: {
      languageVersion: 0,
      blocks: [root]
    }
  };

  function write(value: RuleNode): SerializedBlock {
    if ('statementType' in value)
      return value.statementType === 'error' ? block('ruler_error', { TARGET_COUNT: value.fields.length }, {
        MESSAGE: write(value.message),
        ...numbered('FIELD_', value.fields)
      }) : shaped(value, value.statementType);
    if ('ruleType' in value)
      return shaped(value, value.ruleType);
    switch (value.expressionType) {
      case 'reference': return block('ruler_model_property', {
        ROOT: value.variable,
        PROPERTY: value.path.length ? value.path.join('.') : '__self__'
      });
      case 'constant': return value.resultType ? block(literals[value.resultType.type] ?? 'ruler_number', { VALUE: value.value }) : block('ruler_null');
      case 'enum': return block('ruler_enum', {
        TYPE: value.resultType.name,
        VALUE: value.member
      });
      case 'resource': return block('ruler_resource', { TEXT: value.text });
      case 'unary': return block('ruler_logic_not', {}, { VALUE: write(value.operand) });
      case 'convert': return block('ruler_convert', { TYPE: typeKey(value.resultType) }, { VALUE: write(value.operand) });
      case 'array': return block('ruler_array', {
        TYPE: typeKey(value.elementType),
        COUNT: value.items.length
      }, numbered('ITEM_', value.items));
      case 'object': return object(value);
      case 'call': return call(value);
      case 'lambda': throw new Error('A lambda must belong to a sequence operation.');
      default: return shaped(value, value.expressionType);
    }
  }

  function shaped(value: RuleNode, nodeKind: string): SerializedBlock {
    const node: Record<string, unknown> = { ...value };
    const found = Object.entries(shapes).find(([type, [kind, properties]]) => kind === nodeKind &&
      blockFields(type).every(field => !field.options || field.options.some(option => option[1] === node[properties[String(field.name)]])));
    if (!found)
      throw new Error('Unsupported rule expression.');
    const [type, [, properties]] = found;
    const names = blockFields(type).map(field => field.name);
    const bodies = blockInputs(type, 'input_statement');
    const fields: Record<string, unknown> = {};
    const inputs: Record<string, SerializedBlock | undefined> = {};
    for (const [name, property] of Object.entries(properties)) {
      const part = node[property];
      if (names.includes(name))
        fields[name] = part;
      else if (bodies.includes(name))
        inputs[name] = chain(part as RuleNode[]);
      else if (part)
        inputs[name] = write(part as RuleExpression);
    }
    return block(type, fields, inputs);
  }

  function object(creation: Extract<RuleExpression, {
    expressionType: 'object';
  }>): SerializedBlock {
    const items = creation.members[0]?.value;
    if (typeKey(creation.resultType) === typeKey(listType) && creation.members.length === 1 && creation.members[0].name === 'Items' &&
      items?.expressionType === 'array' && typeKey(items.resultType) === typeKey(listItemsType) && typeKey(items.elementType) === typeKey(listItemType))
      return block('ruler_new_list', { COUNT: items.items.length }, numbered('ITEM_', items.items));
    if (isType(creation.resultType, RulesType.RulerListItem) && creation.members.length === 2 &&
      creation.members.some(member => member.name === 'Value') && creation.members.some(member => member.name === 'Text'))
      return block('ruler_list_item', {}, Object.fromEntries(creation.members.map(member => [member.name.toUpperCase(), member.name === 'Text' ? text(member.value) : write(member.value)])));
    const fields: Record<string, unknown> = {
      TYPE: typeKey(creation.resultType),
      COUNT: creation.members.length
    };
    creation.members.forEach((member, index) => fields['MEMBER_' + index] = member.name);
    return block('ruler_object', fields, numbered('VALUE_', creation.members.map(member => member.value)));
  }

  function text(value: RuleExpression): SerializedBlock {
    return value.expressionType === 'constant' && value.resultType && isType(value.resultType, RulesType.String) ? block('ruler_resource', { TEXT: value.value }) : write(value);
  }

  function call(value: CallRuleExpression): SerializedBlock {
    const method = value.method;
    const args = value.arguments;
    if (method.dispatch === RuleDispatch.Sequence)
      return sequenceCall(value);
    if (method.dispatch === RuleDispatch.External) {
      const dependency = metadata.externalDependencies.find(dependency => dependency.name === method.dependency);
      const external = dependency?.methods.find(candidate => candidate.name === method.name &&
        sameTypes(candidate.parameters.map(parameter => parameter.type), method.parameterTypes));
      if (!external)
        throw new Error('The external method is absent from metadata.');
      return block('ruler_external_call', {
        METHOD: external.id,
        ARG_COUNT: args.length
      }, numbered('ARG_', args));
    }
    const operation = expressionOperations.find(operation => operation.owner === method.declaringType &&
      operation.name === method.name && operation.kind === method.dispatch &&
      sameTypes(operation.parameters.map(parameter => parameter.type), method.parameterTypes));
    if (!operation)
      throw new Error('The method is absent from the operation catalogue.');
    return block('ruler_call', { OPERATION: operation.id }, {
      ...numbered('ARG_', args),
      TARGET: value.target ? write(value.target) : undefined
    });
  }

  function sequenceCall(value: CallRuleExpression): SerializedBlock {
    const { name, typeArguments } = value.method;
    const args = value.arguments;
    if (!value.target)
      throw new Error('A sequence expression is required.');
    const collection = write(value.target);
    if (name === 'Aggregate') {
      const reducer = requireLambda(args[args.length > 1 ? 1 : 0], 2);
      const result = args.length > 2 ? requireLambda(args[2], 1) : undefined;
      return block('ruler_collection_fold', {
        MODE: ['SEEDLESS', 'SEEDED', 'RESULT'][args.length - 1],
        ACCUMULATOR: reducer.parameters[0].name,
        VARIABLE: reducer.parameters[1].name,
        RESULT_VARIABLE: result?.parameters[0].name ?? 'result'
      }, {
        COLLECTION: collection,
        REDUCER: write(reducer.body),
        SEED: args.length > 1 ? write(args[0]) : undefined,
        RESULT: result && write(result.body)
      });
    }
    const found = [...ruleBlocks].find(([type, definition]) => definition.methods?.includes(name) && blockInputs(type).length === args.length + 1);
    if (!found)
      throw new Error('Unsupported sequence method: ' + name);
    const [type, definition] = found;
    const [target, ...rest] = blockInputs(type);
    const iterates = blockFields(type).some(field => field.name === 'VARIABLE');
    const fields: Record<string, unknown> = definition.methods!.length > 1 ? { METHOD: name } : {};
    const inputs: Record<string, SerializedBlock> = { [target]: collection };
    if (typeArguments.length)
      fields['TYPE'] = typeKey(typeArguments[0]);
    rest.forEach((input, index) => {
      const lambda = iterates ? requireLambda(args[index], 1) : undefined;
      if (lambda)
        fields['VARIABLE'] = lambda.parameters[0].name;
      inputs[input] = write(lambda ? lambda.body : args[index]);
    });
    return block(type, fields, inputs);
  }

  function numbered(prefix: string, values: RuleExpression[]): Record<string, SerializedBlock> {
    return Object.fromEntries(values.map((value, index) => [prefix + index, write(value)]));
  }

  function sameTypes(left: RulesTypeReference[], right: RulesTypeReference[]): boolean {
    return left.length === right.length && left.every((type, index) => typeKey(type) === typeKey(right[index]));
  }

  function requireLambda(expression: RuleExpression | undefined, count: number): LambdaRuleExpression {
    if (expression?.expressionType !== 'lambda' || expression.parameters.length !== count)
      throw new Error('Unexpected lambda parameter count.');
    return expression;
  }

  function block(type: string, fields: Record<string, unknown> = {}, inputs: Record<string, SerializedBlock | undefined> = {}): SerializedBlock {
    const result: SerializedBlock = { type };
    if (Object.keys(fields).length)
      result.fields = fields;
    const connected = Object.entries(inputs).filter((entry): entry is [
      string,
      SerializedBlock
    ] => entry[1] !== undefined);
    if (connected.length)
      result.inputs = Object.fromEntries(connected.map(([name, child]) => [name, { block: child }]));
    return result;
  }

  function chain(nodes: RuleNode[]): SerializedBlock | undefined {
    const blocks = nodes.map(write);
    for (let index = 0; index + 1 < blocks.length; index++) {
      blocks[index].next = { block: blocks[index + 1] };
    }
    return blocks[0];
  }
}
