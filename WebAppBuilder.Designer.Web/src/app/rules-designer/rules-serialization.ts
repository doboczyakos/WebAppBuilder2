import { RuleBlock } from './rules-semantics';
import { isRecord } from './rules-workspace-document';

export class SerializedRuleBlock implements RuleBlock {
  readonly id: string;
  readonly type: string;
  readonly inputs = new Map<string, SerializedRuleBlock>();
  next: SerializedRuleBlock | null = null;

  constructor(readonly state: Record<string, unknown>, readonly parent: SerializedRuleBlock | null, id: string) {
    this.type = String(state['type']);
    this.id = typeof state['id'] === 'string' ? state['id'] : id;
  }

  getFieldValue(name: string): any { return isRecord(this.state['fields']) ? this.state['fields'][name] ?? null : null; }
  getParent(): SerializedRuleBlock | null { return this.parent; }
  getNextBlock(): SerializedRuleBlock | null { return this.next; }
  getInputTargetBlock(name: string): SerializedRuleBlock | null { return this.inputs.get(name) ?? null; }
  getChildren(_ordered: boolean): SerializedRuleBlock[] { return [...this.inputs.values(), ...(this.next ? [this.next] : [])]; }
}

export function readSerializedWorkspace(workspace: Record<string, unknown>): {
  roots: SerializedRuleBlock[];
  blocks: SerializedRuleBlock[];
} {
  const blocks: SerializedRuleBlock[] = [];

  function read(state: unknown, parent: SerializedRuleBlock | null): SerializedRuleBlock {
    if (!isRecord(state))
      throw new Error('Invalid serialized block.');
    const block = new SerializedRuleBlock(state, parent, '__block' + blocks.length);
    blocks.push(block);
    if (isRecord(state['inputs'])) {
      for (const [name, slot] of Object.entries(state['inputs'])) {
        if (isRecord(slot) && (slot['block'] || slot['shadow']))
          block.inputs.set(name, read(slot['block'] ?? slot['shadow'], block));
      }
    }
    if (isRecord(state['next']) && state['next']['block'])
      block.next = read(state['next']['block'], block);
    return block;
  }

  const container = workspace['blocks'];
  if (!isRecord(container) || !Array.isArray(container['blocks']))
    throw new Error('Missing serialized workspace blocks.');
  return { roots: container['blocks'].map(state => read(state, null)), blocks };
}
