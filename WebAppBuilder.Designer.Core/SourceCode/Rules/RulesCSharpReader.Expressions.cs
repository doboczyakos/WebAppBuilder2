using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using WebAppBuilder.Designer.Core.Extensions;

namespace WebAppBuilder.Designer.Core.SourceCode.Rules
{
    public partial class RulesCSharpReader
    {
        private static readonly RulesTypeReference Boolean = new(RulesType.Boolean);
        private static readonly RulesTypeReference Integer = new(RulesType.Int32);
        private static readonly RulesTypeReference Text = new(RulesType.String);

        private RuleExpression Expression(ExpressionSyntax syntax, Scope scope)
        {
            syntax = Unwrap(syntax);

            return syntax switch
            {
                LiteralExpressionSyntax literal => ReadLiteral(literal),
                IdentifierNameSyntax identifier when scope.Aliases.TryGetValue(identifier.Identifier.ValueText, out var binding) => new ReferenceRuleExpression(binding.Type, binding.Name, []),
                CastExpressionSyntax cast => ReadCast(cast, scope),
                BinaryExpressionSyntax binary => ReadBinary(binary, scope),
                PrefixUnaryExpressionSyntax unary => ReadPrefix(unary, scope),
                ConditionalExpressionSyntax conditional => ReadConditional(conditional),
                ArrayCreationExpressionSyntax array => ReadArray(array),
                ObjectCreationExpressionSyntax creation => ReadObject(creation, scope),
                ElementAccessExpressionSyntax index => ReadIndex(index),
                MemberAccessExpressionSyntax member => Member(member, scope),
                InvocationExpressionSyntax call => Call(call, scope),
                _ => throw Unsupported(syntax, "Unsupported expression syntax: " + syntax.Kind())
            };

            ConditionalRuleExpression ReadConditional(ConditionalExpressionSyntax conditional)
            {
                var condition = Expression(conditional.Condition, scope);
                var whenTrue = Expression(conditional.WhenTrue, scope);
                var whenFalse = Expression(conditional.WhenFalse, scope);
                var type = Common(whenTrue.ResultType, whenFalse.ResultType) ?? throw Unsupported(conditional, "The conditional branches have no common type.");
                return new(type, condition, whenTrue, whenFalse);
            }

            ArrayRuleExpression ReadArray(ArrayCreationExpressionSyntax array)
            {
                var items = array.Initializer?.Expressions ?? throw Unsupported(array, "Only initialized arrays are supported.");
                var element = RuleType(array.Type.ElementType);
                return new(Sequence(element, array), element, items.Select(item => Unwrapped(item, element, scope)).ToArray());
            }

            IndexRuleExpression ReadIndex(ElementAccessExpressionSyntax index)
            {
                var target = Expression(index.Expression, scope);
                var offset = Unwrapped(index.ArgumentList.Arguments[0].Expression, Integer, scope);
                var type = target.ResultType?.Is(RulesType.String) == true ? new(RulesType.Char) : Element(target.ResultType);
                return new(type ?? throw Unsupported(index, "The indexed expression is not a collection."), target, offset);
            }
        }

        private static ConstantRuleExpression ReadLiteral(LiteralExpressionSyntax literal)
        {
            return literal.Kind() switch
            {
                SyntaxKind.StringLiteralExpression => new(Text, literal.Token.ValueText),
                SyntaxKind.CharacterLiteralExpression => new(new(RulesType.Char), literal.Token.ValueText),
                SyntaxKind.TrueLiteralExpression => new(Boolean, "true"),
                SyntaxKind.FalseLiteralExpression => new(Boolean, "false"),
                SyntaxKind.NullLiteralExpression => new(null, null),
                SyntaxKind.NumericLiteralExpression => ReadNumber(),
                _ => throw Unsupported(literal, "Unsupported literal.")
            };

            ConstantRuleExpression ReadNumber()
            {
                var type = literal.Token.Value switch
                {
                    uint => RulesType.UInt32,
                    long => RulesType.Int64,
                    ulong => RulesType.UInt64,
                    float => RulesType.Single,
                    double => RulesType.Double,
                    decimal => RulesType.Decimal,
                    _ => RulesType.Int32
                };
                return new(new(type), NumericText(literal.Token.Text));
            }
        }

