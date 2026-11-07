import { listItemType, operationById, selectedType } from '../expression-operations';
import * as Blockly from 'blockly/core';
import { canAssign, InferredType, intType, isBoolean, isNumeric, isType, isUnknown, RulesType, typeRef, withNullable } from '../rules-types';
import { statementContainer } from '../rules-semantics';
import { getRulesSemantics, isRestoringRulesWorkspace } from './rules-context';

export const rulerConnectionChecker = 'ruler_connection_checker';
let registered = false;

export class RulerConnectionChecker extends Blockly.ConnectionChecker {
  override doTypeChecks(a: Blockly.Connection, b: Blockly.Connection): boolean {
    if (isRestoringRulesWorkspace(a.getSourceBlock().workspace)) return true;
    if (!super.doTypeChecks(a, b)) return false;
    const upper = a.type === Blockly.ConnectionType.INPUT_VALUE || a.type === Blockly.ConnectionType.NEXT_STATEMENT ? a : b;
    const lower = upper === a ? b : a;
    const owner = upper.getSourceBlock(), child = lower.getSourceBlock();
    if (upper.type === Blockly.ConnectionType.NEXT_STATEMENT) {
      let container = owner.nextConnection === upper ? statementContainer(owner) : owner;
      while (container && container.type !== 'ruler_if') container = statementContainer(container);
      if (!container) {
        for (let current: Blockly.Block | null = child; current; current = current.getNextBlock())
          if (current.type === 'ruler_error') return false;
      }
      return true;
    }
    const semantics = getRulesSemantics(owner.workspace);
    if (!semantics) return true;
    const type = semantics.infer(child);
    if (isUnknown(type)) return true;
    const input = owner.inputList.find(input => input.connection === upper)?.name;
    if (!input) return true;
    if (child.type === 'ruler_resource') return semantics.takesResource(owner, input);
    const fits = (target: InferredType) =>
      !target || (child.type === 'ruler_number' ? isNumeric(target) : semantics.assignable(type, target));
    if (input === 'CONDITION' || input === 'PREDICATE' ||
      owner.type === 'ruler_logic_operation' || owner.type === 'ruler_logic_not') return isBoolean(type);
    if (owner.type === 'ruler_call') {
      const op = operationById.get(String(owner.getFieldValue('OPERATION')));
      const target = input === 'TARGET' ? op && typeRef(op.owner) : op?.parameters[Number(input.replace('ARG_', ''))]?.type;
      return fits(target && withNullable(target, isType(target, RulesType.String) || isType(target, RulesType.Object)));
    }
    if (owner.type === 'ruler_external_call') {
      const method = semantics.externalMethod(owner)?.method;
      return fits(method?.parameters[Number(input.replace('ARG_', ''))]?.type);
    }
    if (owner.type === 'ruler_array') return fits(selectedType(owner.getFieldValue('TYPE')));
    if (owner.type === 'ruler_new_list') return fits(listItemType);
    if (input === 'MESSAGE' || input === 'PATTERN') return isType(type, RulesType.String);
    if (input === 'COLLECTION') return semantics.isCollection(type) || (owner.type === 'ruler_index' && isType(type, RulesType.String));
    if (input === 'INDEX' || input === 'COUNT') return canAssign(type, intType);
    const container = statementContainer(owner);
    if (container?.type === 'ruler_rule' && ['ruler_set_value', 'ruler_min', 'ruler_max', 'ruler_range'].includes(owner.type)) {
      const field = container.getInputTargetBlock('FIELD');
      const target = field && semantics.reference(field);
      if (target) return fits(target.type);
    }
    return true;
  }
}

export function registerRulerConnectionChecker(): void {
  if (registered) return;
  Blockly.registry.register(Blockly.registry.Type.CONNECTION_CHECKER, rulerConnectionChecker, RulerConnectionChecker);
  registered = true;
}
