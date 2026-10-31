using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis.CSharp;
using static WebAppBuilder.Designer.Core.SourceCode.Rules.RulesCSharpNames;

namespace WebAppBuilder.Designer.Core.SourceCode.Rules
{
    public partial class RulesCSharpGenerator
    {
        private const int Lambda = 0;
        private const int Conditional = 1;
        private const int Coalesce = 2;
        private const int LogicalOr = 3;
        private const int LogicalAnd = 4;
        private const int BitwiseOr = 5;
        private const int BitwiseXor = 6;
        private const int BitwiseAnd = 7;
        private const int Equality = 8;
        private const int Relational = 9;
        private const int Shift = 10;
        private const int Additive = 11;
        private const int Multiplicative = 12;
        private const int Unary = 13;
        private const int Primary = 14;

        internal static readonly (RuleBinaryOperator Operator, string Symbol, int Precedence)[] BinaryOperators =
        [
            (RuleBinaryOperator.Add, "+", Additive),
            (RuleBinaryOperator.Subtract, "-", Additive),
            (RuleBinaryOperator.Multiply, "*", Multiplicative),
            (RuleBinaryOperator.Divide, "/", Multiplicative),
            (RuleBinaryOperator.Modulo, "%", Multiplicative),
            (RuleBinaryOperator.And, "&&", LogicalAnd),
            (RuleBinaryOperator.Or, "||", LogicalOr),
            (RuleBinaryOperator.Equal, "==", Equality),
            (RuleBinaryOperator.NotEqual, "!=", Equality),
            (RuleBinaryOperator.LessThan, "<", Relational),
            (RuleBinaryOperator.LessThanOrEqual, "<=", Relational),
            (RuleBinaryOperator.GreaterThan, ">", Relational),
            (RuleBinaryOperator.GreaterThanOrEqual, ">=", Relational),
            (RuleBinaryOperator.Coalesce, "??", Coalesce),
            (RuleBinaryOperator.BitAnd, "&", BitwiseAnd),
            (RuleBinaryOperator.BitOr, "|", BitwiseOr),
            (RuleBinaryOperator.Xor, "^", BitwiseXor),
            (RuleBinaryOperator.ShiftLeft, "<<", Shift),
            (RuleBinaryOperator.ShiftRight, ">>", Shift)
        ];

        private string Expression(RuleExpression expression, Scope scope) => Emit(expression, scope).Text;

        private (string Text, int Precedence) Emit(RuleExpression expression, Scope scope)
        {
            return expression switch
            {
                ConstantRuleExpression constant => Constant(constant),
                EnumRuleExpression enumeration => (Enum(enumeration), Primary),
                ResourceRuleExpression resource => (Resource(resource), Primary),
                ReferenceRuleExpression reference => (Reference(reference), Primary),
                BinaryRuleExpression binary => Binary(binary),
                UnaryRuleExpression unary => Not(unary),
                ConditionalRuleExpression conditional => ($"{Operand(conditional.Condition, scope, Conditional + 1)} ? {Operand(conditional.WhenTrue, scope, Conditional + 1)} : {Operand(conditional.WhenFalse, scope, Conditional)}", Conditional),
                ConvertRuleExpression conversion => ("(" + _names.Type(conversion.RequiredType) + ")" + Operand(conversion.Operand, scope, Primary), Unary),
                MemberRuleExpression member => (Member(member), Primary),
                IndexRuleExpression index => ($"{Operand(index.Target, scope, Primary)}[{Assign(index.Index, new RulesTypeReference(RulesType.Int32), scope)}]", Primary),
                ArrayRuleExpression array => ($"new {_names.Type(array.ElementType)}[] {{ {string.Join(", ", array.Items.Select(item => Assign(item, array.ElementType, scope)))} }}", Primary),
                ObjectRuleExpression creation => (Object(creation), Primary),
                CallRuleExpression call => (Call(call, scope), Primary),
                LambdaRuleExpression lambda => (LinqLambda(lambda), Lambda),
                _ => throw new ArgumentException("Unsupported rule expression.")
            };

            string Reference(ReferenceRuleExpression reference)
            {
                ResolveReference(reference, scope);
                return string.Join(".", reference.Path.Prepend(scope.Emitted[reference.Variable]).Select(Identifier));
            }

            string Enum(EnumRuleExpression enumeration)
            {
                var type = enumeration.RequiredType;
                if (!model.EnumValues(type).Contains(enumeration.Member))
                    throw new ArgumentException("The enum member is not in model metadata.");

                return _names.Type(type.Type, type.Name) + "." + Identifier(enumeration.Member);
            }

            string Resource(ResourceRuleExpression resource)
            {
                if (resource.ResultType != new RulesTypeReference(RulesType.String) || !resources.Entries.Any(entry => entry.Key == resource.Key))
                    throw new ArgumentException("The resource is not available: " + resource.Key);

                return $"{_names.Name(resources.TypeId)}.{Identifier(resource.Key)}";
            }

            (string, int) Binary(BinaryRuleExpression binary)
            {
                var (_, symbol, precedence) = Array.Find(BinaryOperators, row => row.Operator == binary.Operator);
                if (symbol == null)
                    throw new ArgumentException("Unknown binary operator.");

                var rightAssociative = precedence == Coalesce;
                var left = Operand(binary.Left, scope, precedence, false, rightAssociative);
                var right = Operand(binary.Right, scope, precedence, true, rightAssociative);
                return ($"{left} {symbol} {right}", precedence);
            }

            (string, int) Not(UnaryRuleExpression unary)
            {
                if (unary.Operator != RuleUnaryOperator.Not)
                    throw new ArgumentException("RuLeR.Web translates only the logical NOT unary operator.");

                return ("!" + Operand(unary.Operand, scope, Unary), Unary);
            }

            string Member(MemberRuleExpression member)
            {
                if (!model.Members(member.Target.RequiredType).Any(candidate => candidate.Name == member.Name))
                    throw new ArgumentException("The member is not part of model metadata.");

                return Operand(member.Target, scope, Primary) + "." + Identifier(member.Name);
            }

            string Object(ObjectRuleExpression creation)
            {
                var fields = model.Fields(creation.RequiredType);
                if (!model.CanConstruct(creation.RequiredType))
                    throw new ArgumentException("The type cannot be initialized from rules.");

                var members = creation.Members.Select(member => Identifier(member.Name) + " = " + Assign(member.Value, MemberType(member.Name), scope)).ToArray();
                return $"new {_names.Type(creation.RequiredType)} {{ {string.Join(", ", members)} }}";

                RulesTypeReference MemberType(string name)
                {
                    var field = fields.FirstOrDefault(candidate => candidate.Name == name && candidate.CanWrite) ?? throw new ArgumentException("The initializer member is not writable: " + name);
                    return model.Reference(field) ?? throw new ArgumentException("The initializer member has an unsupported type: " + name);
                }
            }

            string LinqLambda(LambdaRuleExpression lambda)
            {
                var nested = lambda.Parameters.Aggregate(scope, (current, parameter) => current.Bind(parameter.Name, parameter.Type));
                var names = lambda.Parameters.Select(parameter => Identifier(parameter.Name)).ToArray();
                var prefix = names.Length == 1 ? names[0] : "(" + string.Join(", ", names) + ")";
                return prefix + " => " + Expression(lambda.Body, nested);
            }
        }

