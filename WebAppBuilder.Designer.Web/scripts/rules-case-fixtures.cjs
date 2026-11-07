const catalogue = require('../../WebAppBuilder.Designer.Core/SourceCode/Rules/expression-operations.json');
const tr = (type, isNullable = false) => isNullable ? { type, isNullable } : { type };
const key = JSON.stringify;
const pascal = name => name.toLowerCase().replace(/(^|_)(.)/g, (_, separator, letter) => letter.toUpperCase());
const listItem = tr('RulerListItem');
const B = (type, fields = {}, inputs = {}) => ({ type, fields, inputs: Object.fromEntries(Object.entries(inputs).map(([n, b]) => [n, { block: b }])) });
const ref = (path, root = 'model') => B('ruler_model_property', { ROOT: root, PROPERTY: path });
const num = value => B('ruler_number', { VALUE: String(value) });
const str = (value = 'demo') => B('ruler_string', { VALUE: value });
const bool = (value = true) => B('ruler_boolean', { VALUE: String(value) });
const chain = (items) => {
  const copy = structuredClone(items);
  for (let i = 0; i + 1 < copy.length; i++) copy[i].next = { block: copy[i + 1] };
  return copy[0];
};
const workspace = (...statements) => ({ blocks: { languageVersion: 0, blocks: [B('ruler_rules', {}, statements.length ? { BODY: chain(statements) } : {})] } });
const rule = (path, ...ops) => B('ruler_rule', {}, { FIELD: typeof path === 'string' ? ref(path) : path, ...(ops.length ? { BODY: chain(ops) } : {}) });
const set = (path, value) => rule(path, B('ruler_set_value', {}, { VALUE: value }));
const each = (variable, collection, ...statements) => B('ruler_foreach', { VARIABLE: variable }, { COLLECTION: collection, DO: chain(statements) });
const binary = (operator, left, right, type = 'ruler_arithmetic') => B(type, { OPERATOR: operator }, { LEFT: left, RIGHT: right });
const array = (type, ...values) => B('ruler_array', { TYPE: key(type), COUNT: values.length }, Object.fromEntries(values.map((v, i) => ['ITEM_' + i, v])));
const conditional = (condition, ...statements) => B('ruler_if', {}, { CONDITION: condition, DO: chain(statements) });
const scalarNames = ['Object', 'String', 'Char', 'Boolean', 'SByte', 'Byte', 'Int16', 'UInt16', 'Int32', 'UInt32', 'Int64', 'UInt64', 'Single', 'Double', 'Decimal', 'Guid', 'DateTime', 'DateTimeOffset', 'TimeSpan'];
const materialize = (collection, METHOD = 'ToList') => B('ruler_collection_materialize', { METHOD }, { COLLECTION: collection });
const types = [...scalarNames.map(name => tr(name)), ...catalogue.flatMap(o => [...(['Instance', 'Member'].includes(o.kind) ? [tr(o.owner)] : []), o.resultType, ...o.parameters.map(p => p.type)])].filter((type, i, all) => all.findIndex(other => key(other) === key(type)) === i);
const props = new Map(types.map((type, i) => [key(type), 'Value' + i]));
const P = name => props.get(key(tr(name)));
const listOf = element => `System.Collections.Generic.List<${element}>`;
const typeName = f => { const name = f.type.fullName ?? 'Demo.' + f.type.name; return f.isCollection ? listOf(name) : name; };
const field = (name, type, isNullable = false, isCollection = false) => ({ name, type, isNullable, isCollection, isCollectionElementNullable: false, canWrite: true });
const builtIn = fullName => ({ definitionType: 'builtIn', name: fullName, fullName });
const object = (name, fields) => ({ name, canConstruct: true, fields });
const person = { definitionType: 'complex', name: 'Person', properties: [] };
person.properties.push(field('Name', builtIn('System.String')), field('Age', builtIn('System.Int32')), field('Children', person, false, true));
const rootFields = types.map(type => field(props.get(key(type)), builtIn('System.' + type.type), false, !!type.collection));
rootFields.push(field('OptionalNumber', builtIn('System.Int32'), true), field('OptionalAmount', builtIn('System.Decimal'), true), field('OptionalDate', builtIn('System.DateTime'), true), field('Status', { definitionType: 'enum', name: 'Status', enumDefinition: { name: 'Status', members: ['New', 'Done'] } }, true), field('People', person, false, true), field('Numbers', builtIn('System.Int32'), false, true), field('NumberList', builtIn('System.Int32'), false, true), field('Person', person));
const deps = [1, 2, 3, 4].map(i => ({
  name: 'Demo.Rules.Dependencies.IDependency' + i, methods: [
    { id: `Demo.Rules.Dependencies.IDependency${i}.Compute(int)`, name: 'Compute', parameters: [{ name: 'value', type: tr('Int32') }], returnType: tr('Int32'), isAsync: false },
    { id: `Demo.Rules.Dependencies.IDependency${i}.ComputeAsync(int)`, name: 'ComputeAsync', parameters: [{ name: 'value', type: tr('Int32') }], returnType: tr('Int32'), isAsync: true },
    { id: `Demo.Rules.Dependencies.IDependency${i}.Message()`, name: 'Message', parameters: [], returnType: tr('String'), isAsync: false }
  ]
}));

