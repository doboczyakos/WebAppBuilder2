export enum RulesType {
  Object = 'Object',
  String = 'String',
  Boolean = 'Boolean',
  Char = 'Char',
  Byte = 'Byte',
  SByte = 'SByte',
  Int16 = 'Int16',
  UInt16 = 'UInt16',
  Int32 = 'Int32',
  UInt32 = 'UInt32',
  Int64 = 'Int64',
  UInt64 = 'UInt64',
  Single = 'Single',
  Double = 'Double',
  Decimal = 'Decimal',
  DateTime = 'DateTime',
  DateTimeOffset = 'DateTimeOffset',
  DateOnly = 'DateOnly',
  TimeOnly = 'TimeOnly',
  TimeSpan = 'TimeSpan',
  Guid = 'Guid',
  Math = 'Math',
  Regex = 'Regex',
  Enumerable = 'Enumerable',
  RulerList = 'RulerList',
  RulerListItem = 'RulerListItem',
  RulerListItemBase = 'RulerListItemBase',
  Complex = 'Complex',
  Enum = 'Enum'
}

export enum CollectionType {
  Generic = 'Generic',
  List = 'List'
}

export interface RulesTypeReference {
  type: RulesType;
  isNullable?: boolean;
  collection?: CollectionType | null;
  isElementNullable?: boolean;
  name?: string | null;
}

export enum RuleAccess {
  Hidden = 'Hidden',
  Readonly = 'Readonly',
  Enabled = 'Enabled',
  Required = 'Required'
}

export enum CompareOperator {
  Equal = 'Equal',
  NotEqual = 'NotEqual',
  LessThan = 'LessThan',
  LessThanEqual = 'LessThanEqual',
  GreaterThan = 'GreaterThan',
  GreaterThanEqual = 'GreaterThanEqual'
}

export enum RuleBinaryOperator {
  Add = 'Add',
  Subtract = 'Subtract',
  Multiply = 'Multiply',
  Divide = 'Divide',
  Modulo = 'Modulo',
  And = 'And',
  Or = 'Or',
  Equal = 'Equal',
  NotEqual = 'NotEqual',
  LessThan = 'LessThan',
  LessThanOrEqual = 'LessThanOrEqual',
  GreaterThan = 'GreaterThan',
  GreaterThanOrEqual = 'GreaterThanOrEqual',
  Coalesce = 'Coalesce',
  BitAnd = 'BitAnd',
  BitOr = 'BitOr',
  Xor = 'Xor',
  ShiftLeft = 'ShiftLeft',
  ShiftRight = 'ShiftRight'
}

export enum RuleUnaryOperator {
  Not = 'Not'
}

export enum RuleDispatch {
  Static = 'Static',
  Instance = 'Instance',
  Member = 'Member',
  StaticMember = 'StaticMember',
  New = 'New',
  External = 'External',
  Sequence = 'Sequence'
}

export interface RulesProgram {
  statements: RuleStatement[];
}

export type RuleStatement = {
  statementType: 'fieldRule';
  field: ReferenceRuleExpression;
  operations: RuleOperation[];
} | {
  statementType: 'if';
  condition: RuleExpression;
  then: RuleStatement[];
  else: RuleStatement[];
} | {
  statementType: 'forEach';
  variable: string;
  collection: ReferenceRuleExpression;
  body: RuleStatement[];
} | {
  statementType: 'error';
  message: RuleExpression;
  fields: ReferenceRuleExpression[];
};

export type RuleOperation = {
  ruleType: 'access';
  access: RuleAccess;
  message?: RuleExpression | null;
} | {
  ruleType: 'maxLength';
  length: number;
  message?: RuleExpression | null;
} | {
  ruleType: 'regex';
  pattern: RuleExpression;
  message?: RuleExpression | null;
} | {
  ruleType: 'compare';
  operator: CompareOperator;
  value: RuleExpression;
  message?: RuleExpression | null;
} | {
  ruleType: 'min' | 'max';
  value: RuleExpression;
  message?: RuleExpression | null;
} | {
  ruleType: 'list' | 'setValue';
  value: RuleExpression;
} | {
  ruleType: 'range';
  minimum: RuleExpression;
  maximum: RuleExpression;
  message?: RuleExpression | null;
};

