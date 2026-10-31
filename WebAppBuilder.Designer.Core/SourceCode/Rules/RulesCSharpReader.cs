using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis;
using RuLeR;
using RuLeR.Definition.Builders;
using RuLeR.Definition.Enums;
using Rule = RuLeR.Definition.Builders.IRuleBuilder<object, object>;

namespace WebAppBuilder.Designer.Core.SourceCode.Rules
{
    public partial class RulesCSharpReader
    {
        public const string GeneratedTool = "WebAppBuilder Rules Designer";

        private static readonly Type[] GeneratedTypes = [typeof(LinqKit.Linq), typeof(CompareOperator), typeof(RuLeR.Definition.ErrorMessage)];

        private static IReadOnlyList<RulesOperationCatalog.Operation> Operations => RulesOperationCatalog.Operations;

        private readonly RulesModel _model;
        private readonly RulesResourceDescriptor _resources;
        private readonly string _rulesNamespace;
        private readonly Dictionary<string, RulesTypeReference> _types;
        private readonly ILookup<string, string> _known;

        public RulesCSharpReader(RulesModel metadata, RulesResourceDescriptor resources, string rulesNamespace)
        {
            _model = metadata;
            _resources = resources;
            _rulesNamespace = rulesNamespace;
            _types = RulesTypeCatalog.ClrTypes.ToDictionary(RulesTypeCatalog.FullName, type => new RulesTypeReference(type));
            foreach (var name in metadata.ObjectNames)
                _types[RulesCSharpNames.ModelTypeName(metadata.ModelNamespace, name)] = new(RulesType.Complex, Name: name);
            foreach (var name in metadata.EnumNames)
                _types[RulesCSharpNames.ModelTypeName(metadata.ModelNamespace, name)] = new(RulesType.Enum, Name: name);

            var names = _types.Keys.Concat(metadata.ExternalDependencies.Select(dependency => dependency.Name)).Append(resources.TypeId).Concat(GeneratedTypes.Select(RulesTypeCatalog.FullName));
            _known = names.Where(name => name.Contains('.')).Distinct().ToLookup(name => name.Split('.').Last());
        }

        public RulesProgram Read(string source)
        {
            var root = Parse(source.ReplaceLineEndings("\n"));
            var body = root.DescendantNodes().OfType<MethodDeclarationSyntax>().FirstOrDefault(method => method.Identifier.ValueText == "BuildGenerated")?.Body
                ?? throw new ArgumentException("The source is not a generated rules file.");
            var scope = new Scope(RulesProgram.ModelVariable, _model.ModelType, new() { [RulesProgram.ModelVariable] = new(RulesProgram.ModelVariable, _model.ModelType) }, new());
            var program = new RulesProgram(Statements(body, "rules", scope));
            var generated = Parse(new RulesCSharpGenerator(_model, _resources, _rulesNamespace).Generate(program));
            if (!generated.IsEquivalentTo(root) || !Directives(generated).SequenceEqual(Directives(root)))
                throw new ArgumentException("The file differs from what the rules generator writes. Keep hand-written code in another partial file.");

            return program;

            static CompilationUnitSyntax Parse(string text)
            {
                var tree = CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.CSharp12));
                var errors = tree.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToArray();
                return errors.Length == 0 ? tree.GetCompilationUnitRoot() : throw new ArgumentException(string.Join(Environment.NewLine, errors.Select(error => error.ToString())));
            }

