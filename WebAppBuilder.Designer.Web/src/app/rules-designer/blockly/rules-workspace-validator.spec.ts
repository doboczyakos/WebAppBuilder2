import * as Blockly from 'blockly/core';
import * as En from 'blockly/msg/en';
import { registerRulerBlocks } from './ruler-blocks';
import { setRulesModel, restoreRulesWorkspace, getRulesSemantics } from './rules-context';
import { RulerConnectionChecker } from './ruler-connection-checker';
import { validateRulesWorkspace } from './rules-workspace-validator';
import { RulesSemantics } from '../rules-semantics';
import { rulesFixture } from '../testing/rules-fixture';
import { RulesType, typeKey, typeRef } from '../rules-types';

Blockly.setLocale(En);
registerRulerBlocks();

describe('RuLeR with real Blockly connections/serialization', () => {
  let workspace: Blockly.Workspace;
  beforeEach(() => {
    workspace = new Blockly.Workspace();
    setRulesModel(workspace, rulesFixture);
  });
  afterEach(() => workspace.dispose());

  function reference(root: string, path: string) {
    const block = workspace.newBlock('ruler_model_property');
    block.setFieldValue(root, 'ROOT');
    block.setFieldValue(path, 'PROPERTY');
    return block;
  }

  function input(parent: Blockly.Block, name: string, child: Blockly.Block) {
    parent.getInput(name)!.connection!.connect(child.outputConnection ?? child.previousConnection!);
  }

  it('detects root-level ERROR even after an IF sibling', () => {
    const root = workspace.newBlock('ruler_rules'), branch = workspace.newBlock('ruler_if'), error = workspace.newBlock('ruler_error');
    input(root, 'BODY', branch);
    branch.nextConnection!.connect(error.previousConnection!);
    expect(validateRulesWorkspace(workspace).some(d => d.blockId === error.id && d.message.includes('inside an IF'))).toBeTrue();
    expect(new RulerConnectionChecker().doTypeChecks(branch.nextConnection!, error.previousConnection!)).toBeFalse();
  });
  it('rejects ERROR in a FOREACH without an enclosing IF in the custom checker', () => {
    const root = workspace.newBlock('ruler_rules'), loop = workspace.newBlock('ruler_foreach'), error = workspace.newBlock('ruler_error');
    input(root, 'BODY', loop);
    expect(new RulerConnectionChecker().doTypeChecks(loop.getInput('DO')!.connection!, error.previousConnection!)).toBeFalse();
  });
  it('accepts ERROR in a FOREACH inside an IF in the custom checker', () => {
    const root = workspace.newBlock('ruler_rules'), branch = workspace.newBlock('ruler_if'), loop = workspace.newBlock('ruler_foreach'), error = workspace.newBlock('ruler_error');
    input(root, 'BODY', branch);
    input(branch, 'DO', loop);
    expect(new RulerConnectionChecker().doTypeChecks(loop.getInput('DO')!.connection!, error.previousConnection!)).toBeTrue();
  });
  it('rejects a String for an IF predicate in the custom checker', () => {
    const branch = workspace.newBlock('ruler_if'), text = workspace.newBlock('ruler_string');
    expect(new RulerConnectionChecker().doTypeChecks(branch.getInput('CONDITION')!.connection!, text.outputConnection!)).toBeFalse();
  });
  it('serializes and restores multiple ERROR targets', () => {
    const error = workspace.newBlock('ruler_error');
    error.setFieldValue(2, 'TARGET_COUNT');
    input(error, 'FIELD_0', reference('model', 'Name'));
    input(error, 'FIELD_1', reference('model', 'Age'));
    const state = Blockly.serialization.workspaces.save(workspace);
    restoreRulesWorkspace(workspace, () => Blockly.serialization.workspaces.load(state, workspace));
    const restored = workspace.getBlocksByType('ruler_error', false)[0];
    expect(restored.getInputTargetBlock('FIELD_1')!.getFieldValue('PROPERTY')).toBe('Age');
  });
  it('preserves unknown saved dropdown selections for diagnostics', () => {
    const field = reference('missingIterator', 'Gone');
    const state = Blockly.serialization.workspaces.save(workspace);
    restoreRulesWorkspace(workspace, () => Blockly.serialization.workspaces.load(state, workspace));
    const restored = workspace.getBlockById(field.id)!;
    expect(restored.getFieldValue('ROOT')).toBe('missingIterator');
    expect(restored.getFieldValue('PROPERTY')).toBe('Gone');
    expect(new RulesSemantics(rulesFixture).validate(restored).length).toBeGreaterThan(0);
  });
  it('restores a typed lambda regardless of input deserialization order', () => {
    const lambda = workspace.newBlock('ruler_collection_any_where');
    lambda.setFieldValue('p', 'VARIABLE');
    input(lambda, 'COLLECTION', reference('model', 'People'));
    const comparison = workspace.newBlock('ruler_comparison');
    input(lambda, 'PREDICATE', comparison);
    input(comparison, 'LEFT', reference('p', 'Age'));
    const number = workspace.newBlock('ruler_number');
    number.setFieldValue('18', 'VALUE');
    input(comparison, 'RIGHT', number);
    const state = Blockly.serialization.workspaces.save(workspace);
    restoreRulesWorkspace(workspace, () => Blockly.serialization.workspaces.load(state, workspace));
    const restored = workspace.getBlockById(lambda.id)!;
    const value = restored.getInputTargetBlock('PREDICATE')!.getInputTargetBlock('LEFT')!;
    expect(new RulesSemantics(rulesFixture).infer(value)?.type).toBe(RulesType.Int32);
  });
  it('constructs every toolbox block using the real Blockly API', () => {
    for (const name of Object.keys(Blockly.Blocks).filter(name => name.startsWith('ruler_')))
      expect(() => workspace.newBlock(name)).not.toThrow();
  });
  it('renames references bound to a loop, not same-name sibling loops', () => {
    const loop = workspace.newBlock('ruler_foreach');
    loop.setFieldValue('p', 'VARIABLE');
    input(loop, 'COLLECTION', reference('model', 'People'));
    const rule = workspace.newBlock('ruler_rule');
    input(loop, 'DO', rule);
    const field = reference('p', 'Name');
    input(rule, 'FIELD', field);
    loop.setFieldValue('person', 'VARIABLE');
    expect(field.getFieldValue('ROOT')).toBe('person');
    expect(getRulesSemantics(workspace)!.infer(field)?.type).toBe(RulesType.String);
  });
  it('restores dynamic array inputs before connecting their values', () => {
    const array = workspace.newBlock('ruler_array');
    array.setFieldValue(typeKey(typeRef(RulesType.Int32)), 'TYPE');
    array.setFieldValue(2, 'COUNT');
    const one = workspace.newBlock('ruler_number'), two = workspace.newBlock('ruler_number');
    one.setFieldValue('1', 'VALUE');
    two.setFieldValue('2', 'VALUE');
    input(array, 'ITEM_0', one);
    input(array, 'ITEM_1', two);
    const state = Blockly.serialization.workspaces.save(workspace);
    restoreRulesWorkspace(workspace, () => Blockly.serialization.workspaces.load(state, workspace));
    expect(workspace.getBlockById(array.id)!.getInputTargetBlock('ITEM_1')!.getFieldValue('VALUE')).toBe('2');
  });
  it('changing a dynamic shape unplugs values instead of destroying them', () => {
    const array = workspace.newBlock('ruler_array');
    array.setFieldValue(2, 'COUNT');
    const text = workspace.newBlock('ruler_string');
    input(array, 'ITEM_1', text);
    array.setFieldValue(1, 'COUNT');
    expect(workspace.getBlockById(text.id)).toBe(text);
    expect(text.getParent()).toBeNull();
  });
  it('does not share metadata between workspaces', () => {
    const other = new Blockly.Workspace();
    try {
      setRulesModel(other, { ...rulesFixture, viewModel: { ...rulesFixture.viewModel, fields: [] } });
      expect(getRulesSemantics(workspace)!.infer(reference('model', 'Amount'))?.type).toBe(RulesType.Decimal);
      expect(getRulesSemantics(other)!.metadata.viewModel.fields).toEqual([]);
    } finally { other.dispose(); }
  });
  it('keeps the argument count of an external call read-only', () => {
    const net = { id: 'IPrices.Net(decimal)', name: 'Net', parameters: [{ name: 'gross', type: typeRef(RulesType.Decimal) }], returnType: typeRef(RulesType.Decimal), isAsync: false };
    setRulesModel(workspace, { ...rulesFixture, externalDependencies: [{ name: 'IPrices', methods: [net] }] });
    const call = workspace.newBlock('ruler_external_call');
    call.setFieldValue(net.id, 'METHOD');
    expect(call.getFieldValue('ARG_COUNT')).toBe(1);
    expect(call.getInput('ARG_0')).not.toBeNull();
    expect(call.getField('ARG_COUNT')!.isCurrentlyEditable()).toBeFalse();
  });
});
