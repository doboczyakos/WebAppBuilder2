const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const fixtures = require('./rules-case-fixtures.cjs');

const {
  createRulesProgram,
  createBlocklyWorkspace
} = require('../.rules-test-build/WebAppBuilder.Designer.Web/src/app/rules-designer/blockly/rules-program-adapter');

for (const fixture of fixtures.cases) {
  test('program round trip: ' + fixture.name, () => {
    const first = createRulesProgram(fixture.workspace, fixtures.metadata);
    assert.ok(first.program, JSON.stringify(first.diagnostics));
    const workspace = createBlocklyWorkspace(first.program, fixtures.metadata);
    const second = createRulesProgram(workspace, fixtures.metadata);
    assert.ok(second.program, JSON.stringify(second.diagnostics));
    assert.deepEqual(second.program, first.program);
    assertIndependent(first.program);
  });
}

for (const fixture of fixtures.rejected) {
  test('rejected like RuLeR rejects it: ' + fixture.name, () => {
    const result = createRulesProgram(fixture.workspace, fixtures.metadata);
    assert.ok(!result.program && result.diagnostics.some(diagnostic => diagnostic.severity === 'error'), JSON.stringify(result.diagnostics));
  });
}

test('external calls use the interface and method signature, not a Blockly operation id', () => {
  const fixture = fixtures.cases.find(fixture => fixture.name === 'nested dependency calls');
  const result = createRulesProgram(fixture.workspace, fixtures.metadata);
  const call = result.program.statements[0].operations[0].value;
  assert.equal(call.expressionType, 'call');
  assert.equal(call.method.dispatch, 'External');
  assert.equal(call.method.dependency, fixtures.metadata.externalDependencies[0].name);
  assert.equal(call.method.name, 'Compute');
  assert.equal(call.arguments[0].method.name, 'Compute');
});

test('a RuLeR List object opens with fixed List and ListItem types and keeps its program', () => {
  const item = fixtures.B('ruler_list_item', {}, { VALUE: fixtures.str('A'), TEXT: fixtures.msg('Alpha') });
  const generic = fixtures.B('ruler_object', { TYPE: fixtures.key(fixtures.tr('RulerList')), COUNT: 1, MEMBER_0: 'Items' }, { VALUE_0: fixtures.array(fixtures.tr('RulerListItem'), item) });
  const fixed = fixtures.B('ruler_new_list', { COUNT: 1 }, { ITEM_0: item });
  const program = value => {
    const result = createRulesProgram(fixtures.workspace(fixtures.rule(fixtures.P('String'), fixtures.B('ruler_list', {}, { VALUE: value }))), fixtures.metadata);
    assert.ok(result.program, JSON.stringify(result.diagnostics));
    return result.program;
  };
  assert.deepEqual(program(fixed), program(generic));
  const rule = createBlocklyWorkspace(program(generic), fixtures.metadata).blocks.blocks[0].inputs.BODY.block;
  assert.equal(rule.inputs.BODY.block.inputs.VALUE.block.type, 'ruler_new_list');
});

test('reference identity and order do not depend on block ids or coordinates', () => {
  const original = fixtures.cases.find(fixture => fixture.name === 'if else').workspace;
  const changed = structuredClone(original);
  changed.blocks.blocks[0].x = 500;
  changed.blocks.blocks[0].y = -100;
  changed.blocks.blocks[0].id = 'another-editor-id';
  assert.deepEqual(createRulesProgram(changed, fixtures.metadata).program,
    createRulesProgram(original, fixtures.metadata).program);
});

test('disabled blocks cannot silently become executable rules', () => {
  const workspace = fixtures.workspace(fixtures.set('Value8', fixtures.num(1)));
  workspace.blocks.blocks[0].inputs.BODY.block.enabled = false;
  assert.equal(createRulesProgram(workspace, fixtures.metadata).program, undefined);
});

test('a dependency removed from metadata cannot be silently discarded on load', () => {
  const fixture = fixtures.cases.find(fixture => fixture.name === 'nested dependency calls');
  const result = createRulesProgram(fixture.workspace, fixtures.metadata);
  assert.throws(() => createBlocklyWorkspace(result.program, { ...fixtures.metadata, externalDependencies: [] }));
});

test('the browser sources contain no C# generator or native builder API', () => {
  const root = path.resolve(__dirname, '../src');
  const forbidden = /generateRulesCSharp|global::|WithCompareValidation|WithMinValue|IRulesBuilder|CustomRules</;
  for (const file of sourceFiles(root, '.ts')) {
    assert.doesNotMatch(fs.readFileSync(file, 'utf8'), forbidden, file);
  }
});

test('server and contract sources contain no Blockly representation', () => {
  const root = path.resolve(__dirname, '../..');
  for (const project of ['WebAppBuilder.Designer.CSharp', 'WebAppBuilder.Designer.Core/SourceCode']) {
    for (const file of sourceFiles(path.join(root, project), '.cs')) {
      assert.doesNotMatch(fs.readFileSync(file, 'utf8'), /ruler_[a-z]|Blockly|languageVersion|extraState|shapeFields/, file);
    }
  }
});

test('checked-in neutral fixtures match the client adapter', () => {
  const file = path.resolve(__dirname, '../../WebAppBuilder.Designer.Test/TestData/RulesRoundTrip/programs.json');
  const expected = fixtures.cases.map(fixture => ({
    name: fixture.name,
    program: createRulesProgram(fixture.workspace, fixtures.metadata).program
  }));
  assert.deepEqual(JSON.parse(fs.readFileSync(file, 'utf8')), expected);
});

function assertIndependent(value) {
  if (!value || typeof value !== 'object') {
    return;
  }
  for (const [key, child] of Object.entries(value)) {
    assert.ok(!['inputs', 'next', 'extraState', 'shapeFields', 'languageVersion', 'workspace', 'blockId'].includes(key), key);
    assertIndependent(child);
  }
}

function sourceFiles(folder, extension) {
  return fs.readdirSync(folder, { withFileTypes: true }).flatMap(entry => {
    const file = path.join(folder, entry.name);
    if (entry.isDirectory()) {
      return ['bin', 'obj'].includes(entry.name) ? [] : sourceFiles(file, extension);
    }
    return entry.name.endsWith(extension) ? [file] : [];
  });
}