const metadata = {
  viewModel: { ...object('RoundTripModel', rootFields), namespace: 'Demo' },
  externalDependencies: deps,
  runtimeTypes: [
    object('RuLeR.Runtime.Lists.ListItem', [field('Value', builtIn('System.String')), field('Text', builtIn('System.String')), field('Disabled', builtIn('System.Boolean'), true), field('Visible', builtIn('System.Boolean'), true)]),
    object('RuLeR.Runtime.Lists.List', [{ ...field('Items', builtIn('RuLeR.Runtime.Lists.ListItemBase'), false, true), collectionType: 'Generic' }]),
    object('RuLeR.Runtime.Lists.ListItemBase', [field('Text', builtIn('System.String'))])
  ]
};

const source = `#nullable enable\nusing System;\nusing System.Collections.Generic;\nusing System.Diagnostics.CodeAnalysis;\nusing System.ComponentModel.DataAnnotations;\nusing WebAppBuilder.ComponentModel;\nnamespace Demo {\n public enum Status { New, Done }\n public class Person {[Display] public string Name {get;set;} = ""; [Display] public int Age {get;set;} [Display] public List<Person> Children {get;set;} = new();}\n public class RoundTripModel : ViewModel {\n  [SetsRequiredMembers] public RoundTripModel() {Id="";}\n${rootFields.map(f => '  [Display] public ' + typeName(f) + (f.isNullable ? '?' : '') + ' ' + f.name + ' {get;set;} = default!;').join('\n')}\n }\n namespace Rules.Dependencies {${deps.map((d, i) => `public interface IDependency${i + 1} {int Compute(int value); System.Threading.Tasks.Task<int> ComputeAsync(int value); string Message();}`).join('\n')}}\n}\n`;
const external = (i, value = num(2), async = false) => B('ruler_external_call', { METHOD: deps[i - 1].methods[async ? 1 : 0].id, ARG_COUNT: 1 }, { ARG_0: value });
const msg = text => B('ruler_resource', { TEXT: text });
const argument = type => type.collection ? materialize(ref(props.get(key(type))), 'ToArray') : ref(props.get(key(type)));
const cases = catalogue.map(op => {
  const call = B('ruler_call', { OPERATION: op.id }, { ...(['Member', 'Instance'].includes(op.kind) ? { TARGET: ref(P(op.owner)) } : {}), ...Object.fromEntries(op.parameters.map((p, i) => ['ARG_' + i, argument(p.type)])) });
  return { name: 'operation ' + op.id, workspace: workspace(set(props.get(key(op.resultType)), op.resultType.collection ? materialize(call) : call)) };
});
const add = (name, ...stmts) => cases.push({ name, workspace: workspace(...stmts) });
add('empty');
add('all field operations', rule(P('String'), B('ruler_access', { VALUE: 'Required' }), B('ruler_max_length', { VALUE: 50 }), B('ruler_regex', {}, { PATTERN: str('^[a-z]+$') })), rule(P('Int32'), B('ruler_min', {}, { VALUE: num(0) }), B('ruler_max', {}, { VALUE: num(100) }), B('ruler_range', {}, { MIN: num(1), MAX: num(9) }), B('ruler_compare_validation', { OPERATOR: 'LessThan' }, { VALUE: ref(P('Int32')) }), B('ruler_set_value', {}, { VALUE: num(5) })));
for (const access of ['Hidden', 'Readonly', 'Enabled', 'Required']) add('access ' + access, rule(P('Int32'), B('ruler_access', { VALUE: access })));
add('access Required with message', rule(P('String'), B('ruler_access', { VALUE: 'Required' }, { MESSAGE: msg('Name is required') })));
add('member of a nullable date difference', set(P('Int32'), B('ruler_call', { OPERATION: 'System.TimeSpan.Days()' }, { TARGET: binary('Subtract', B('ruler_call', { OPERATION: 'System.DateTime.Now()' }), ref('OptionalDate')) })));
add('multi-field error', conditional(bool(), B('ruler_error', { TARGET_COUNT: 2 }, { MESSAGE: str('Invalid interval'), FIELD_0: ref(P('Int32')), FIELD_1: ref(P('String')) })));
const iff = conditional(bool(), set(P('String'), str('yes')));
iff.inputs.ELSE = { block: set(P('String'), str('no')) };
add('if else', iff);
add('empty branches', B('ruler_if', {}, { CONDITION: bool() }), B('ruler_if', {}, { CONDITION: bool(), ELSE: set(P('String'), str('no')) }), B('ruler_foreach', { VARIABLE: 'item' }, { COLLECTION: ref('People') }));
add('nested foreach with model and outer captures', each('person', ref('People'), each('child', ref('Children', 'person'), set(ref('Age', 'child'), binary('Add', binary('Add', ref('Age', 'child'), ref('Age', 'person')), ref(P('Int32')))))));
add('foreach with external async', each('person', ref('People'), set(ref('Age', 'person'), external(1, ref('Age', 'person'), true))));
add('nested foreach on outer collection', each('person', ref('People'), each('other', ref('People'), set(ref('Age', 'other'), ref('Age', 'person')))));
for (let n = 1; n <= 3; n++) {
  let expr = external(1);
  for (let i = 2; i <= n; i++) expr = binary('Add', expr, external(i));
  add(n + ' dependencies', set(P('Int32'), expr));
}
add('nested dependency calls', set(P('Int32'), external(1, external(2))));
add('dependency condition', conditional(binary('GreaterThan', external(1), num(0), 'ruler_comparison'), set(P('Int32'), num(1))));
add('dependency error', conditional(bool(), B('ruler_error', { TARGET_COUNT: 1 }, { MESSAGE: B('ruler_external_call', { METHOD: deps[0].methods[2].id, ARG_COUNT: 0 }), FIELD_0: ref(P('String')) })));
add('constant item list', rule(P('String'), B('ruler_list', {}, { VALUE: array(listItem, B('ruler_list_item', {}, { VALUE: str('A'), TEXT: msg('Alpha') })) })));
add('new List of ListItem', rule(P('String'), B('ruler_list', {}, { VALUE: B('ruler_new_list', { COUNT: 2 }, { ITEM_0: B('ruler_list_item', {}, { VALUE: str('A'), TEXT: msg('Alpha') }), ITEM_1: B('ruler_list_item', {}, { VALUE: str('B'), TEXT: msg('Beta') }) }) })));
add('empty array', set('Numbers', materialize(array(tr('Int32')))));
add('array', set('Numbers', materialize(array(tr('Int32'), num(1), num(2)))));
add('object initializer', set('Person', B('ruler_object', { TYPE: key({ type: 'Complex', name: 'Person' }), COUNT: 2, MEMBER_0: 'Name', MEMBER_1: 'Age' }, { VALUE_0: str('Joe'), VALUE_1: num(30) })));
add('member access', set(P('Int32'), B('ruler_member', { MEMBER: 'Age' }, { TARGET: ref('Person') })));
add('list count', set(P('Int32'), B('ruler_member', { MEMBER: 'Count' }, { TARGET: ref('Numbers') })));
add('list index', set(P('Int32'), B('ruler_index', {}, { COLLECTION: ref('Numbers'), INDEX: num(0) })));
add('char literal', set(P('Char'), B('ruler_char', { VALUE: "'" })));
add('string escaping', set(P('String'), str('quotes " slash \\\n\t\u0001 unicode \u00e1\u2028')));
add('enum literal', set('Status', B('ruler_enum', { TYPE: 'Status', VALUE: 'Done' })));
add('nullable null', set('OptionalNumber', B('ruler_convert', { TYPE: key(tr('Int32', true)) }, { VALUE: B('ruler_null') })));
add('coalesce', set(P('Int32'), binary('Coalesce', ref('OptionalNumber'), num(1), 'ruler_binary')));
add('explicit cast', set(P('Int32'), B('ruler_convert', { TYPE: key(tr('Int32')) }, { VALUE: ref(P('Double')) })));
for (const op of ['BIT_AND', 'BIT_OR', 'XOR', 'SHIFT_LEFT', 'SHIFT_RIGHT']) add('binary ' + op, set(P('Int32'), binary(pascal(op), ref(P('Int32')), num(2), 'ruler_binary')));
for (const op of ['ADD', 'SUBTRACT', 'MULTIPLY', 'DIVIDE', 'MODULO']) add('arithmetic ' + op, set(P('Int32'), binary(pascal(op), ref(P('Int32')), num(2))));
for (const op of ['EQUAL', 'NOT_EQUAL', 'LESS_THAN', 'LESS_THAN_OR_EQUAL', 'GREATER_THAN', 'GREATER_THAN_OR_EQUAL']) add('comparison ' + op, set(P('Boolean'), binary(pascal(op), ref(P('Int32')), num(2), 'ruler_comparison')));
for (const op of ['AND', 'OR']) add('logical ' + op, set(P('Boolean'), binary(pascal(op), bool(), bool(false), 'ruler_logic_operation')));
add('not', set(P('Boolean'), B('ruler_logic_not', {}, { VALUE: bool() })));
add('conditional', set(P('Int32'), B('ruler_conditional', {}, { CONDITION: bool(), TRUE_VALUE: num(1), FALSE_VALUE: num(2) })));
add('nullable unwrap in set value', set(P('Int32'), ref('OptionalNumber')));
add('nullable unwrap in argument', set(P('Int32'), B('ruler_call', { OPERATION: 'System.Math.Abs(System.Int32)' }, { ARG_0: ref('OptionalNumber') })));
add('nullable unwrap in rounding', set(P('Decimal'), B('ruler_call', { OPERATION: 'System.Math.Round(System.Decimal,System.Int32)' }, { ARG_0: ref('OptionalAmount'), ARG_1: num(2) })));
add('nullable unwrap in array item', set(P('Int32'), B('ruler_collection_first_last', { METHOD: 'First' }, { COLLECTION: array(tr('Int32'), ref('OptionalNumber'), num(2)) })));
for (const [type, value] of [['Int64', '9223372036854775807'], ['Int64', '-9223372036854775808'], ['UInt64', '18446744073709551615'], ['Decimal', '79228162514264337593543950335'], ['Decimal', '0.1234567890123456789012345678'], ['Single', '1.25'], ['Double', '1e100']]) add('exact literal ' + type + ' ' + value, set(P(type), num(value)));

