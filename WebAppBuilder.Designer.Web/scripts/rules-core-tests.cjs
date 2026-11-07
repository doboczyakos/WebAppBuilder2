const { test } = require('node:test');
const assert = require('node:assert/strict');
const { RulesSemantics, statementContainer } = require('../.rules-test-build/WebAppBuilder.Designer.Web/src/app/rules-designer/rules-semantics');
const { validateRulesStructure } = require('../.rules-test-build/WebAppBuilder.Designer.Web/src/app/rules-designer/rules-structure');
const { getRulePropertyPaths, resolveProperty } = require('../.rules-test-build/WebAppBuilder.Designer.Web/src/app/rules-designer/rule-property-path');
const { typeRef, canAssign, commonType, numericResult, isIdentifier } = require('../.rules-test-build/WebAppBuilder.Designer.Web/src/app/rules-designer/rules-types');
const { parseRulesWorkspaceDocument, createRulesWorkspaceDocument } = require('../.rules-test-build/WebAppBuilder.Designer.Web/src/app/rules-designer/rules-workspace-document');
const { rulesFixture } = require('../.rules-test-build/WebAppBuilder.Designer.Web/src/app/rules-designer/testing/rules-fixture');
let nextId = 0;

class TestBlock {
  constructor(type, fields = {}) {
    this.id = String(++nextId);
    this.type = type;
    this.fields = fields;
    this.inputs = {};
    this.parent = null;
    this.next = null;
  }
  getFieldValue(name) { return this.fields[name] ?? null; }
  getParent() { return this.parent; }
  getNextBlock() { return this.next; }
  getInputTargetBlock(name) { return this.inputs[name] ?? null; }
  getChildren() { return [...Object.values(this.inputs), ...(this.next ? [this.next] : [])]; }
  input(name, block) {
    this.inputs[name] = block;
    block.parent = this;
    return this;
  }
  after(block) {
    this.next = block;
    block.parent = this;
    return this;
  }
}

const block = (type, fields) => new TestBlock(type, fields);
const ref = (root, path) => block('ruler_model_property', { ROOT: root, PROPERTY: path });
const num = value => block('ruler_number', { VALUE: String(value) });
const typed = (value, type) => { const literal = num(value); block('ruler_array', { TYPE: JSON.stringify({ type }), COUNT: 1 }).input('ITEM_0', literal); return literal; };
const boolean = () => block('ruler_boolean', { VALUE: 'true' });
const str = () => block('ruler_string', { VALUE: 'hello' });
const semantic = () => new RulesSemantics(rulesFixture);
const errors = b => semantic().validate(b).filter(d => d.severity === 'error');
function rule(path, operation) { return block('ruler_rule').input('FIELD', ref('model', path)).input('BODY', operation); }
function each(variable = 'p', collection = ref('model', 'People')) { return block('ruler_foreach', { VARIABLE: variable }).input('COLLECTION', collection); }

function all(root) {
  const items = [];
  function walk(b) {
    if (!b) return;
    items.push(b);
    Object.values(b.inputs).forEach(walk);
    walk(b.next);
  }
  walk(root);
  return items;
}

function document(root = { type: 'ruler_rules' }, version = 2) {
  return { version, projectId: 1, viewModelName: 'TestModel', workspace: { blocks: { languageVersion: 0, blocks: [root] } } };
}

const parse = d => parseRulesWorkspaceDocument(JSON.stringify(d));

test('exact CLR decimal and nullable enum metadata are retained', () => {
  assert.deepEqual(semantic().infer(ref('model', 'Amount')), typeRef('Decimal'));
  assert.deepEqual(semantic().infer(ref('model', 'Status')), { type: 'Enum', isNullable: true, name: 'Status' });
});

test('collection paths are endpoints, not People.Name', () => {
  const paths = getRulePropertyPaths(rulesFixture);
  assert.equal(paths.find(p => p.path === 'People').isCollection, true);
  assert.equal(paths.some(p => p.path === 'People.Name'), false);
});

test('recursive property graphs produce finite menus', () => {
  const paths = getRulePropertyPaths(rulesFixture, { type: 'Complex', name: 'Person' });
  assert.ok(paths.length < 2000);
  assert.ok(paths.some(p => p.path === 'Parent.Age'));
});

