import * as Blockly from 'blockly/core';
import { RulesDiagnostic, RulesSemantics } from '../rules-semantics';
import { numericKeyword } from '../rules-types';
import { getRulesModel, getRulesSemantics } from './rules-context';
import { createRulesProgram } from './rules-program-adapter';
export type { RulesDiagnostic } from '../rules-semantics';

export function validateRulesWorkspace(workspace: Blockly.Workspace): RulesDiagnostic[] {
  const state = Blockly.serialization.workspaces.save(workspace) as Record<string, unknown>;
  const diagnostics = createRulesProgram(state, getRulesModel(workspace)!).diagnostics;
  showRulesDiagnostics(workspace, diagnostics);
  return diagnostics;
}

export function showRulesDiagnostics(workspace: Blockly.Workspace, diagnostics: RulesDiagnostic[]): void {
  const blocks = workspace.getAllBlocks(false);
  const semantics = getRulesSemantics(workspace);
  if (semantics) labelBlocks(blocks, semantics);
  const messages = new Map<string, string[]>();
  for (const diagnostic of diagnostics) if (diagnostic.blockId) {
    const items = messages.get(diagnostic.blockId) ?? [];
    items.push(diagnostic.message);
    messages.set(diagnostic.blockId, items);
  }
  for (const block of blocks) block.setWarningText(messages.get(block.id)?.join('\n') ?? null, 'ruler');
}

function labelBlocks(blocks: Blockly.Block[], semantics: RulesSemantics): void {
  Blockly.Events.disable();
  try {
    for (const block of blocks) {
      const field = block.type === 'ruler_number' ? 'TYPE' : block.type === 'ruler_resource' ? 'KEY' : undefined;
      if (!field) continue;
      const label = field === 'TYPE' ? numericKeyword(semantics.infer(block)) : semantics.resourceKey(block) ?? '(not attached)';
      if (block.getFieldValue(field) !== label) block.setFieldValue(label, field);
    }
  } finally {
    Blockly.Events.enable();
  }
}