interface TypedRuleExpression {
  resultType: RulesTypeReference;
}

export interface ReferenceRuleExpression extends TypedRuleExpression {
  expressionType: 'reference';
  variable: string;
  path: string[];
}

export interface RuleMethodReference {
  declaringType?: RulesType | null;
  name: string;
  dispatch: RuleDispatch;
  parameterTypes: RulesTypeReference[];
  typeArguments: RulesTypeReference[];
  dependency?: string | null;
}

export interface CallRuleExpression extends TypedRuleExpression {
  expressionType: 'call';
  method: RuleMethodReference;
  target: RuleExpression | null;
  arguments: RuleExpression[];
}

export interface RuleParameter {
  name: string;
  type: RulesTypeReference;
}

export interface LambdaRuleExpression {
  expressionType: 'lambda';
  parameters: RuleParameter[];
  body: RuleExpression;
}

export interface ConstantRuleExpression {
  expressionType: 'constant';
  resultType?: RulesTypeReference | null;
  value: string | null;
}

export type RuleExpression = ReferenceRuleExpression | CallRuleExpression | LambdaRuleExpression | ConstantRuleExpression | (TypedRuleExpression & ({
  expressionType: 'enum';
  member: string;
} | {
  expressionType: 'resource';
  key: string;
  text: string;
} | {
  expressionType: 'binary';
  operator: RuleBinaryOperator;
  left: RuleExpression;
  right: RuleExpression;
} | {
  expressionType: 'unary';
  operator: RuleUnaryOperator;
  operand: RuleExpression;
} | {
  expressionType: 'conditional';
  condition: RuleExpression;
  whenTrue: RuleExpression;
  whenFalse: RuleExpression;
} | {
  expressionType: 'convert';
  operand: RuleExpression;
} | {
  expressionType: 'member';
  target: RuleExpression;
  name: string;
} | {
  expressionType: 'index';
  target: RuleExpression;
  index: RuleExpression;
} | {
  expressionType: 'array';
  elementType: RulesTypeReference;
  items: RuleExpression[];
} | {
  expressionType: 'object';
  members: {
    name: string;
    value: RuleExpression;
  }[];
}));

export interface ExternalParameterDescriptor {
  name: string;
  type: RulesTypeReference;
}

export interface ExternalMethodDescriptor {
  id: string;
  name: string;
  returnType: RulesTypeReference;
  parameters: ExternalParameterDescriptor[];
  isAsync: boolean;
}

export interface ExternalDependencyDescriptor {
  name: string;
  methods: ExternalMethodDescriptor[];
}

export interface ViewModelDescriptorForRules extends ComplexModelDescriptorForRules {
  namespace?: string;
  className?: string | null;
}

export interface ComplexModelDescriptorForRules {
  name: string;
  fields: PropertyDefinition[];
  canConstruct?: boolean;
}

export interface PropertyDefinition {
  name: string;
  type: TypeDefinition;
  isNullable: boolean;
  isCollection: boolean;
  isCollectionElementNullable: boolean;
  canWrite: boolean;
}

export interface FieldDescriptorForRules extends PropertyDefinition {
  collectionType?: CollectionType | null;
}

export interface ComplexTypeDefinition {
  definitionType: 'complex';
  name: string;
  properties: PropertyDefinition[];
}

export type TypeDefinition = ComplexTypeDefinition | {
  definitionType: 'builtIn';
  name: string;
  fullName: string;
} | {
  definitionType: 'enum';
  name: string;
  enumDefinition: {
    name: string;
    members: string[];
  };
} | {
  definitionType: 'operation';
  name: string;
};