        private string Operand(RuleExpression expression, Scope scope, int precedence, bool rightSide = false, bool rightAssociative = false)
        {
            var (text, actual) = Emit(expression, scope);
            return Wrap(text, actual, precedence, rightSide, rightAssociative);
        }

        private static string Wrap(string text, int actual, int precedence, bool rightSide = false, bool rightAssociative = false)
            => actual < precedence || actual == precedence && rightSide != rightAssociative ? "(" + text + ")" : text;

        private (string Text, int Precedence) Constant(ConstantRuleExpression constant)
        {
            if (constant.ResultType == null && constant.Value == null)
                return ("null", Primary);

            var value = constant.Value ?? throw new ArgumentException("A non-null constant value is required.");
            var type = constant.RequiredType.Collection == null ? constant.RequiredType.Type : throw new ArgumentException("Unsupported constant type.");
            switch (type)
            {
                case RulesType.String:
                    return (StringLiteral(value), Primary);
                case RulesType.Char when value.Length == 1:
                    return (SyntaxFactory.Literal(value[0]).ToFullString(), Primary);
                case RulesType.Boolean when value is "true" or "false":
                    return (value, Primary);
            }

            if (!Regex.IsMatch(value, @"^[+-]?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?$"))
                throw new ArgumentException("Invalid numeric constant.");
            if (type is RulesType.Byte or RulesType.UInt16 or RulesType.UInt32 or RulesType.UInt64 && Regex.IsMatch(value, @"^-0+$"))
                value = "0";

            var signed = value[0] is '-' or '+';
            var text = type switch
            {
                RulesType.Decimal => value + "m",
                RulesType.Double => value.Contains('.') || value.Contains('e') || value.Contains('E') ? value : value + ".0",
                RulesType.Single => value + "f",
                RulesType.Int64 => value + "L",
                RulesType.UInt64 => value + "UL",
                RulesType.UInt32 => value + "U",
                RulesType.Int32 => value,
                RulesType.Byte or RulesType.SByte or RulesType.Int16 or RulesType.UInt16 => "(" + _names.Type(type) + ")" + (signed ? "(" + value + ")" : value),
                _ => throw new ArgumentException("Unsupported constant type.")
            };
            return (text, signed || text[0] == '(' ? Unary : Primary);
        }

