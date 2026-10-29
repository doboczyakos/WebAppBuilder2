export interface RulesTypeReference {
  typeId: string;
  isNullable: boolean;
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
  access: string;
} | {
  ruleType: 'maxLength';
  length: number;
} | {
  ruleType: 'regex';
  pattern: RuleExpression;
} | {
  ruleType: 'compare';
  operator: string;
  value: RuleExpression;
} | {
  ruleType: 'min' | 'max' | 'list' | 'setValue';
  value: RuleExpression;
} | {
  ruleType: 'range';
  minimum: RuleExpression;
  maximum: RuleExpression;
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
  declaringType: string;
  name: string;
  dispatch: 'static' | 'instance' | 'member' | 'staticMember' | 'new' | 'external' | 'sequence' | 'nullable';
  parameterTypes: RulesTypeReference[];
  typeArguments: RulesTypeReference[];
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

export interface LambdaRuleExpression extends TypedRuleExpression {
  expressionType: 'lambda';
  parameters: RuleParameter[];
  body: RuleExpression;
}

export type RuleExpression = ReferenceRuleExpression | CallRuleExpression | LambdaRuleExpression | (TypedRuleExpression & ({
  expressionType: 'constant';
  value: string | null;
} | {
  expressionType: 'enum';
  member: string;
} | {
  expressionType: 'binary';
  operator: string;
  left: RuleExpression;
  right: RuleExpression;
} | {
  expressionType: 'unary';
  operator: string;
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
  typeId: string;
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