test('missing and unresolved properties fail closed', () => {
  assert.ok(errors(ref('model', 'Gone')).length);
  assert.ok(errors(ref('model', 'Missing')).length);
});

test('FOREACH exposes typed item and retains model', () => {
  const r = ref('p', 'Age');
  each().input('DO', rule('Age', block('ruler_set_value').input('VALUE', r)));
  assert.deepEqual(semantic().infer(r), typeRef('Int32'));
  assert.deepEqual(semantic().bindings(r).map(b => b.name), ['model', 'p']);
});

test('iterator is NOT in scope in its collection input', () => {
  const r = ref('p', 'Children');
  each('p', r);
  assert.ok(errors(r).length);
});

test('next sibling after FOREACH cannot use the iterator', () => {
  const r = ref('p', 'Age');
  const next = rule('Age', block('ruler_set_value').input('VALUE', r));
  each().after(next);
  assert.ok(errors(r).length);
});

test('earlier sibling inside loop does not hide loop scope', () => {
  const r = ref('p', 'Name'), first = block('ruler_rule').input('FIELD', ref('p', 'Age'));
  first.after(block('ruler_rule').input('FIELD', r));
  each().input('DO', first);
  assert.deepEqual(semantic().infer(r), typeRef('String', true));
});

test('nested loops see model, outer, inner with correct types', () => {
  const r = ref('c', 'Name');
  const inner = each('c', ref('p', 'Children')).input('DO', block('ruler_rule').input('FIELD', r));
  each().input('DO', inner);
  assert.deepEqual(semantic().bindings(r).map(b => b.name), ['model', 'p', 'c']);
  assert.deepEqual(semantic().infer(r), typeRef('String', true));
});

test('lambda item has scope only in predicate', () => {
  const r = ref('item', 'Age');
  const lambda = block('ruler_collection_any_where', { VARIABLE: 'item' })
    .input('COLLECTION', ref('model', 'People')).input('PREDICATE', block('ruler_comparison', { OPERATOR: 'GreaterThan' }).input('LEFT', r).input('RIGHT', num(18)));
  assert.deepEqual(semantic().infer(r), typeRef('Int32'));
  assert.equal(errors(lambda).length, 0);
  assert.deepEqual(semantic().bindings(lambda.getInputTargetBlock('COLLECTION')).map(b => b.name), ['model']);
});

test('scalar lambda parameter can be used directly', () => {
  const r = ref('n', '__self__');
  block('ruler_collection_select', { VARIABLE: 'n' }).input('COLLECTION', ref('model', 'Numbers')).input('SELECTOR', r);
  assert.deepEqual(semantic().infer(r), typeRef('Int32'));
});

test('outer lambda variables are visible inside nested lambda', () => {
  const source = ref('p', 'Children'), r = ref('c', 'Age');
  const inner = block('ruler_collection_select', { VARIABLE: 'c' }).input('COLLECTION', source).input('SELECTOR', r);
  block('ruler_collection_select', { VARIABLE: 'p' }).input('COLLECTION', ref('model', 'People')).input('SELECTOR', inner);
  assert.deepEqual(semantic().bindings(r).map(b => b.name), ['model', 'p', 'c']);
  assert.deepEqual(semantic().infer(r), typeRef('Int32'));
});

test('shadowing and C# keyword iterator names are diagnosed', () => {
  const inner = each('p', ref('p', 'Children'));
  each().input('DO', inner);
  assert.ok(errors(inner).some(e => e.message.includes('already in scope')));
  assert.ok(errors(each('class')).length);
  assert.equal(isIdentifier('model'), false);
});

test('IF requires bool, including after editing connected blocks', () => { assert.ok(errors(block('ruler_if').input('CONDITION', str())).length); });

test('conditional incompatible branches are rejected', () => {
  assert.ok(errors(block('ruler_conditional').input('CONDITION', boolean()).input('TRUE_VALUE', str()).input('FALSE_VALUE', num(1))).length);
});

test('MAXLENGTH on bool and REGEX on decimal are rejected', () => {
  const length = block('ruler_max_length', { VALUE: 100 });
  rule('Accepted', length);
  assert.ok(errors(length).length);
  const regex = block('ruler_regex').input('PATTERN', str());
  rule('Amount', regex);
  assert.ok(errors(regex).length);
});

