import { blockInputs, dynamicInputs, RuleBlockKind, ruleBlocks } from './rule-blocks';
import { RuleBlock, RulesDiagnostic, statementContainer } from './rules-semantics';

const lastRuleWins = ['ruler_access', 'ruler_max_length', 'ruler_list', 'ruler_set_value'];

export function validateRulesStructure(blocks: RuleBlock[]): RulesDiagnostic[] {
  const diagnostics: RulesDiagnostic[] = [];
  const add = (block: RuleBlock, message: string, severity: 'error' | 'warning' = 'error') =>
    diagnostics.push({ severity, message, blockId: block.id });
  const kind = (block: RuleBlock) => ruleBlocks.get(block.type)?.kind;
  const roots = blocks.filter(block => block.type === 'ruler_rules');
  if (roots.length !== 1) diagnostics.push({ severity: 'error', message: `The workspace must contain exactly one RULES root, but contains ${roots.length}.` });
  for (const block of blocks) {
    if (!block.getParent() && block.type !== 'ruler_rules') add(block, 'This block is not connected to the RULES root.');
    if (block.type === 'ruler_rules' && block.getParent()) add(block, 'RULES must be a top-level root.');
    if (kind(block) === undefined) {
      add(block, `Unknown rule block: ${block.type}.`);
      continue;
    }
    const optional = kind(block) === RuleBlockKind.Operation ? 'MESSAGE' : undefined;
    for (const input of blockInputs(block.type))
      if (input !== optional && !block.getInputTargetBlock(input)) add(block, `The ${input.toLowerCase().replaceAll('_', ' ')} input is required.`);
    for (const input of dynamicInputs.get(block.type)?.(block) ?? [])
      if (input !== optional && !block.getInputTargetBlock(input)) add(block, `${input} input is required.`);
    const container = statementContainer(block);
    if (kind(block) === RuleBlockKind.Statement && container && !['ruler_rules', 'ruler_if', 'ruler_foreach'].includes(container.type))
      add(block, 'A structural block can only occur in RULES, IF or FOREACH.');
    if (kind(block) === RuleBlockKind.Operation && container?.type !== 'ruler_rule') add(block, 'This operation must be inside RULE.');
    if (block.type === 'ruler_error') {
      const count = Number(block.getFieldValue('TARGET_COUNT') ?? 1);
      if (!Number.isInteger(count) || count < 1 || count > 32) add(block, 'ERROR needs between 1 and 32 target properties.');
      let ancestor = container;
      while (ancestor && ancestor.type !== 'ruler_if') ancestor = statementContainer(ancestor);
      if (!ancestor) add(block, 'ERROR must be inside an IF, otherwise it always reports the error.');
    }
    if (block.type === 'ruler_rule') {
      const groups = new Map<string, RuleBlock[]>();
      for (let child = block.getInputTargetBlock('BODY'); child; child = child.getNextBlock()) {
        if (kind(child) !== RuleBlockKind.Operation) add(child, 'Only validation/operation blocks are allowed in RULE.');
        const group = groups.get(child.type) ?? [];
        group.push(child);
        groups.set(child.type, group);
      }
      if (!groups.size) add(block, 'This RULE does not contain any field rules.', 'warning');
      for (const type of lastRuleWins)
        for (const overridden of (groups.get(type) ?? []).slice(0, -1)) add(overridden, `A later ${ruleBlocks.get(type)?.label} rule overrides this one.`, 'warning');
    }
  }
  return diagnostics;
}