for (const [kind, field, extra, result] of [
  ['any', {}, {}, 'Boolean'], ['count', {}, {}, 'Int32'], ['any_where', { VARIABLE: 'n' }, { PREDICATE: bool() }, 'Boolean'], ['all', { VARIABLE: 'n' }, { PREDICATE: bool() }, 'Boolean'], ['count_where', { VARIABLE: 'n' }, { PREDICATE: bool() }, 'Int32'], ['contains', {}, { VALUE: num(1) }, 'Boolean'], ['element_at', {}, { INDEX: num(0) }, 'Int32'],
  ...['First', 'Last'].flatMap(METHOD => [['first_last', { METHOD }, {}, 'Int32'], ['first_last_where', { METHOD, VARIABLE: 'n' }, { PREDICATE: bool() }, 'Int32']]),
  ...['Sum', 'Min', 'Max', 'Average'].flatMap(METHOD => [['aggregate', { METHOD }, {}, METHOD === 'Average' ? 'Double' : 'Int32'], ['aggregate_select', { METHOD, VARIABLE: 'n' }, { SELECTOR: ref('__self__', 'n') }, METHOD === 'Average' ? 'Double' : 'Int32']])
]) add('LINQ ' + kind + ' ' + (field.METHOD || '').toUpperCase(), set(P(result), B('ruler_collection_' + kind, field, { COLLECTION: ref('Numbers'), ...extra })));

