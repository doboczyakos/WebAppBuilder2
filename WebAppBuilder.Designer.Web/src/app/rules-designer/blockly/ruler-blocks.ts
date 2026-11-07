import * as Blockly from 'blockly/core';
import { expressionOperations, listItemType, selectableTypes, selectedType } from '../expression-operations';
import { blockInputs, checks, dynamicInputs, ruleBlocks, ruleToolbox } from '../rule-blocks';
import { RuleBlock, RulesSemantics } from '../rules-semantics';
import { enumNames, enumValues, intType, isType, RulesType, RulesTypeReference, stringType, typeKey, withNullable } from '../rules-types';
import { registerRulerConnectionChecker } from './ruler-connection-checker';
import { getRulesResourceEditor, getRulesSemantics } from './rules-context';

type Choices = [string, string][];

const noSelection = '__no_property__';
const itself: [string, string] = ['(the value itself)', '__self__'];
const pencilIcon = 'data:image/svg+xml;utf8,' + encodeURIComponent('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 16 16"><path fill="#ffffff" d="M11.6 1.4 14.6 4.4 5.5 13.5H2.5V10.5Z"/><path fill="#ffffff" d="M2 15h12v1H2z"/></svg>');
let registered = false;

export function registerRulerBlocks(): void {
  if (registered)
    return;
  registerRulerConnectionChecker();
  Blockly.fieldRegistry.register('ruler_variable', VariableField);
  Blockly.fieldRegistry.register('ruler_choice', ChoiceField);
  for (const [type, definition] of ruleBlocks) {
    Blockly.Blocks[type] = {
      init: function(this: Blockly.Block) {
        this.jsonInit(definition);
        if (dynamicInputs.has(type))
          followFields(this);
        shapes[type]?.(this);
      }
    };
  }
  registered = true;
}

class VariableField extends Blockly.FieldTextInput {
  constructor(name: string) {
    super(name, function(this: Blockly.FieldTextInput, next: string) {
      const owner = this.getSourceBlock();
      const previous = this.getValue();
      const semantics = owner && getRulesSemantics(owner.workspace);
      if (!owner || !semantics || !previous || previous === next)
        return next;
      const references = owner.workspace.getBlocksByType('ruler_model_property', false).filter(block =>
        block.getFieldValue('ROOT') === previous &&
        semantics.bindings(block).some(binding => binding.name === previous && binding.ownerId === owner.id && (binding.declarationField ?? 'VARIABLE') === this.name));
      grouped(() => references.forEach(reference => reference.setFieldValue(next, 'ROOT')));
      return next;
    });
  }

  static override fromJson(options: Blockly.FieldTextInputFromJsonConfig): VariableField {
    return new this(options.text ?? 'item');
  }
}

class ChoiceField extends Blockly.FieldDropdown {
  private pending?: string;

  constructor(source: string) {
    super(function(this: Blockly.FieldDropdown) {
      const block = this.getSourceBlock();
      const semantics = block && getRulesSemantics(block.workspace);
      const available = block && semantics ? choices[source](block, semantics) : unbound[source] ?? [];
      const current = (this as ChoiceField).pending ?? this.getValue();
      const result: Choices = available.length ? [...available] : [['(select a value)', noSelection]];
      if (current && !result.some(option => option[1] === current))
        result.push([`(unavailable: ${current})`, current]);
      return result;
    });
  }

  static override fromJson(options: Blockly.FieldDropdownFromJsonConfig & { source: string }): ChoiceField {
    return new this(options.source);
  }

  protected override doValueUpdate_(newValue: string): void {
    this.pending = newValue;
    this.getOptions(false);
    super.doValueUpdate_(newValue);
    this.pending = undefined;
  }

  protected override doClassValidation_(newValue?: string): string | null {
    return typeof newValue === 'string' && newValue.length <= 2048 ? newValue : null;
  }
}

