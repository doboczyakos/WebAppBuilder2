import * as Blockly from 'blockly/core';
import { RulesModel } from '../rules-types';
import { RulesSemantics } from '../rules-semantics';

const metadataByWorkspace = new WeakMap<Blockly.Workspace, RulesModel>();

export function setRulesModel(workspace: Blockly.Workspace, metadata: RulesModel): void {
  metadataByWorkspace.set(workspace, metadata);
  if (workspace instanceof Blockly.WorkspaceSvg) {
    const flyoutWorkspace = workspace.getFlyout()?.getWorkspace();
    if (flyoutWorkspace) metadataByWorkspace.set(flyoutWorkspace, metadata);
  }
}

export function getRulesModel(workspace: Blockly.Workspace): RulesModel | undefined {
  return metadataByWorkspace.get(workspace);
}

export function getRulesSemantics(workspace: Blockly.Workspace): RulesSemantics | undefined {
  const metadata = getRulesModel(workspace);
  return metadata && new RulesSemantics(metadata);
}

export interface RulesResourceEditor {
  edit(block: Blockly.Block): void;
}

const editorByWorkspace = new WeakMap<Blockly.Workspace, RulesResourceEditor>();

export function setRulesResourceEditor(workspace: Blockly.Workspace, editor: RulesResourceEditor): void {
  editorByWorkspace.set(workspace, editor);
}

export function getRulesResourceEditor(workspace: Blockly.Workspace): RulesResourceEditor | undefined {
  return editorByWorkspace.get(workspace);
}

const restoring = new WeakSet<Blockly.Workspace>();
export function isRestoringRulesWorkspace(workspace: Blockly.Workspace): boolean { return restoring.has(workspace); }

export function restoreRulesWorkspace(workspace: Blockly.Workspace, action: () => void): void {
  restoring.add(workspace);
  try { action(); } finally { restoring.delete(workspace); }
}