            static IEnumerable<string> Directives(SyntaxNode node) => node.DescendantTrivia().Where(trivia => trivia.IsDirective).Select(trivia => trivia.ToString());
        }

        private RuleStatement[] Statements(CSharpSyntaxNode body, string builder, Scope scope)
        {
            var chains = body is BlockSyntax block ? block.Statements.Select(BuilderCall) : [(ExpressionSyntax)body];
            return chains.SelectMany(chain => Chain(chain, builder, scope)).ToArray();

            static ExpressionSyntax BuilderCall(StatementSyntax statement)
                => (statement as ExpressionStatementSyntax)?.Expression ?? throw Unsupported(statement, "Only native RuLeR builder calls are allowed.");
        }

        private List<RuleStatement> Chain(ExpressionSyntax expression, string builder, Scope scope)
        {
            var result = new List<RuleStatement>();
            foreach (var (call, name, arguments) in Calls(expression, builder))
            {
                RequireCount(call, name == nameof(RulesBuilderExtensions.Else) ? 1 : 2);
                if (name != nameof(RulesBuilderExtensions.Else))
                {
                    result.Add(name switch
                    {
                        nameof(RulesBuilderExtensions.Rule) => ReadRule(arguments, scope),
                        nameof(RulesBuilderExtensions.If) => ReadIf(arguments, scope),
                        nameof(RulesBuilderExtensions.ForEach) => ReadForEach(call, arguments, scope),
                        nameof(RulesBuilderExtensions.Error) => ReadError(arguments, scope),
                        _ => throw Unsupported(call, "Unsupported statement: " + name)
                    });
                }
                else if (result.LastOrDefault() is IfRuleStatement { Else.Length: 0 } conditional)
                {
                    var (callback, names) = Callback(arguments[0], 1);
                    result[^1] = conditional with { Else = Statements(callback.Body, names[0], scope) };
                }
                else
                {
                    throw Unsupported(call, "Else must follow an If.");
                }
            }

            return result;
        }

        private List<(InvocationExpressionSyntax Call, string Name, ExpressionSyntax[] Arguments)> Calls(ExpressionSyntax expression, string builder)
        {
            expression = Unwrap(expression);
            if (expression is IdentifierNameSyntax identifier)
                return identifier.Identifier.ValueText == builder ? [] : throw Unsupported(expression, "A statement must use its own scope's rules builder.");

            var call = Invocation(expression);
            var access = Access(call);
            var calls = Calls(access.Expression, builder);
            calls.Add((call, access.Name.Identifier.ValueText, Arguments(call)));
            return calls;
        }

        private (LambdaExpressionSyntax Lambda, string[] Names) Callback(ExpressionSyntax syntax, int count)
        {
            var callback = Lambda(syntax);
            var names = Parameters(callback).Select(parameter => parameter.Identifier.ValueText).ToArray();
            return names.Length == count ? (callback, names) : throw Unsupported(callback, "Invalid rule builder callback.");
        }

        private FieldRuleStatement ReadRule(ExpressionSyntax[] arguments, Scope scope)
        {
            var field = ReadFieldReference(arguments[0], scope);
            var (callback, names) = Callback(arguments[1], 1);
            var operations = Calls(callback.Body as ExpressionSyntax ?? throw Unsupported(callback, "Field operations must form a fluent call chain."), names[0])
                .Select(call => ReadFieldOperation(call.Call, call.Name, call.Arguments, scope, field.RequiredType));
            return new(field, operations.ToArray());
        }

        private IfRuleStatement ReadIf(ExpressionSyntax[] arguments, Scope scope)
        {
            var condition = ReadLambda(arguments[0], scope);
            var (callback, names) = Callback(arguments[1], 1);
            return new(condition, Statements(callback.Body, names[0], scope), []);
        }

        private ForEachRuleStatement ReadForEach(InvocationExpressionSyntax invocation, ExpressionSyntax[] arguments, Scope scope)
        {
            var collection = ReadFieldReference(arguments[0], scope);
            var (callback, names) = Callback(arguments[1], 2);
            var type = Element(collection.ResultType) ?? throw Unsupported(invocation, "The collection element type could not be resolved.");
            var item = ItemName(callback, type);
            var nested = scope.Copy(item, type);
            nested.Aliases[names[0]] = new(scope.Name, scope.Type);
            BindLocal(nested, item, type, callback);
            return new(item, collection, Statements(callback.Body, names[1], nested));
        }

        private ErrorRuleStatement ReadError(ExpressionSyntax[] arguments, Scope scope)
        {
            var message = Unwrap(arguments[0]) is LambdaExpressionSyntax ? ReadLambda(arguments[0], scope, true) : Expression(arguments[0], scope);
            var (callback, names) = Callback(arguments[1], 1);
            var fields = Calls(callback.Body as ExpressionSyntax ?? throw Unsupported(callback, "Invalid Error fields callback."), names[0])
                .Select(call => call.Name == nameof(IErrorFieldBuilder<object>.WithFields) && call.Arguments.Length == 1
                    ? ReadFieldReference(call.Arguments[0], scope)
                    : throw Unsupported(call.Call, "Expected one typed field selector per WithFields call."));
            return new(message, fields.ToArray());
        }

        private ReferenceRuleExpression ReadFieldReference(ExpressionSyntax syntax, Scope scope)
            => ReadLambda(syntax, scope) as ReferenceRuleExpression ?? throw Unsupported(syntax, "Expected a model field reference.");

        private RuleOperation ReadFieldOperation(InvocationExpressionSyntax call, string name, ExpressionSyntax[] arguments, Scope scope, RulesTypeReference field)
        {
            var dependencies = Access(call).Name is GenericNameSyntax generic ? generic.TypeArgumentList.Arguments.Select(RuleTypeName).ToArray() : [];

            return (name, arguments.Length) switch
            {
                (nameof(Rule.WithHidden) or nameof(Rule.WithReadonly) or nameof(Rule.WithEnabled) or nameof(Rule.WithRequired), 0) => new AccessRuleOperation(Enum.Parse<Access>(name[4..]), null),
                (nameof(Rule.WithRequired), 1) => new AccessRuleOperation(Enum.Parse<Access>(name[4..]), Message()),
                (nameof(RuleBuilderExtensions.WithMaxLength), 2) => new MaxLengthRuleOperation(Length(), Message()),
                (nameof(Rule.WithRegex), 2) => new RegexRuleOperation(Expression(arguments[0], scope), Message()),
                (nameof(Rule.WithCompareValidation), 3) => new CompareRuleOperation(Comparison(), Value(1), Message()),
                (nameof(Rule.WithMinValue), 2) => new MinRuleOperation(Value(0), Message()),
                (nameof(Rule.WithMaxValue), 2) => new MaxRuleOperation(Value(0), Message()),
                (nameof(Rule.WithRange), 3) => Range(),
                (nameof(Rule.WithValueToSet), 1) => new SetValueRuleOperation(Value(0)),
                (nameof(Rule.WithList), 1) => new ListRuleOperation(ReadLambda(arguments[0], scope, dependencies: dependencies)),
                _ => throw Unsupported(call, "Unsupported field operation: " + name)
            };

            ResourceRuleExpression? Message() => ReadMessage(arguments[^1], scope);

            RuleExpression Value(int index) => ReadLambda(arguments[index], scope, dependencies: dependencies, target: field);

            uint Length() => Unwrap(arguments[0]) is LiteralExpressionSyntax { Token.Value: uint length } ? length : throw Unsupported(call, "Expected a UInt32 maximum length.");

            CompareOperator Comparison() => Unwrap(arguments[0]) is MemberAccessExpressionSyntax member && Enum.TryParse<CompareOperator>(member.Name.Identifier.ValueText, out var comparison)
                ? comparison
                : throw Unsupported(call, "Unknown comparison operator.");

            RangeRuleOperation Range()
            {
                var count = Parameters(Lambda(arguments[0])).Length;
                var minimum = ReadLambda(arguments[0], scope, dependencies: dependencies.Take(count).ToArray(), target: field);
                var maximum = ReadLambda(arguments[1], scope, dependencies: dependencies.Skip(count).ToArray(), target: field);
                return new(minimum, maximum, Message());
            }
        }

        private RuleExpression ReadLambda(ExpressionSyntax syntax, Scope scope, bool errorMessage = false, string[]? dependencies = null, RulesTypeReference? target = null)
        {
            var lambda = Lambda(syntax);
            var nested = scope.Copy();
            var parameters = Parameters(lambda);
            for (var index = 0; index < parameters.Length; index++)
            {
                var parameter = parameters[index];
                var type = parameter.Type == null ? dependencies?.ElementAtOrDefault(index) : RuleTypeName(parameter.Type);
                if (type == null || parameter.Type != null && FindType(parameter.Type)?.IsSame(scope.Type) == true)
                    nested.Aliases[parameter.Identifier.ValueText] = new(scope.Name, scope.Type);
                else if (_model.ExternalDependencies.Any(dependency => dependency.Name == type))
                    nested.Dependencies[parameter.Identifier.ValueText] = type;
                else
                    throw Unsupported(parameter, "The parameter is neither the current model nor an available dependency.");
            }

            var expression = Unwrap(lambda.Body as ExpressionSyntax ?? throw Unsupported(lambda, "Rule expressions must have an expression body."));
            if (errorMessage && expression is CastExpressionSyntax cast && RuleTypeName(cast.Type) == RulesTypeCatalog.FullName(typeof(RuLeR.Definition.ErrorMessage)))
                expression = cast.Expression;

            return target == null ? Expression(expression, nested) : Unwrapped(expression, target, nested);
        }

        private static ExpressionSyntax Unwrap(ExpressionSyntax expression) => expression is ParenthesizedExpressionSyntax parenthesized ? Unwrap(parenthesized.Expression) : expression;

        private static InvocationExpressionSyntax Invocation(ExpressionSyntax syntax) => Unwrap(syntax) as InvocationExpressionSyntax ?? throw Unsupported(syntax, "Expected a method call.");

        private static MemberAccessExpressionSyntax Access(InvocationExpressionSyntax call) => call.Expression as MemberAccessExpressionSyntax ?? throw Unsupported(call, "Expected a qualified method call.");

        private static ExpressionSyntax[] Arguments(InvocationExpressionSyntax call) => call.ArgumentList.Arguments.Select(argument => argument.Expression).ToArray();

        private static LambdaExpressionSyntax Lambda(ExpressionSyntax syntax) => Unwrap(syntax) as LambdaExpressionSyntax ?? throw Unsupported(syntax, "Expected a lambda.");

        private static ParameterSyntax[] Parameters(LambdaExpressionSyntax lambda)
            => lambda is ParenthesizedLambdaExpressionSyntax parenthesized ? parenthesized.ParameterList.Parameters.ToArray() : [((SimpleLambdaExpressionSyntax)lambda).Parameter];

        private static void RequireCount(InvocationExpressionSyntax call, int count)
        {
            if (call.ArgumentList.Arguments.Count != count)
                throw Unsupported(call, "Unexpected argument count.");
        }

        private ResourceRuleExpression? ReadMessage(ExpressionSyntax expression, Scope scope)
        {
            if (Unwrap(expression).IsKind(SyntaxKind.NullLiteralExpression))
                return null;

            return Expression(expression, scope) as ResourceRuleExpression ?? throw Unsupported(expression, "Expected null or a resource.");
        }

        private string RuleTypeName(SyntaxNode type) => FullName(TypeName(type));

        private string FullName(string name)
        {
            var ids = _known[name].ToArray();
            var local = _model.ModelNamespace + "." + name;
            return name.Contains('.') ? name : _model.ModelNamespace.Length > 0 && ids.Contains(local) ? local : ids.Length == 1 ? ids[0] : name;
        }

        private RulesTypeReference RuleType(SyntaxNode syntax) => FindType(syntax) ?? throw Unsupported(syntax, "Unsupported type.");

        private RulesTypeReference? FindType(SyntaxNode syntax)
        {
            if (syntax is NullableTypeSyntax nullable)
                return FindType(nullable.ElementType) is { } type ? type with { IsNullable = true } : null;
            if (syntax is PredefinedTypeSyntax predefined)
                return RulesTypeCatalog.FindByKeyword(predefined.Keyword.ValueText) is { } keyword ? new(keyword) : null;
            if ((syntax as GenericNameSyntax ?? (syntax as QualifiedNameSyntax)?.Right) is not GenericNameSyntax { TypeArgumentList.Arguments: [var argument] })
                return _types.GetValueOrDefault(RuleTypeName(syntax));

            var name = TypeName(syntax).Split('<')[0];
            foreach (var collection in Enum.GetValues<CollectionType>())
            {
                var id = RulesTypeCatalog.FullName(collection);
                if ((id == name || id.EndsWith("." + name, StringComparison.Ordinal)) && FindType(argument) is { Collection: null } element)
                    return element.In(collection);
            }

            return null;
        }

        private string ItemName(LambdaExpressionSyntax callback, RulesTypeReference element)
        {
            return callback.Body
                .DescendantNodes(node => node is not LambdaExpressionSyntax nested || !IsForEachCallback(nested))
                .OfType<LambdaExpressionSyntax>()
                .Select(Name)
                .FirstOrDefault(name => name != null) ?? "item";

            string? Name(LambdaExpressionSyntax lambda)
            {
                if (lambda.Parent?.Parent?.Parent is not InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name: var method } } call)
                    return null;

                var parameters = Parameters(lambda);
                if (IsForEachCallback(lambda))
                    return parameters.Length == 2 ? parameters[0].Identifier.ValueText : null;

                var isOperation = method.Identifier.ValueText.StartsWith("With", StringComparison.Ordinal);
                var item = parameters.LastOrDefault();
                if (item == null || !isOperation && call.ArgumentList.Arguments[^1].Expression == lambda)
                    return null;

                var typeArguments = method is GenericNameSyntax generic ? generic.TypeArgumentList.Arguments.Count : 0;
                var isItem = item.Type == null ? parameters.Length == typeArguments + 1 : FindType(item.Type)?.IsSame(element) == true;
                return isItem ? item.Identifier.ValueText : null;
            }
        }

        private static bool IsForEachCallback(LambdaExpressionSyntax lambda)
            => lambda.Parent is ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } } list } argument
                && list.Arguments[^1] == argument && access.Name.Identifier.ValueText == nameof(RulesBuilderExtensions.ForEach);

        private static string TypeName(SyntaxNode type) => Regex.Replace(type.ToString().Replace("@", ""), @"\s+", "");

        private static string NumericText(string text) => text.TrimEnd('u', 'U', 'l', 'L', 'd', 'D', 'f', 'F', 'm', 'M');

        private static ArgumentException Unsupported(SyntaxNode node, string message)
        {
            var position = node.GetLocation().GetLineSpan().StartLinePosition;
            return new ArgumentException($"{message} (line {position.Line + 1}, column {position.Character + 1})");
        }

        private record Binding(string Name, RulesTypeReference Type);

        private record Scope(string Name, RulesTypeReference Type, Dictionary<string, Binding> Aliases, Dictionary<string, string> Dependencies)
        {
            public Scope Copy(string? name = null, RulesTypeReference? type = null) => new(name ?? Name, type ?? Type, new(Aliases), new(Dependencies));
        }
    }
}