const choices: Record<string, (block: Blockly.Block, semantics: RulesSemantics) => Choices> = {
  bindings: (block, semantics) => same(semantics.bindings(block).map(binding => binding.name)),
  paths: (block, semantics) => [itself, ...semantics.paths(block, String(block.getFieldValue('ROOT') ?? 'model')).map((path): [string, string] => [path.label, path.path])],
  enums: (_, semantics) => same(enumNames(semantics.metadata)),
  enumValues: (block, semantics) => same(enumValues(semantics.metadata, String(block.getFieldValue('TYPE')))),
  externalMethods: (_, semantics) => (semantics.metadata.externalDependencies ?? []).flatMap(dependency => dependency.methods.map((method): [string, string] => [method.id.replace(/^.*?(\w+\.\w+\()/, '$1'), method.id])),
  members: (block, semantics) => same(semantics.members(semantics.infer(block.getInputTargetBlock('TARGET'))).map(member => member.name)),
  writableMembers: (block, semantics) => same(semantics.members(selectedType(block.getFieldValue('TYPE'))).filter(member => member.canWrite).map(member => member.name)),
  types: (_, semantics) => typeChoices(selectableTypes(semantics.metadata), false),
  nullableTypes: (_, semantics) => typeChoices(selectableTypes(semantics.metadata), true)
};

const unbound: Record<string, Choices> = {
  bindings: same(['model']),
  paths: [itself],
  types: typeChoices([stringType, intType, listItemType], false),
  nullableTypes: typeChoices([stringType, intType, listItemType], true)
};

function same(names: string[]): Choices {
  return names.map(name => [name, name]);
}

function typeChoices(types: RulesTypeReference[], nullable: boolean): Choices {
  return types.flatMap(type => {
    const name = type.name ?? type.type;
    const plain: Choices = [[name, typeKey(type)]];
    return nullable && !isType(type, RulesType.Object) ? [...plain, [name + '?', typeKey(withNullable(type, true))]] : plain;
  });
}

const shapes: Record<string, (block: Blockly.Block) => void> = {
  ruler_resource: block => {
    block.inputList[0].appendField(new Blockly.FieldImage(pencilIcon, 12, 12, 'edit', () => getRulesResourceEditor(block.workspace)?.edit(block)));
    block.inputList[1].setVisible(false);
    block.setTooltip(() => String(block.getFieldValue('TEXT') ?? '') || 'A text stored as a resource. Its key comes from the field and the rule or the list item; the text is edited in the Resources panel.');
  },
  ruler_external_call: block => block.getField('METHOD')?.setValidator((next: string) => {
    const semantics = getRulesSemantics(block.workspace);
    const found = semantics?.externalMethod(withFields(block, { METHOD: next }));
    if (found)
      block.setFieldValue(found.method.parameters.length, 'ARG_COUNT');
    updateInputs(block, { METHOD: next });
    return next;
  })
};

function followFields(block: Blockly.Block): void {
  for (const field of block.inputList.flatMap(input => input.fieldRow)) {
    const name = field.name;
    if (name && !(field instanceof VariableField)) {
      field.setValidator((next: string | number) => {
        updateInputs(block, { [name]: next });
        return next;
      });
    }
  }
  const count = block.getField('COUNT');
  if (count) {
    const line = count.getParentInput();
    count.setEnabled(false);
    line.insertFieldAt(line.fieldRow.indexOf(count), step(-1));
    line.appendField(step(1));
  }
  block.getField('ARG_COUNT')?.setEnabled(false);
  updateInputs(block);
}

function step(delta: number): Blockly.FieldImage {
  const path = delta < 0 ? 'M3 8h10' : 'M3 8h10M8 3v10';
  const icon = `data:image/svg+xml,${encodeURIComponent(`<svg xmlns="http://www.w3.org/2000/svg" width="16" height="16"><path d="${path}" stroke="#fff" stroke-width="2" stroke-linecap="round"/></svg>`)}`;
  return new Blockly.FieldImage(icon, 16, 16, delta < 0 ? '-' : '+', field => {
    const block = field.getSourceBlock();
    if (block)
      grouped(() => block.setFieldValue(Number(block.getFieldValue('COUNT')) + delta, 'COUNT'));
  });
}

function grouped(action: () => void): void {
  const group = Blockly.Events.getGroup();
  if (!group)
    Blockly.Events.setGroup(true);
  try {
    action();
  } finally {
    if (!group)
      Blockly.Events.setGroup(false);
  }
}

function withFields(block: Blockly.Block, fields: Record<string, string | number>): RuleBlock {
  return {
    id: block.id,
    type: block.type,
    getFieldValue: name => fields[name] ?? block.getFieldValue(name),
    getParent: () => block.getParent(),
    getNextBlock: () => block.getNextBlock(),
    getInputTargetBlock: name => block.getInputTargetBlock(name),
    getChildren: ordered => block.getChildren(ordered)
  };
}

function updateInputs(block: Blockly.Block, fields: Record<string, string | number> = {}): void {
  const dynamic = dynamicInputs.get(block.type)?.(withFields(block, fields), getRulesSemantics(block.workspace)) ?? [];
  const kept = [...blockInputs(block.type), ...dynamic];
  for (const input of [...block.inputList]) {
    if (input.type === Blockly.inputs.inputTypes.VALUE && !kept.includes(input.name)) {
      block.getInputTargetBlock(input.name)?.unplug();
      block.removeInput(input.name);
    }
  }
  for (const name of dynamic) {
    if (!block.getInput(name))
      addInput(block, name);
  }
}

function addInput(block: Blockly.Block, name: string): void {
  const index = name.substring(name.indexOf('_') + 1);
  if (name === 'MESSAGE') {
    block.appendValueInput(name).setCheck(checks.resource).appendField('message');
  } else if (block.type === 'ruler_error') {
    block.appendValueInput(name).setCheck(checks.field).appendField(`field ${Number(index) + 1}`);
  } else {
    const input = block.appendValueInput(name).setCheck(checks.expression).appendField(name);
    if (block.type === 'ruler_object')
      input.appendField<string>(new ChoiceField('writableMembers'), 'MEMBER_' + index);
  }
}

export function createInitialRulesWorkspace(workspace: Blockly.WorkspaceSvg): Blockly.BlockSvg {
  const root = workspace.newBlock('ruler_rules') as Blockly.BlockSvg;
  root.initSvg();
  root.render();
  root.moveBy(40, 40);
  lockRulesRoots(workspace);
  return root;
}

export function lockRulesRoots(workspace: Blockly.Workspace): void {
  for (const root of workspace.getBlocksByType('ruler_rules', false)) {
    root.setDeletable(false);
    root.setMovable(false);
  }
}

export function createRulerToolbox(): Blockly.utils.toolbox.ToolboxDefinition {
  const resource = { block: { type: 'ruler_resource' } };
  const item = { TEXT: resource };
  const list = { VALUE: { block: { type: 'ruler_new_list', inputs: { ITEM_0: { block: { type: 'ruler_list_item', inputs: item } } } } } };
  return {
    kind: 'categoryToolbox',
    contents: ruleToolbox.map(category => ({
      kind: 'category' as const,
      name: category.name,
      colour: String(category.colour),
      contents: [
        ...Object.keys(category.blocks ?? {}).map(type => ({
          kind: 'block' as const,
          type,
          inputs: type === 'ruler_list' ? list : type === 'ruler_list_item' ? item : blockInputs(type).includes('MESSAGE') ? { MESSAGE: resource } : undefined
        })),
        ...expressionOperations.filter(operation => category.operations?.includes(operation.category))
          .map(operation => ({ kind: 'block' as const, type: 'ruler_call', fields: { OPERATION: operation.id } }))
      ]
    }))
  };
}