        private static string? Number(ExpressionSyntax expression) => Unwrap(expression) switch
        {
            LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.NumericLiteralExpression) => literal.Token.Text,
            PrefixUnaryExpressionSyntax unary when (unary.IsKind(SyntaxKind.UnaryMinusExpression) || unary.IsKind(SyntaxKind.UnaryPlusExpression)) && Unwrap(unary.Operand) is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.NumericLiteralExpression)
                => unary.OperatorToken.Text + literal.Token.Text,
            _ => null
        };

        private RuleExpression ReadCast(CastExpressionSyntax cast, Scope scope)
        {
            var type = RuleType(cast.Type);
            return Number(cast.Expression) is { } number && type is { Type: RulesType.Byte or RulesType.SByte or RulesType.Int16 or RulesType.UInt16, IsNullable: false, Collection: null }
                ? new ConstantRuleExpression(type, NumericText(number))
                : new ConvertRuleExpression(type, Expression(cast.Expression, scope));
        }

        private BinaryRuleExpression ReadBinary(BinaryExpressionSyntax binary, Scope scope)
        {
            var left = Expression(binary.Left, scope);
            var right = Expression(binary.Right, scope);
            var (operation, symbol, _) = Array.Find(RulesCSharpGenerator.BinaryOperators, row => row.Symbol == binary.OperatorToken.Text);
            if (symbol == null)
                throw Unsupported(binary, "Unsupported binary expression.");

            var resultType = operation switch
            {
                RuleBinaryOperator.Equal or RuleBinaryOperator.NotEqual or RuleBinaryOperator.LessThan or RuleBinaryOperator.LessThanOrEqual or
                    RuleBinaryOperator.GreaterThan or RuleBinaryOperator.GreaterThanOrEqual or RuleBinaryOperator.And or RuleBinaryOperator.Or => Boolean,
                RuleBinaryOperator.Coalesce => Common(left.ResultType == null ? null : left.ResultType with { IsNullable = false }, right.ResultType),
                RuleBinaryOperator.ShiftLeft or RuleBinaryOperator.ShiftRight => left.ResultType == null ? null : RulesTypeConversions.Promote(left.ResultType),
                _ => left.ResultType == null || right.ResultType == null ? null : RulesTypeConversions.Binary(operation, left.ResultType, right.ResultType)
            };
            return new(resultType ?? throw Unsupported(binary, "The operand types do not match the operator."), operation, left, right);
        }

        private RuleExpression ReadPrefix(PrefixUnaryExpressionSyntax unary, Scope scope)
        {
            if (Number(unary) == null)
            {
                return unary.IsKind(SyntaxKind.LogicalNotExpression)
                    ? new UnaryRuleExpression(Boolean, RuleUnaryOperator.Not, Expression(unary.Operand, scope))
                    : throw Unsupported(unary, "RuLeR.Web translates only the logical NOT unary operator.");
            }

            var literal = (LiteralExpressionSyntax)Unwrap(unary.Operand);
            var number = ReadLiteral(literal);
            var negated = unary.IsKind(SyntaxKind.UnaryMinusExpression) && literal.Token.Text.IndexOfAny(['u', 'U']) < 0;
            var type = literal.Token.Value switch
            {
                uint when negated => new(RulesType.Int32),
                ulong when negated => new(RulesType.Int64),
                _ => number.ResultType
            };
            return number with { ResultType = type, Value = unary.OperatorToken.Text + number.Value };
        }

        private RuleExpression ReadObject(ObjectCreationExpressionSyntax creation, Scope scope)
        {
            var type = RuleType(creation.Type);
            if (creation.Initializer == null)
                return WhitelistCall(creation, Owner(type), ConstructorInfo.ConstructorName, RuleDispatch.New, creation.ArgumentList?.Arguments.Select(argument => argument.Expression).ToArray() ?? [], null, scope);

            return new ObjectRuleExpression(type, creation.Initializer.Expressions.Select(Assignment).ToArray());

            RuleMemberAssignment Assignment(ExpressionSyntax syntax)
            {
                if (syntax is not AssignmentExpressionSyntax { Left: IdentifierNameSyntax { Identifier.ValueText: var name }, Right: var value })
                    throw Unsupported(syntax, "Unsupported object initializer.");

                var member = Members(type).FirstOrDefault(candidate => candidate.Name == name && candidate.CanWrite) ?? throw Unsupported(syntax, "The initializer member is not writable or is unavailable.");
                return new(name, Unwrapped(value, member.Type, scope));
            }
        }

        private ResourceRuleExpression ReadResourceFactory(InvocationExpressionSyntax call)
        {
            if (Arguments(call) is not [var argument] || Unwrap(argument) is not ParenthesizedLambdaExpressionSyntax { Body: ExpressionSyntax body } || Unwrap(body) is not MemberAccessExpressionSyntax member || RuleTypeName(member.Expression) != _resources.TypeId)
                throw Unsupported(call, "Expected a resource lambda.");

            return ReadResource(member);
        }

        private ResourceRuleExpression ReadResource(MemberAccessExpressionSyntax member)
        {
            var name = member.Name.Identifier.ValueText;
            var entry = _resources.Entries.SingleOrDefault(candidate => candidate.Key == name) ?? throw Unsupported(member, "The resource is missing: " + name);
            return new(Text, name, entry.Text);
        }

        private RuleExpression Member(MemberAccessExpressionSyntax member, Scope scope)
        {
            var name = member.Name.Identifier.ValueText;
            if (member.Expression is not ParenthesizedExpressionSyntax && Reference(member, scope) is { } reference)
                return reference;
            if (RuleTypeName(member.Expression) == _resources.TypeId)
                return ReadResource(member);

            var type = FindType(member.Expression);
            if (type != null && _model.EnumValues(type).Contains(name))
                return new EnumRuleExpression(type, name);
            if (IsOperation(Owner(type), name, RuleDispatch.StaticMember))
                return WhitelistCall(member, Owner(type), name, RuleDispatch.StaticMember, [], null, scope);

            var (target, coerced) = Coerced(member.Expression, null, scope);
            if (IsOperation(Owner(coerced), name, RuleDispatch.Member))
                return WhitelistCall(member, Owner(coerced), name, RuleDispatch.Member, [], target, scope);
            if (Unwrap(member.Expression) is CastExpressionSyntax)
                target = Expression(member.Expression, scope);

            var descriptor = Members(target.ResultType).SingleOrDefault(candidate => candidate.Name == name) ?? throw Unsupported(member, "The member is not part of model metadata or the operation whitelist.");
            return new MemberRuleExpression(descriptor.Type, target, name);
        }

        private RuleExpression Call(InvocationExpressionSyntax call, Scope scope)
        {
            var access = Access(call);
            var name = access.Name.Identifier.ValueText;
            var arguments = Arguments(call);
            if (name == nameof(RuLeR.AsyncLambdaExtensions.Await))
                return External(Invocation(access.Expression), scope, true) ?? throw Unsupported(call, "Await is allowed only on a declared Task<T> dependency method.");
            if (External(call, scope, false) is { } external)
                return external;
            if (RuleTypeName(access.Expression) == RulesTypeCatalog.FullName(typeof(LinqKit.Linq)) && name == nameof(LinqKit.Linq.Func))
                return ReadResourceFactory(call);

            var owner = Owner(FindType(access.Expression));
            if (IsOperation(owner, name, RuleDispatch.Static))
                return WhitelistCall(call, owner, name, RuleDispatch.Static, arguments, null, scope);

            var (target, coerced) = Coerced(access.Expression, null, scope);
            if (IsOperation(Owner(coerced), name, RuleDispatch.Instance))
                return WhitelistCall(call, Owner(coerced), name, RuleDispatch.Instance, arguments, target, scope);
            if (Unwrap(access.Expression) is CastExpressionSyntax or MemberAccessExpressionSyntax { Name.Identifier.ValueText: nameof(Nullable<int>.Value) })
                target = Expression(access.Expression, scope);

            return Element(target.ResultType) is { } element ? Linq(call, target, element, scope) : throw Unsupported(call, "The method is not in the operation whitelist.");
        }

        private static bool IsOperation(RulesType? owner, string name, RuleDispatch kind)
            => Operations.Any(operation => operation.Owner == owner && operation.Name == name && operation.Kind == kind);

        private (RuleExpression Value, RulesTypeReference? Type) Coerced(ExpressionSyntax syntax, RulesTypeReference? target, Scope scope)
        {
            if (Unwrap(syntax) is CastExpressionSyntax cast && Number(cast.Expression) == null && FindType(cast.Type) is { } type && (target == null || type == target))
            {
                var inner = Unwrapped(cast.Expression, type, scope);
                if (inner.ResultType?.IsSame(type) != true)
                    return (inner, type);
            }

            var value = Unwrapped(syntax, target, scope);
            return (value, value.ResultType);
        }

        private RuleExpression? Assigned(ExpressionSyntax syntax, RulesTypeReference target, Scope scope)
        {
            var (value, type) = Coerced(syntax, target, scope);
            return type?.IsSame(target) ?? (target.IsNullable || !target.IsValueType) ? value : null;
        }

        private RuleExpression Unwrapped(ExpressionSyntax syntax, RulesTypeReference? target, Scope scope)
        {
            if (target?.IsNullable != true && Unwrap(syntax) is MemberAccessExpressionSyntax { Name.Identifier.ValueText: nameof(Nullable<int>.Value) } member)
            {
                var inner = Expression(member.Expression, scope);
                if (inner.ResultType is { IsNullable: true, IsValueType: true })
                    return inner;
            }

            return Expression(syntax, scope);
        }

        private CallRuleExpression? External(InvocationExpressionSyntax call, Scope scope, bool awaited)
        {
            var access = Access(call);
            if (Unwrap(access.Expression) is not IdentifierNameSyntax identifier || !scope.Dependencies.TryGetValue(identifier.Identifier.ValueText, out var type))
                return null;

            var methods = _model.ExternalDependencies.Single(dependency => dependency.Name == type).Methods.Where(method => method.Name == access.Name.Identifier.ValueText && method.IsAsync == awaited);
            var candidates = methods.Select(method => new CallRuleExpression(method.ReturnType, new(null, method.Name, RuleDispatch.External, method.Parameters.Select(parameter => parameter.Type).ToArray(), [], type), null, []));
            return Overloads(candidates, Arguments(call), scope) is [var match] ? match : throw Unsupported(call, "The dependency signature or its Await usage does not match metadata.");
        }

        private CallRuleExpression WhitelistCall(SyntaxNode syntax, RulesType? owner, string name, RuleDispatch kind, ExpressionSyntax[] arguments, RuleExpression? target, Scope scope)
        {
            var candidates = Operations.Where(operation => operation.Owner == owner && operation.Name == name && operation.Kind == kind).Select(operation => new CallRuleExpression(operation.ResultType, operation.Method, target, []));
            return Overloads(candidates, arguments, scope) is [var match] ? match : throw Unsupported(syntax, "The call does not identify one whitelisted overload.");
        }

        private CallRuleExpression[] Overloads(IEnumerable<CallRuleExpression> candidates, ExpressionSyntax[] arguments, Scope scope)
        {
            return candidates.Where(candidate => candidate.Method.ParameterTypes.Length == arguments.Length).Select(Bound).WhereNotNull().ToArray();

            CallRuleExpression? Bound(CallRuleExpression candidate)
            {
                var values = arguments.Select((argument, index) => Assigned(argument, candidate.Method.ParameterTypes[index], scope)).WhereNotNull().ToArray();
                return values.Length == arguments.Length ? candidate with { Arguments = values } : null;
            }
        }

        private CallRuleExpression Linq(InvocationExpressionSyntax call, RuleExpression source, RulesTypeReference element, Scope scope)
        {
            var access = Access(call);
            var name = access.Name.Identifier.ValueText;
            var arguments = Arguments(call);
            var sequence = RulesOperationCatalog.Sequences.FirstOrDefault(candidate => candidate.Name == name) ?? throw Unsupported(call, "Unsupported sequence method: " + name);
            if (sequence.Argument == SequenceArgument.Fold)
                return Fold(call, source, element, scope);

            RequireCount(call, sequence.Argument switch
            {
                SequenceArgument.None => 0,
                SequenceArgument.OptionalLambda => Math.Min(arguments.Length, 1),
                _ => 1
            });

            RulesTypeReference[] typeArguments = sequence.Result != SequenceResult.TypeArgument ? []
                : access.Name is GenericNameSyntax { TypeArgumentList.Arguments: [var cast] } ? [RuleType(cast)]
                : throw Unsupported(call, "Cast requires one type argument.");

            RuleExpression[] values = arguments.Length == 0 ? [] : [sequence.Argument switch
            {
                SequenceArgument.Lambda or SequenceArgument.OptionalLambda => LinqLambda(arguments[0], scope, element),
                SequenceArgument.Element => Unwrapped(arguments[0], element, scope),
                SequenceArgument.Index => Unwrapped(arguments[0], Integer, scope),
                _ => Expression(arguments[0], scope)
            }];

            var selected = values is [LambdaRuleExpression lambda] ? lambda.Body.ResultType : element;
            var resultType = sequence.Result switch
            {
                SequenceResult.Boolean => Boolean,
                SequenceResult.Int32 => Integer,
                SequenceResult.Element => element,
                SequenceResult.Value => selected,
                SequenceResult.Average when selected is { Type: RulesType.Int32 or RulesType.Int64, Collection: null } => new(RulesType.Double, selected.IsNullable),
                SequenceResult.Average => selected,
                SequenceResult.Projection => Sequence(selected, call),
                SequenceResult.TypeArgument => Sequence(typeArguments[0], call),
                SequenceResult.List => Sequence(element, call, CollectionType.List),
                _ => Sequence(element, call)
            };
            return new(resultType ?? throw Unsupported(call, "The sequence result type could not be resolved."), new(RulesType.Enumerable, name, RuleDispatch.Sequence, [], typeArguments), source, values);
        }

        private CallRuleExpression Fold(InvocationExpressionSyntax call, RuleExpression source, RulesTypeReference element, Scope scope)
        {
            var arguments = Arguments(call);
            if (arguments.Length is < 1 or > 3)
                throw Unsupported(call, "Invalid Aggregate overload.");

            var seed = arguments.Length == 1 ? null : Expression(arguments[0], scope);
            var accumulator = seed == null ? element : seed.ResultType ?? throw Unsupported(call, "The Aggregate seed has no type.");
            var reducer = LinqLambda(arguments[seed == null ? 0 : 1], scope, accumulator, element);
            var result = arguments.Length == 3 ? LinqLambda(arguments[2], scope, accumulator) : null;
            var type = result == null ? accumulator : result.Body.ResultType ?? throw Unsupported(call, "The Aggregate result has no type.");
            RuleExpression?[] values = [seed, reducer, result];
            return new(type, new(RulesType.Enumerable, nameof(Enumerable.Aggregate), RuleDispatch.Sequence, [], []), source, values.WhereNotNull().ToArray());
        }

        private LambdaRuleExpression LinqLambda(ExpressionSyntax syntax, Scope scope, params RulesTypeReference[] types)
        {
            var lambda = Lambda(syntax);
            var names = Parameters(lambda).Select(parameter => parameter.Identifier.ValueText).ToArray();
            if (names.Length != types.Length || lambda.Body is not ExpressionSyntax body)
                throw Unsupported(lambda, "The sequence lambda does not have the expected parameters.");

            var nested = scope.Copy();
            var parameters = names.Select((name, index) => new RuleParameter(name, types[index])).ToArray();
            foreach (var parameter in parameters)
                BindLocal(nested, parameter.Name, parameter.Type, lambda);

            return new(parameters, Expression(body, nested));
        }

        private static void BindLocal(Scope scope, string name, RulesTypeReference type, SyntaxNode node)
        {
            if (scope.Aliases.ContainsKey(name) || scope.Dependencies.ContainsKey(name))
                throw Unsupported(node, "A lambda parameter shadows an existing binding.");

            scope.Aliases.Add(name, new(name, type));
        }

        private ReferenceRuleExpression? Reference(ExpressionSyntax syntax, Scope scope)
        {
            var segments = new Stack<string>();
            while (Unwrap(syntax) is MemberAccessExpressionSyntax member)
            {
                segments.Push(member.Name.Identifier.ValueText);
                syntax = member.Expression;
            }

            if (Unwrap(syntax) is not IdentifierNameSyntax root || !scope.Aliases.TryGetValue(root.Identifier.ValueText, out var binding))
                return null;

            var type = binding.Type;
            foreach (var segment in segments)
            {
                var field = _model.IsObject(type) ? _model.Fields(type).SingleOrDefault(candidate => candidate.Name == segment) : null;
                if (field == null || _model.Reference(field) is not { } fieldType)
                    return null;

                type = fieldType;
            }

            return new(type, binding.Name, segments.ToArray());
        }

        private static RulesTypeReference? Element(RulesTypeReference? type) => type?.Collection == null ? null : type.Element;

        private static RulesType? Owner(RulesTypeReference? type) => type?.Collection == null ? type?.Type : null;

        private IEnumerable<RuleMember> Members(RulesTypeReference? type) => type == null ? [] : _model.Members(type);

        private static RulesTypeReference Sequence(RulesTypeReference? element, SyntaxNode node, CollectionType collection = CollectionType.Generic)
            => element is { Collection: null } ? element.In(collection) : throw Unsupported(node, "A collection of this element type is not supported.");

        private static RulesTypeReference? Common(RulesTypeReference? left, RulesTypeReference? right)
        {
            if (left == null)
                return right == null ? null : right with { IsNullable = true };
            if (right == null)
                return left with { IsNullable = true };

            var nullable = left.IsNullable || right.IsNullable;
            if (left.IsSame(right))
                return left with { IsNullable = nullable };
            if (RulesTypeConversions.CanWiden(left, right))
                return right with { IsNullable = nullable };

            return RulesTypeConversions.CanWiden(right, left) ? left with { IsNullable = nullable } : null;
        }
    }
}