add('LINQ where', set('Numbers', materialize(B('ruler_collection_where', { VARIABLE: 'n' }, { COLLECTION: ref('Numbers'), PREDICATE: binary('GreaterThan', ref('__self__', 'n'), num(0), 'ruler_comparison') }))));
add('LINQ select', set('Numbers', materialize(B('ruler_collection_select', { VARIABLE: 'n' }, { COLLECTION: ref('Numbers'), SELECTOR: binary('Add', ref('__self__', 'n'), num(1)) }))));
for (const METHOD of ['SKIP', 'TAKE']) add('LINQ ' + METHOD, set('Numbers', materialize(B('ruler_collection_skip_take', { METHOD: pascal(METHOD) }, { COLLECTION: ref('Numbers'), COUNT: num(2) }))));
for (const METHOD of ['Concat', 'Except', 'Intersect', 'Union', 'SequenceEqual']) {
  const op = B('ruler_collection_set', { METHOD }, { COLLECTION: ref('Numbers'), OTHER: ref('Numbers') });
  add('LINQ ' + METHOD, set(METHOD === 'SequenceEqual' ? P('Boolean') : 'Numbers', METHOD === 'SequenceEqual' ? op : materialize(op)));
}
add('LINQ cast', set('Numbers', materialize(B('ruler_collection_cast', { TYPE: key(tr('Int32')) }, { COLLECTION: ref('Numbers') }))));
add('LINQ skip while', set('Numbers', materialize(B('ruler_collection_skip_while', { VARIABLE: 'n' }, { COLLECTION: ref('Numbers'), PREDICATE: bool() }))));
add('LINQ to list', set('NumberList', B('ruler_collection_materialize', { METHOD: 'ToList' }, { COLLECTION: ref('Numbers') })));
for (const MODE of ['SEEDLESS', 'SEEDED', 'RESULT']) add('LINQ fold ' + MODE, set(P('Int32'), B('ruler_collection_fold', { MODE, VARIABLE: 'n', ACCUMULATOR: 'acc', RESULT_VARIABLE: 'result' }, { COLLECTION: ref('Numbers'), REDUCER: binary('Add', ref('__self__', 'acc'), ref('__self__', 'n')), ...(MODE !== 'SEEDLESS' ? { SEED: num(0) } : {}), ...(MODE === 'RESULT' ? { RESULT: ref('__self__', 'result') } : {}) })));
add('legacy trim', set(P('String'), B('ruler_call', { OPERATION: 'System.String.Trim()' }, { TARGET: str() })));
add('legacy length', set(P('Int32'), B('ruler_member', { MEMBER: 'Length' }, { TARGET: str() })));
for (const METHOD of ['IS_NULL_OR_EMPTY', 'IS_NULL_OR_WHITE_SPACE']) add('legacy string ' + METHOD, set(P('Boolean'), B('ruler_call', { OPERATION: `System.String.${pascal(METHOD)}(System.String)` }, { ARG_0: str() })));
add('MIN current model', rule(P('Int32'), B('ruler_min', {}, { VALUE: ref(P('Int32')) })));
add('MIN one dependency and model', rule(P('Int32'), B('ruler_min', {}, { VALUE: external(1, ref(P('Int32'))) })));

