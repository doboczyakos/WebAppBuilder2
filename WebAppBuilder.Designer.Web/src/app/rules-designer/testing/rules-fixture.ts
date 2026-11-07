import { ComplexTypeDefinition, PropertyDefinition, TypeDefinition } from '../../rules/rules-program';
import { RulesModel } from '../rules-types';

function field(name: string, type: TypeDefinition, isNullable = false, isCollection = false, canWrite = true): PropertyDefinition {
  return { name, type, isNullable, isCollection, isCollectionElementNullable: false, canWrite };
}
const builtIn = (fullName: string): TypeDefinition => ({ definitionType: 'builtIn', name: fullName, fullName });
const person: ComplexTypeDefinition = { definitionType: 'complex', name: 'Person', properties: [] };
person.properties.push(
  field('Name', builtIn('System.String'), true), field('Age', builtIn('System.Int32')), field('Amount', builtIn('System.Decimal')),
  field('Children', person, false, true), field('Parent', person, true)
);
export const rulesFixture: RulesModel = {
  viewModel: { name: 'TestModel', namespace: '', fields: [
    field('Name', builtIn('System.String'), true), field('Age', builtIn('System.Int32')), field('Amount', builtIn('System.Decimal')),
    field('OptionalAmount', builtIn('System.Decimal'), true), field('Accepted', builtIn('System.Boolean')),
    field('Status', { definitionType: 'enum', name: 'Status', enumDefinition: { name: 'Status', members: ['New', 'Done'] } }, true),
    field('People', person, false, true), field('Numbers', builtIn('System.Int32'), false, true),
    field('ReadOnly', builtIn('System.String'), false, false, false), field('Missing', { definitionType: 'operation', name: 'SaveFormOperation' })
  ] }, externalDependencies: [], runtimeTypes: []
};