test('REGEX pattern is a literal, not a runtime expression', () => {
  const regex = block('ruler_regex').input('PATTERN', ref('model', 'Name'));
  rule('Name', regex);
  assert.ok(errors(regex).length);
});

test('SET_VALUE rejects wrong type and readonly property', () => {
  const op = block('ruler_set_value').input('VALUE', str());
  rule('Amount', op);
  assert.ok(errors(op).length);
  const ro = block('ruler_set_value').input('VALUE', str());
  rule('ReadOnly', ro);
  assert.ok(errors(ro).length);
});

test('SET_VALUE accepts int to decimal and null to nullable only', () => {
  const op = block('ruler_set_value').input('VALUE', num(3));
  rule('Amount', op);
  assert.equal(errors(op).length, 0);
  assert.equal(canAssign(null, typeRef('String', true)), true);
  assert.equal(canAssign(null, typeRef('Int32')), false);
});

test('exact enum identity, not String', () => {
  const value = block('ruler_enum', { TYPE: 'Status', VALUE: 'Done' });
  assert.deepEqual(semantic().infer(value), { type: 'Enum', name: 'Status' });
  const op = block('ruler_set_value').input('VALUE', value);
  rule('Status', op);
  assert.equal(errors(op).length, 0);
});

test('LIST does not pretend arbitrary arrays satisfy the RuLeR source contract', () => {
  const op = block('ruler_list').input('VALUE', ref('model', 'Numbers'));
  rule('Age', op);
  assert.ok(errors(op).some(e => e.message.includes('RuLeR List')));
});

test('the List of ListItem block has fixed types', () => {
  const item = block('ruler_list_item').input('VALUE', str()).input('TEXT', str());
  const list = block('ruler_new_list', { COUNT: 1 }).input('ITEM_0', item);
  const op = block('ruler_list').input('VALUE', list);
  rule('Name', op);
  assert.deepEqual(semantic().infer(list), typeRef('RulerList'));
  assert.equal(errors(op).length + errors(list).length, 0);
  const wrong = block('ruler_new_list', { COUNT: 1 }).input('ITEM_0', str());
  assert.ok(errors(wrong).some(e => e.message.startsWith('ITEM_0 is not assignable')));
});

test('numeric promotions preserve int/decimal distinction', () => {
  assert.deepEqual(numericResult(typeRef('Int32'), typeRef('Decimal')), typeRef('Decimal'));
  assert.deepEqual(numericResult(typeRef('Int16'), typeRef('Int16')), typeRef('Int32'));
  assert.deepEqual(numericResult(typeRef('UInt32'), typeRef('Int32')), typeRef('Int64'));
  assert.equal(numericResult(typeRef('Decimal'), typeRef('Double')), undefined);
  assert.equal(numericResult(typeRef('Int64'), typeRef('UInt64')), undefined);
});

test('long literals are validated without JS precision loss', () => {
  assert.equal(errors(typed('9223372036854775807', 'Int64')).length, 0);
  assert.ok(errors(typed('9223372036854775808', 'Int64')).length);
  assert.ok(errors(typed('1.5', 'Int32')).length);
  assert.ok(errors(num('Infinity')).length);
});

test('null equality requires nullable target; enum ordering is not accepted', () => {
  const compare = (a, b, op = 'Equal') => block('ruler_comparison', { OPERATOR: op }).input('LEFT', a).input('RIGHT', b);
  assert.equal(errors(compare(ref('model', 'Name'), block('ruler_null'))).length, 0);
  assert.ok(errors(compare(ref('model', 'Age'), block('ruler_null'))).length);
  assert.ok(errors(compare(ref('model', 'Status'), block('ruler_enum', { TYPE: 'Status', VALUE: 'New' }), 'GreaterThan')).length);
});

test('Select propagates selector type and Average(int) returns double', () => {
  const select = block('ruler_collection_select', { VARIABLE: 'p' }).input('COLLECTION', ref('model', 'People')).input('SELECTOR', ref('p', 'Amount'));
  const sem = semantic();
  assert.deepEqual(sem.elementType(sem.infer(select)), typeRef('Decimal'));
  const average = block('ruler_collection_aggregate', { METHOD: 'Average' }).input('COLLECTION', ref('model', 'Numbers'));
  assert.deepEqual(semantic().infer(average), typeRef('Double'));
});

