import { blockFields, blockInputs, dynamicInputs, RuleBlockKind, ruleBlocks, valueInputs } from './rule-blocks';
import { RuleBlock } from './rules-semantics';

export const rulesWorkspaceDocumentVersion = 2;

export interface RulesWorkspaceDocument {
  version: number;
  projectId: number;
  viewModelName: string;
  workspace: Record<string, unknown>;
}

export function createRulesWorkspaceDocument(projectId: number, viewModelName: string,
  workspace: Record<string, unknown>): RulesWorkspaceDocument {
  return { version: rulesWorkspaceDocumentVersion, projectId, viewModelName, workspace };
}

export function parseRulesWorkspaceDocument(json: string): RulesWorkspaceDocument {
  const value: unknown = JSON.parse(json);
  if (!isRecord(value)) throw new Error('The selected file does not contain a rules workspace document.');
  if (value['version'] !== rulesWorkspaceDocumentVersion)
    throw new Error(`Unsupported rules workspace version: ${String(value['version'])}.`);
  const projectId = value['projectId'], viewModelName = value['viewModelName'], workspace = value['workspace'];
  if (typeof projectId !== 'number' || !Number.isSafeInteger(projectId) || projectId <= 0 ||
    typeof viewModelName !== 'string' || !viewModelName.trim() || !isRecord(workspace))
    throw new Error('The selected rules workspace document is incomplete.');
  const container = workspace['blocks'];
  if (!isRecord(container) || !Array.isArray(container['blocks'])) throw new Error('Missing workspace blocks.');
  for (const key of Object.keys(workspace))
    if (key !== 'blocks') throw new Error(`Unsupported workspace section '${key}'; import would lose data.`);
  let count = 0, roots = 0;
  const ids = new Set<string>();
  const visit = (raw: unknown, depth: number): void => {
    if (++count > 2000 || depth > 100) throw new Error('Workspace size/depth limit exceeded.');
    const definition = isRecord(raw) ? ruleBlocks.get(String(raw['type'])) : undefined;
    if (!isRecord(raw) || !definition)
      throw new Error(`Unknown or malformed block: ${isRecord(raw) ? String(raw['type']) : '?'}.`);
    const type = String(raw['type']);
    if (definition.kind === RuleBlockKind.Root) roots++;
    if (raw['id'] !== undefined) {
      if (typeof raw['id'] !== 'string' || ids.has(raw['id'])) throw new Error('Duplicate or invalid block ID.');
      ids.add(raw['id']);
    }
    if (raw['fields'] !== undefined && !isRecord(raw['fields'])) throw new Error('Malformed block fields.');
    if (raw['inputs'] !== undefined && !isRecord(raw['inputs'])) throw new Error('Malformed block inputs.');
    const fields = (raw['fields'] ?? {}) as Record<string, unknown>;
    const inputs = (raw['inputs'] ?? {}) as Record<string, unknown>;
    if (raw['extraState'] !== undefined) throw new Error(`Unexpected extra state for '${type}'.`);
    const shape: RuleBlock = { id: '', type, getFieldValue: name => fields[name], getParent: () => null, getNextBlock: () => null, getInputTargetBlock: () => null, getChildren: () => [] };
    const members = type === 'ruler_object' ? (dynamicInputs.get(type)?.(shape) ?? []).map(input => input.replace('VALUE', 'MEMBER')) : [];
    const allowedFields = [...blockFields(type).map(field => String(field.name)), ...members];
    for (const [name, value] of Object.entries(fields)) {
      const field = definition.args0.find(argument => argument.name === name);
      if (!allowedFields.includes(name))
        throw new Error(`Unknown field '${name}' on '${type}'; import would lose data.`);
      if (field?.type === 'field_number') {
        if (typeof value !== 'number' || !Number.isInteger(value) || value < Number(field.min) || value > Number(field.max))
          throw new Error(`The ${name.toLowerCase().replaceAll('_', ' ')} of ${type} is outside its supported range.`);
      } else if (typeof value !== 'string' || value.length > (name === 'TEXT' ? 4096 : 2048)) {
        throw new Error(`Invalid ${type}.${name} field value.`);
      } else if (field?.options && !field.options.some(option => option[1] === value)) {
        throw new Error(`Unknown ${type}.${name} value; import would lose data.`);
      }
    }
    if (raw['fields'] !== undefined)
      raw['fields'] = Object.fromEntries(allowedFields.filter(field => field in fields).map(field => [field, fields[field]]));
    const allowedInputs = [...valueInputs(shape), ...blockInputs(type, 'input_statement')];
    for (const [name, input] of Object.entries(inputs)) {
      if (!allowedInputs.includes(name) || !isRecord(input)) throw new Error(`Unknown or malformed input '${name}' on '${type}'.`);
      for (const key of Object.keys(input)) if (key !== 'block' && key !== 'shadow') throw new Error('Unknown connection state.');
      if (input['block']) visit(input['block'], depth + 1);
      if (input['shadow']) visit(input['shadow'], depth + 1);
    }
    if (raw['next'] !== undefined) {
      if (definition.kind === RuleBlockKind.Expression || definition.kind === RuleBlockKind.Root) throw new Error(`'${type}' cannot have a next statement.`);
      const next = raw['next'];
      if (!isRecord(next) || !next['block']) throw new Error('Malformed next statement.');
      visit(next['block'], depth + 1);
    }
  };
  for (const block of container['blocks']) visit(block, 0);
  if (roots !== 1 || !container['blocks'].some(block => isRecord(block) && block['type'] === 'ruler_rules'))
    throw new Error('Import must contain exactly one top-level RULES root.');
  return { version: rulesWorkspaceDocumentVersion, projectId, viewModelName, workspace };
}

export function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}