for (let n = 1; n <= 3; n++) {
  let value = external(1);
  for (let i = 2; i <= n; i++) value = binary('Add', value, external(i));
  add('MIN ' + n + ' dependency-only arguments', rule(P('Int32'), B('ruler_min', {}, { VALUE: value })));
  add('MAX ' + n + ' dependency-only arguments', rule(P('Int32'), B('ruler_max', {}, { VALUE: value })));
}

add('RANGE dependency minimum', rule(P('Int32'), B('ruler_range', {}, { MIN: external(1), MAX: num(100) })));
add('RANGE dependency maximum', rule(P('Int32'), B('ruler_range', {}, { MIN: num(0), MAX: external(1) })));
add('RANGE two independently injected dependencies', rule(P('Int32'), B('ruler_range', {}, { MIN: external(1), MAX: external(2) })));
add('RANGE constant minimum and dependency-model maximum', rule(P('Int32'), B('ruler_range', {}, { MIN: num(0), MAX: external(1, ref(P('Int32'))) })));
add('MAX captured outer model', each('person', ref('People'), rule(ref('Age', 'person'), B('ruler_max', {}, { VALUE: ref(P('Int32')) }))));
add('message in error', conditional(bool(), B('ruler_error', { TARGET_COUNT: 1 }, { MESSAGE: msg('The value is invalid.'), FIELD_0: ref(P('Int32')) })));
add('RANGE with message', rule(P('Int32'), B('ruler_range', {}, { MIN: num(1), MAX: num(9), MESSAGE: msg('The age must be between {0} and {1}.') })));
add('MIN with message', rule(P('Int32'), B('ruler_min', {}, { VALUE: num(0), MESSAGE: msg('The age must be between {0} and {1}.') })));
add('MAX with message', rule(P('Int32'), B('ruler_max', {}, { VALUE: num(100), MESSAGE: msg('The age must be between {0} and {1}.') })));
add('MAXLENGTH with message', rule(P('String'), B('ruler_max_length', { VALUE: 50 }, { MESSAGE: msg('The value is invalid.') })));
add('REGEX with message', rule(P('String'), B('ruler_regex', {}, { PATTERN: str('^[a-z]+$'), MESSAGE: msg('Only letters are allowed.') })));
add('COMPARE with message', rule(P('Int32'), B('ruler_compare_validation', { OPERATOR: 'LessThan' }, { VALUE: ref(P('Int32')), MESSAGE: msg('The value is invalid.') })));