test('aggregate selector works for objects', () => {
  const sum = block('ruler_collection_aggregate_select', { METHOD: 'Sum', VARIABLE: 'p' })
    .input('COLLECTION', ref('model', 'People')).input('SELECTOR', ref('p', 'Amount'));
  assert.deepEqual(semantic().infer(sum), typeRef('Decimal'));
  assert.equal(errors(sum).length, 0);
});

test('Contains validates element type and index is Int32', () => {
  assert.ok(errors(block('ruler_collection_contains').input('COLLECTION', ref('model', 'Numbers')).input('VALUE', str())).length);
  const fraction = num(1.5);
  block('ruler_collection_element_at').input('COLLECTION', ref('model', 'Numbers')).input('INDEX', fraction);
  assert.ok(errors(fraction).length);
});

test('set operations do not widen or lift value type elements', () => {
  const array = (type, isNullable) => block('ruler_array', { TYPE: JSON.stringify(isNullable ? { type, isNullable } : { type }), COUNT: 0 });
  const select = property => block('ruler_collection_select', { VARIABLE: 'p' }).input('COLLECTION', ref('model', 'People')).input('SELECTOR', ref('p', property));
  const rejected = (first, second) => errors(block('ruler_collection_set', { METHOD: 'SequenceEqual' }).input('COLLECTION', first).input('OTHER', second)).length > 0;
  assert.deepEqual([rejected(ref('model', 'Numbers'), array('Int32')), rejected(array('String'), select('Name')), rejected(select('Name'), array('String')), rejected(ref('model', 'People'), select('Parent')), rejected(array('RulerListItemBase'), array('RulerListItem'))], [false, false, false, false, false]);
  assert.deepEqual([rejected(array('Double'), array('Int32')), rejected(array('Int32', true), array('Int32')), rejected(array('Int32'), array('Int32', true))], [true, true, true]);
});

test('previous IF sibling is NOT an enclosing IF for ERROR', () => {
  const error = block('ruler_error', { TARGET_COUNT: 1 }).input('MESSAGE', str()).input('FIELD_0', ref('model', 'Name'));
  const root = block('ruler_rules').input('BODY', block('ruler_if').input('CONDITION', boolean()).after(error));
  const diagnostics = validateRulesStructure(all(root));
  assert.equal(statementContainer(error), root);
  assert.ok(diagnostics.some(d => d.blockId === error.id && d.severity === 'error' && d.message.includes('inside an IF')));
  assert.ok(!diagnostics.some(d => d.blockId === error.id && d.severity === 'warning'));
});

test('ERROR inside FOREACH inside IF is allowed without false warning', () => {
  const error = block('ruler_error', { TARGET_COUNT: 1 }).input('MESSAGE', str()).input('FIELD_0', ref('p', 'Name'));
  const root = block('ruler_rules').input('BODY', block('ruler_if').input('CONDITION', boolean()).input('DO', each().input('DO', error)));
  assert.equal(validateRulesStructure(all(root)).filter(d => d.blockId === error.id).length, 0);
});

test('ERROR inside FOREACH without an enclosing IF is an error, not a warning', () => {
  const error = block('ruler_error', { TARGET_COUNT: 1 }).input('MESSAGE', str()).input('FIELD_0', ref('p', 'Name'));
  const root = block('ruler_rules').input('BODY', each().input('DO', error));
  const diagnostics = validateRulesStructure(all(root)).filter(d => d.blockId === error.id);
  assert.ok(diagnostics.some(d => d.severity === 'error' && d.message.includes('inside an IF')));
  assert.ok(!diagnostics.some(d => d.severity === 'warning'));
});

test('all ERROR targets are required', () => {
  const error = block('ruler_error', { TARGET_COUNT: 2 }).input('MESSAGE', str()).input('FIELD_0', ref('model', 'Name'));
  assert.ok(validateRulesStructure([error]).some(d => d.message.includes('FIELD_1')));
});

test('only last-wins operations get duplicate warnings', () => {
  const a = block('ruler_access', { VALUE: 'Hidden' }), b = block('ruler_access', { VALUE: 'Required' });
  a.after(b);
  const root = block('ruler_rules').input('BODY', rule('Name', a));
  assert.ok(validateRulesStructure(all(root)).some(d => d.blockId === a.id && d.message.includes('overrides')));
  const x = block('ruler_min').input('VALUE', num(1)), y = block('ruler_min').input('VALUE', num(2));
  x.after(y);
  const second = block('ruler_rules').input('BODY', rule('Age', x));
  assert.ok(!validateRulesStructure(all(second)).some(d => d.message.includes('overrides')));
});

