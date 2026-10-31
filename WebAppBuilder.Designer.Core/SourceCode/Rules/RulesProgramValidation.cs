using RuLeR.Definition.Enums;

namespace WebAppBuilder.Designer.Core.SourceCode.Rules
{
    public static class RulesProgramValidation
    {
        public static void Validate(RulesProgram program)
        {
            if (program.Statements.Any(statement => statement is ErrorRuleStatement))
                throw new ArgumentException("ERROR must be inside a conditional or an iteration.");

            foreach (var node in program.Descendants())
            {
                if (node is RuleExpression { ResultType: { } type })
                    RulesCSharpNames.ValidateType(type);
                else if (node is RuleExpression and not (ConstantRuleExpression { Value: null } or LambdaRuleExpression))
                    throw new ArgumentException("The expression requires a type.");

                switch (node)
                {
                    case ForEachRuleStatement iteration:
                        RulesCSharpNames.Identifier(iteration.Variable);
                        break;
                    case ErrorRuleStatement { Fields.Length: < 1 or > 32 }:
                        throw new ArgumentException("ERROR requires 1-32 fields.");
                    case MaxLengthRuleOperation { Length: 0 }:
                        throw new ArgumentException("Maximum length must be positive.");
                    case AccessRuleOperation { Message: not null, Access: not Access.Required }:
                        throw new ArgumentException("Only Required takes a message.");
                    case MessageRuleOperation { Message: not (null or ResourceRuleExpression) }:
                        throw new ArgumentException("Validation messages must be resources.");
                    case ReferenceRuleExpression reference:
                        RulesCSharpNames.Identifier(reference.Variable);
                        foreach (var segment in reference.Path)
                            RulesCSharpNames.Identifier(segment);
                        break;
                    case ResourceRuleExpression resource:
                        RulesCSharpNames.Identifier(resource.Key);
                        if (string.IsNullOrWhiteSpace(resource.Text) || resource.Text.Length > 4096)
                            throw new ArgumentException("A resource requires a text of at most 4096 characters.");
                        break;
                    case ArrayRuleExpression array:
                        RulesCSharpNames.ValidateType(array.ElementType);
                        if (array.Items.Length > 32)
                            throw new ArgumentException("An array supports at most 32 items.");
                        break;
                    case ObjectRuleExpression { Members: var members }:
                        if (members.Length > 32 || members.Select(member => member.Name).Distinct().Count() != members.Length)
                            throw new ArgumentException("Invalid object initializer members.");
                        break;
                    case CallRuleExpression { Method: var method } call:
                        if (method.ParameterTypes.Length != (method.Dispatch == RuleDispatch.Sequence ? 0 : call.Arguments.Length) ||
                            !Enum.IsDefined(method.Dispatch) ||
                            method.Dispatch == RuleDispatch.External != (method.Dependency != null) ||
                            method.Dispatch == RuleDispatch.External == (method.DeclaringType != null) ||
                            method.Dispatch != RuleDispatch.Sequence && method.TypeArguments.Length != 0)
                            throw new ArgumentException("Invalid method signature.");
                        break;
                    case LambdaRuleExpression { Parameters.Length: < 1 or > 2 }:
                        throw new ArgumentException("A sequence lambda requires one or two parameters.");
                }
            }
        }
    }
}