        private string Call(CallRuleExpression call, Scope scope)
        {
            var method = call.Method;
            if (method.Dispatch == RuleDispatch.External)
                return ExternalCall();
            if (method.Dispatch == RuleDispatch.Sequence)
                return SequenceCall();

            var operation = RulesOperationCatalog.Find(method) ?? throw new ArgumentException("The method is not in the operation whitelist.");
            if (operation.ResultType != call.ResultType)
                throw new ArgumentException("The operation result type differs from the catalogue.");

            var values = Arguments(method.ParameterTypes);
            if (method.Dispatch == RuleDispatch.New)
                return $"new {_names.Type(operation.Owner)}({values})";

            var target = method.Dispatch is RuleDispatch.Static or RuleDispatch.StaticMember ? _names.Type(operation.Owner) : Target(RequireTarget(), operation.Owner);
            var invocation = method.Dispatch is RuleDispatch.Member or RuleDispatch.StaticMember ? string.Empty : $"({values})";
            return target + "." + Identifier(method.Name) + invocation;

            string ExternalCall()
            {
                var external = ResolveExternalMethod(call);
                if (method.Dependency == null || !scope.Dependencies.TryGetValue(method.Dependency, out var dependency))
                    throw new ArgumentException("An external call must be inside a supported rule lambda.");

                var invocation = $"{Identifier(dependency)}.{Identifier(external.Name)}({Arguments(external.Parameters.Select(parameter => parameter.Type).ToArray())})";
                if (!external.IsAsync)
                    return invocation;

                _names.Using("RuLeR.Extensions");
                return $"{invocation}.{nameof(RuLeR.AsyncLambdaExtensions.Await)}()";
            }

            string SequenceCall()
            {
                var sequence = RulesOperationCatalog.Sequences.FirstOrDefault(candidate => candidate.Name == method.Name);
                if (sequence == null || method.DeclaringType != RulesType.Enumerable || method.TypeArguments.Length != (sequence.Result == SequenceResult.TypeArgument ? 1 : 0))
                    throw new ArgumentException("Unsupported sequence method.");

                _names.Using(typeof(Enumerable));
                var target = RequireTarget();
                var genericArguments = method.TypeArguments.Length == 0 ? string.Empty : "<" + string.Join(", ", method.TypeArguments.Select(_names.Type)) + ">";
                var parameter = sequence.Argument switch
                {
                    SequenceArgument.Element => ElementType(target.RequiredType),
                    SequenceArgument.Index => new RulesTypeReference(RulesType.Int32),
                    _ => null
                };
                var arguments = call.Arguments.Select(argument => parameter == null ? Expression(argument, scope) : Assign(argument, parameter, scope));
                return $"{Operand(target, scope, Primary)}.{method.Name}{genericArguments}({string.Join(", ", arguments)})";
            }

            string Target(RuleExpression target, RulesType declaringType)
            {
                var (text, precedence) = Unwrapped(target, new RulesTypeReference(declaringType), scope, true);
                return Wrap(text, precedence, Primary);
            }

            string Arguments(RulesTypeReference[] parameterTypes)
            {
                if (parameterTypes.Length != call.Arguments.Length)
                    throw new ArgumentException("The method argument count differs from its signature.");

                return string.Join(", ", call.Arguments.Select((argument, index) => Unwrapped(argument, parameterTypes[index], scope, true).Text));
            }

            RuleExpression RequireTarget() => call.Target ?? throw new ArgumentException("The method requires a target expression.");
        }

        private string Assign(RuleExpression value, RulesTypeReference target, Scope scope) => Unwrapped(value, target, scope).Text;

        private (string Text, int Precedence) Unwrapped(RuleExpression value, RulesTypeReference target, Scope scope, bool cast = false)
        {
            var (text, precedence) = Emit(value, scope);
            var type = value.ResultType;
            if (type is { IsNullable: true, IsValueType: true } && !target.IsNullable)
                (text, precedence, type) = (Wrap(text, precedence, Primary) + "." + nameof(Nullable<int>.Value), Primary, type with { IsNullable = false });

            var differs = type == null ? target.IsNullable && target.IsValueType : !type.IsSame(target);
            return cast && differs ? ("(" + _names.Type(target) + ")" + Wrap(text, precedence, Primary), Unary) : (text, precedence);
        }

        private ExternalMethodDescriptor ResolveExternalMethod(CallRuleExpression call)
        {
            var dependency = model.ExternalDependencies.SingleOrDefault(candidate => candidate.Name == call.Method.Dependency);
            var method = dependency?.Methods.SingleOrDefault(candidate => candidate.Name == call.Method.Name && candidate.Parameters.Select(parameter => parameter.Type).SequenceEqual(call.Method.ParameterTypes));
            if (method == null || call.Target != null || method.ReturnType != call.ResultType)
                throw new ArgumentException("The external call does not match an available dependency method.");

            return method;
        }

        private RulesTypeReference ResolveReference(ReferenceRuleExpression reference, Scope scope)
        {
            if (!scope.Variables.TryGetValue(reference.Variable, out var type))
                throw new ArgumentException("The variable is not in scope: " + reference.Variable);

            foreach (var segment in reference.Path)
            {
                var member = model.Members(type).SingleOrDefault(candidate => candidate.Name == segment) ?? throw new ArgumentException("The field is not in model metadata: " + segment);
                type = member.Type;
            }

            return type == reference.ResultType ? type : throw new ArgumentException("The field type differs from model metadata.");
        }

        private static RulesTypeReference ElementType(RulesTypeReference type)
            => type.Collection != null ? type.Element : throw new ArgumentException("The collection element type could not be resolved.");
    }
}