test('version 2 import round-trip', () => {
  const d = document();
  assert.deepEqual(parse(d), d);
});

test('import rejects unknown block type, fields and missing roots', () => {
  assert.throws(() => parse(document({ type: 'alien' })), /Unknown/);
  assert.throws(() => parse(document({ type: 'ruler_rules', fields: { LOST: 42 } })), /Unknown field/);
  assert.throws(() => parse(document({ type: 'ruler_number', fields: { VALUE: '1' } })), /root/);
});

test('import rejects extra serializers rather than silently discarding their data', () => {
  const d = document();
  d.workspace.customData = { important: 1 };
  assert.throws(() => parse(d), /lose data/);
});

test('import rejects duplicate IDs and invalid target count', () => {
  const d = document({ type: 'ruler_rules', id: 'same' });
  d.workspace.blocks.blocks.push({ type: 'ruler_string', id: 'same' });
  assert.throws(() => parse(d), /Duplicate/);
  const error = document();
  error.workspace.blocks.blocks.push({ type: 'ruler_error', fields: { TARGET_COUNT: 0 } });
  assert.throws(() => parse(error), /target count/);
});

test('import rejects excessive nesting', () => {
  const root = { type: 'ruler_rules' };
  let current = root;
  for (let i = 0; i < 105; i++) {
    const child = { type: 'ruler_if' };
    current.inputs = { [i ? 'DO' : 'BODY']: { block: child } };
    current = child;
  }
  assert.throws(() => parse(document(root)), /depth/);
});

test('import refuses unknown dropdown values instead of falling back to the first choice', () => {
  const d = document();
  d.workspace.blocks.blocks.push({ type: 'ruler_access', fields: { VALUE: 'Bogus' } });
  assert.throws(() => parse(d), /lose data/);
});

test('MAXLENGTH out of range is not silently clamped on import', () => {
  const d = document();
  d.workspace.blocks.blocks.push({ type: 'ruler_max_length', fields: { VALUE: 1e20 } });
  assert.throws(() => parse(d), /range/);
});

test('unsigned integer literal ranges are checked without rounding', () => {
  assert.equal(errors(typed('18446744073709551615', 'UInt64')).length, 0);
  assert.ok(errors(typed('18446744073709551616', 'UInt64')).length);
  assert.ok(errors(typed('-1', 'UInt32')).length);
  assert.equal(errors(typed('255', 'Byte')).length, 0);
  assert.ok(errors(typed('256', 'Byte')).length);
});

test('import rejects fields which the concrete collection block does not have', () => {
  const d = document();
  d.workspace.blocks.blocks.push({ type: 'ruler_collection_any', fields: { METHOD: 'SUM' } });
  assert.throws(() => parse(d), /Unknown field/);
});

test('import rejects extra state instead of dropping it', () => {
  const d = document();
  d.workspace.blocks.blocks.push({ type: 'ruler_error', fields: { TARGET_COUNT: 1 }, extraState: { targetCount: 1 } });
  assert.throws(() => parse(d), /extra state/);
});

test('import puts object initializer members after the count that creates them', () => {
  const d = document();
  d.workspace.blocks.blocks.push({ type: 'ruler_object', fields: { MEMBER_1: 'Text', MEMBER_0: 'Value', COUNT: 2, TYPE: JSON.stringify({ type: 'RulerListItem' }) } });
  assert.deepEqual(Object.keys(parse(d).workspace.blocks.blocks[1].fields), ['TYPE', 'COUNT', 'MEMBER_0', 'MEMBER_1']);
});

test('Sum does not invent an Enumerable overload for UInt32 sequences', () => {
  const selected = block('ruler_collection_select', { VARIABLE: 'n' }).input('COLLECTION', ref('model', 'Numbers')).input('SELECTOR', block('ruler_convert', { TYPE: JSON.stringify({ type: 'UInt32' }) }).input('VALUE', num(1)));
  const sum = block('ruler_collection_aggregate', { METHOD: 'Sum' }).input('COLLECTION', selected);
  assert.ok(errors(sum).length);
  assert.equal(semantic().infer(sum), undefined);
});