const rejected = [];
const reject = (name, ...stmts) => rejected.push({ name, workspace: workspace(...stmts) });
reject('MAX referencing the current model', rule(P('Int32'), B('ruler_max', {}, { VALUE: ref(P('Int32')) })));
reject('MIN with two dependencies and the current model', rule(P('Int32'), B('ruler_min', {}, { VALUE: binary('Add', binary('Add', external(1), external(2)), ref(P('Int32'))) })));
reject('RANGE minimum referencing the current model', rule(P('Int32'), B('ruler_range', {}, { MIN: ref(P('Int32')), MAX: num(9) })));
reject('RANGE maximum referencing the current model without a dependency', rule(P('Int32'), B('ruler_range', {}, { MIN: num(0), MAX: ref(P('Int32')) })));
reject('RULE targeting the model inside FOREACH', each('person', ref('People'), set(P('Int32'), num(1))));
reject('ERROR message referencing the current model', conditional(bool(), B('ruler_error', { TARGET_COUNT: 1 }, { MESSAGE: ref(P('String')), FIELD_0: ref(P('String')) })));
reject('four dependencies in SET_VALUE', set(P('Int32'), binary('Add', binary('Add', binary('Add', external(1), external(2)), external(3)), external(4))));
reject('validation message that is a string literal', rule(P('Int32'), B('ruler_range', {}, { MIN: num(1), MAX: num(9), MESSAGE: str('x') })));
reject('message without text', conditional(bool(), B('ruler_error', { TARGET_COUNT: 1 }, { MESSAGE: msg(''), FIELD_0: ref(P('Int32')) })));
reject('message on a non-Required access', rule(P('String'), B('ruler_access', { VALUE: 'Hidden' }, { MESSAGE: msg('x') })));
module.exports = { metadata, source, catalogue, props, P, key, cases, rejected, B, ref, num, str, bool, chain, workspace, rule, set, each, binary, array, conditional, tr, external, msg };