test('message blocks get generated keys from the field and the rule, numbered on collision', () => {
  const range = block('ruler_resource', { TEXT: 'Out of range' }), max = block('ruler_resource', { TEXT: 'Too big' }), again = block('ruler_resource', { TEXT: 'Also out of range' });
  const operations = block('ruler_range').input('MIN', num(1)).input('MAX', num(9)).input('MESSAGE', range)
    .after(block('ruler_max').input('VALUE', num(5)).input('MESSAGE', max)
      .after(block('ruler_range').input('MIN', num(2)).input('MAX', num(8)).input('MESSAGE', again)));
  block('ruler_rules').input('BODY', rule('Age', operations));
  const sem = semantic();
  assert.equal(sem.resourceKey(range), 'TestModel_Age_RANGE');
  assert.equal(sem.resourceKey(max), 'TestModel_Age_MAX');
  assert.equal(sem.resourceKey(again), 'TestModel_Age_RANGE1');
  assert.equal(errors(range).length, 0);
  assert.equal(sem.resourceKey(block('ruler_resource', { TEXT: 'loose' })), undefined);
});

test('a numbered key skips the key another list item already has', () => {
  const texts = [];
  const item = (value, text) => {
    const resource = block('ruler_resource', { TEXT: text });
    texts.push(resource);
    return block('ruler_list_item').input('VALUE', block('ruler_string', { VALUE: value })).input('TEXT', resource);
  };
  const list = (...items) => rule('Name', block('ruler_list').input('VALUE', items.reduce((result, value, i) => result.input('ITEM_' + i, value), block('ruler_new_list', { COUNT: items.length }))));
  block('ruler_rules').input('BODY', block('ruler_if').input('CONDITION', boolean())
    .input('DO', list(item('A', 'Alpha'), item('A1', 'A one'))).input('ELSE', list(item('A', 'Alternative alpha'))));
  const sem = semantic();
  assert.deepEqual(texts.map(resource => sem.resourceKey(resource)), ['TestModel_Name_A', 'TestModel_Name_A1', 'TestModel_Name_A2']);
});

test('a message needs text and a message input', () => {
  const empty = block('ruler_resource', { TEXT: ' ' });
  block('ruler_rules').input('BODY', rule('Age', block('ruler_range').input('MIN', num(1)).input('MAX', num(9)).input('MESSAGE', empty)));
  assert.ok(errors(empty).some(e => e.message.includes('text')));
  const misplaced = block('ruler_resource', { TEXT: 'x' });
  rule('Name', block('ruler_set_value').input('VALUE', misplaced));
  assert.ok(errors(misplaced).some(e => e.message.includes('message input')));
});

test('validation messages must be message resources', () => {
  const literal = block('ruler_range').input('MIN', num(1)).input('MAX', num(9)).input('MESSAGE', str());
  rule('Age', literal);
  assert.ok(errors(literal).length);
  const resource = block('ruler_range').input('MIN', num(1)).input('MAX', num(9)).input('MESSAGE', block('ruler_resource', { TEXT: 'Out of range' }));
  rule('Age', resource);
  assert.equal(errors(resource).length, 0);
});


test('rules use the existing ViewModelDescriptorForRules fields and canonical nullable collection types', () => {
  const { fieldReference, modelFields, modelType, enumValues } = require('../.rules-test-build/WebAppBuilder.Designer.Web/src/app/rules-designer/rules-types');
  const metadata = { ...rulesFixture, viewModel: { ...rulesFixture.viewModel, namespace: 'Demo' } };
  assert.deepEqual(modelType(metadata), { type: 'Complex', name: 'TestModel' });
  assert.equal(modelFields(metadata, modelType(metadata)), metadata.viewModel.fields);
  const people = metadata.viewModel.fields.find(field => field.name === 'People');
  const person = { type: 'Complex', name: 'Person' };
  assert.deepEqual(fieldReference(metadata, people), { ...person, collection: 'List' });
  assert.deepEqual(fieldReference(metadata, { ...people, isCollectionElementNullable: true, isNullable: true }), { ...person, isNullable: true, collection: 'List', isElementNullable: true });
  assert.equal(modelFields(metadata, person), people.type.properties);
  assert.deepEqual(enumValues(metadata, 'Status'), ['New', 'Done']);
});
