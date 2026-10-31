using System.CodeDom.Compiler;
using WebAppBuilder.Designer.Core.Extensions;
using static WebAppBuilder.Designer.Core.SourceCode.Rules.RulesCSharpNames;

namespace WebAppBuilder.Designer.Core.SourceCode.Rules
{
    public partial class RulesCSharpGenerator(RulesModel model, RulesResourceDescriptor resources, string rulesNamespace)
    {
        private RulesCSharpNames _names = new(model.ModelNamespace, rulesNamespace, new HashSet<string>());

        public string Generate(RulesProgram program)
        {
            RulesProgramValidation.Validate(program);
            var userNames = UserNames(program);
            var body = Class(program, userNames, new HashSet<string>());
            var conflicts = _names.Conflicts.ToHashSet();
            if (conflicts.Count > 0)
                body = Class(program, userNames, conflicts);

            var header = "#nullable enable annotations\n#nullable disable warnings\n" + string.Concat(_names.Usings.Select(name => $"using {Namespace(name)};\n")) + "\n";
            return rulesNamespace.Length == 0 ? header + body : $"{header}namespace {Namespace(rulesNamespace)}\n{{\n{body}}}\n";
        }

        private string Class(RulesProgram program, IReadOnlySet<string> userNames, IReadOnlySet<string> qualified)
        {
            _names = new RulesCSharpNames(model.ModelNamespace, rulesNamespace, qualified);
            var level = rulesNamespace.Length > 0 ? 1 : 0;
            var indent = Indent(level);
            var className = Identifier((model.ModelType.Name + "Rules").Split('.').Last());
            var attribute = _names.Name(RulesTypeCatalog.FullName(typeof(GeneratedCodeAttribute))[..^nameof(Attribute).Length]);
            var baseType = $"{_names.Name(typeof(RuLeR.CustomRules<>))}<{_names.Type(model.ModelType)}>";
            var builderType = $"{_names.Name(typeof(RuLeR.IRulesBuilder<>))}<{_names.Type(model.ModelType)}>";
            var scope = Scope.Root(model.ModelType, userNames);
            var statements = string.Concat(program.Statements.Select(statement => $"{indent}        rules{Statement(statement, scope, level + 2)};\n"));

            return $"{indent}[{attribute}({StringLiteral(RulesCSharpReader.GeneratedTool)}, \"1\")]\n" +
                $"{indent}public partial class {className} : {baseType}\n" +
                $"{indent}{{\n" +
                $"{indent}    public override void Build({builderType} rules)\n" +
                $"{indent}    {{\n" +
                $"{indent}        BuildGenerated(rules);\n" +
                $"{indent}        BuildCustom(rules);\n" +
                $"{indent}    }}\n\n" +
                $"{indent}    partial void BuildCustom({builderType} rules);\n\n" +
                $"{indent}    private static void BuildGenerated({builderType} rules)\n" +
                $"{indent}    {{\n" +
                statements +
                $"{indent}    }}\n" +
                $"{indent}}}\n";
        }

        private string Statement(RuleStatement statement, Scope scope, int level)
        {
            return statement switch
            {
                FieldRuleStatement rule => FieldRule(rule),
                IfRuleStatement conditional => If(conditional),
                ForEachRuleStatement iteration => ForEach(iteration),
                ErrorRuleStatement error => Error(error),
                _ => throw new ArgumentException("Unsupported rule statement.")
            };

            string FieldRule(FieldRuleStatement rule)
            {
                var field = RequireReference(rule.Field);
                if (field.Variable != scope.Name)
                    throw new ArgumentException("RULE targets must belong to the current rule scope.");

                var builder = scope.Fresh("rb");
                return $".Rule({Selector(field, scope)}, {builder} => {Operations(rule.Operations, builder, scope.Enter(builder), field.RequiredType)})";
            }

            string If(IfRuleStatement conditional)
            {
                var condition = RuleLambda(conditional.Condition, scope, LambdaMode.Model, 3);
                var builder = scope.Fresh("b");
                var text = $".If({condition.Text}, {builder} => {Chain(conditional.Then, builder, scope.Enter(builder), level)})";
                return conditional.Else.Length == 0 ? text : $"{text}\n{Indent(level)}.Else({builder} => {Chain(conditional.Else, builder, scope.Enter(builder), level)})";
            }

            string ForEach(ForEachRuleStatement iteration)
            {
                var collection = RequireReference(iteration.Collection);
                var type = ResolveReference(collection, scope);
                if (type.Collection != CollectionType.List)
                    throw new ArgumentException("RuLeR 2.0.1 exposes FOREACH for List<T> only.");

                var builder = scope.Fresh("fb");
                var nested = scope.Enter(scope.Model, builder).Nested(iteration.Variable, type.Element);
                return $".ForEach({Selector(collection, scope)}, ({Identifier(scope.Model)}, {builder}) => {Chain(iteration.Body, builder, nested, level)})";
            }

            string Error(ErrorRuleStatement error)
            {
                var message = error.Message is ConstantRuleExpression { ResultType: { Type: RulesType.String, Collection: null } } or ResourceRuleExpression
                    ? ErrorMessage(error.Message, scope)
                    : RuleLambda(error.Message, scope, LambdaMode.Capture, 1, true).Text;
                var builder = scope.Fresh("f");
                var nested = scope.Enter(builder);
                var fields = string.Concat(error.Fields.Select(field => $".WithFields({Selector(RequireReference(field), nested)})"));
                return $".Error({message}, {builder} => {builder}{fields})";
            }
        }

        private string Chain(RuleStatement[] statements, string builder, Scope scope, int level)
            => statements.Length == 0 ? "{ }" : builder + string.Concat(statements.Select(statement => "\n" + Indent(level + 1) + Statement(statement, scope, level + 1)));

        private string ErrorMessage(RuleExpression message, Scope scope)
            => message is ResourceRuleExpression ? $"{_names.Name(typeof(LinqKit.Linq))}.{nameof(LinqKit.Linq.Func)}(() => {Expression(message, scope)})" : Expression(message, scope);

        private string Selector(ReferenceRuleExpression field, Scope scope)
            => field.Variable == scope.Name ? $"{Identifier(scope.Model)} => {Expression(field, scope.Enter(scope.Model))}" : $"() => {Expression(field, scope)}";

        private string Operations(RuleOperation[] operations, string builder, Scope scope, RulesTypeReference field)
        {
            return builder + string.Concat(operations.Select(operation => operation switch
            {
                AccessRuleOperation { Message: null } access => $".With{access.Access}()",
                AccessRuleOperation access => $".WithRequired({Message(access.Message)})",
                MaxLengthRuleOperation maximum => $".WithMaxLength({maximum.Length}U, {Message(maximum.Message)})",
                RegexRuleOperation regex => Regex(regex),
                CompareRuleOperation comparison => Compare(comparison),
                SetValueRuleOperation value => SetValue(value),
                MinRuleOperation minimum => Minimum(minimum),
                MaxRuleOperation maximum => Maximum(maximum),
                RangeRuleOperation range => Range(range),
                ListRuleOperation list => List(list),
                _ => throw new ArgumentException("Unsupported field operation.")
            }));

            string Regex(RegexRuleOperation regex)
            {
                if (UsesVariable(regex.Pattern, scope.Name))
                    throw new ArgumentException("WithRegex takes a string, not a current-model lambda.");

                return $".WithRegex({Expression(regex.Pattern, scope)}, {Message(regex.Message)})";
            }

            string Compare(CompareRuleOperation comparison)
            {
                var value = RuleLambda(comparison.Value, scope, LambdaMode.Optional, 3, untyped: true, target: field);
                return $".WithCompareValidation{Generic(value)}({_names.Name(typeof(RuLeR.CompareOperator))}.{comparison.Operator}, {value.Text}, {Message(comparison.Message)})";
            }

            string SetValue(SetValueRuleOperation value)
            {
                var lambda = RuleLambda(value.Value, scope, LambdaMode.Optional, 3, untyped: true, target: field);
                return $".WithValueToSet{Generic(lambda)}({lambda.Text})";
            }

            string Minimum(MinRuleOperation minimum)
            {
                var mode = Dependencies(minimum.Value).Length <= 1 ? LambdaMode.Optional : LambdaMode.Capture;
                var value = RuleLambda(minimum.Value, scope, mode, 3, untyped: true, target: field);
                return $".WithMinValue{Generic(value)}({value.Text}, {Message(minimum.Message)})";
            }

            string Maximum(MaxRuleOperation maximum)
            {
                var value = RuleLambda(maximum.Value, scope, LambdaMode.Capture, 3, untyped: true, target: field);
                return $".WithMaxValue{Generic(value)}({value.Text}, {Message(maximum.Message)})";
            }

            string Range(RangeRuleOperation range)
            {
                var minimum = RuleLambda(range.Minimum, scope, LambdaMode.Capture, 1, untyped: true, target: field);
                var mode = Dependencies(range.Minimum).Length == 0 && Dependencies(range.Maximum).Length == 1 ? LambdaMode.Optional : LambdaMode.Capture;
                var maximum = RuleLambda(range.Maximum, scope, mode, 1, untyped: true, target: field);
                return $".WithRange{Generic(minimum, maximum)}({minimum.Text}, {maximum.Text}, {Message(range.Message)})";
            }

            string List(ListRuleOperation list)
            {
                var value = RuleLambda(list.Value, scope, LambdaMode.Optional, 3, untyped: true);
                var lambda = list.Value.RequiredType.Is(RulesType.RulerList) ? value.Text : $"{value.Prefix} => new {_names.Type(RulesType.RulerList)} {{ Items = {Expression(list.Value, value.Scope)} }}";
                return $".WithList{Generic(value)}({lambda})";
            }

            string Message(RuleExpression? message) => message == null ? "null" : ErrorMessage(message, scope);
        }

        private string Generic(params LambdaResult[] lambdas)
        {
            var dependencies = lambdas.SelectMany(lambda => lambda.Dependencies).Select(dependency => _names.Name(dependency)).ToArray();
            return dependencies.Length == 0 ? string.Empty : "<" + string.Join(", ", dependencies) + ">";
        }

        private LambdaResult RuleLambda(RuleExpression expression, Scope scope, LambdaMode mode, int maximumDependencies, bool errorMessage = false, bool untyped = false, RulesTypeReference? target = null)
        {
            var dependencies = Dependencies(expression);
            var usesCurrentModel = UsesVariable(expression, scope.Name);
            if (dependencies.Length > maximumDependencies)
                throw new ArgumentException($"At most {maximumDependencies} dependencies are supported in this overload.");
            if (mode == LambdaMode.Capture && usesCurrentModel)
                throw new ArgumentException("No such overload for this MAX/RANGE/ERROR expression.");

            var includeCurrentModel = mode == LambdaMode.Model || mode == LambdaMode.Optional && (usesCurrentModel || dependencies.Length >= 2);
            var nested = includeCurrentModel ? scope.Enter(scope.Model) : scope;
            var mapping = new Dictionary<string, string>();
            var parameters = new List<string>();
            foreach (var dependency in dependencies)
            {
                var name = nested.Fresh(ParameterName(dependency));
                mapping[dependency] = name;
                parameters.Add(untyped ? Identifier(name) : _names.Name(dependency) + " " + Identifier(name));
                nested = nested.Enter(name);
            }
            if (includeCurrentModel)
                parameters.Add(dependencies.Length == 0 || untyped ? Identifier(scope.Model) : _names.Type(scope.Type) + " " + Identifier(scope.Model));

            nested = nested with { Dependencies = mapping };
            var prefix = parameters.Count == 1 && (dependencies.Length == 0 || untyped) ? parameters[0] : "(" + string.Join(", ", parameters) + ")";
            var (text, precedence) = target == null ? Emit(expression, nested) : Unwrapped(expression, target, nested);
            if (errorMessage)
                text = "(" + _names.Name(typeof(RuLeR.Definition.ErrorMessage)) + ")" + Wrap(text, precedence, Primary);

            return new(prefix + " => " + text, prefix, nested, dependencies);
        }

        private static string ParameterName(string typeId)
        {
            var name = typeId.Split('.').Last();
            if (name.Length > 1 && name[0] == 'I' && char.IsUpper(name[1]))
                name = name[1..];

            return char.ToLowerInvariant(name[0]) + name[1..];
        }

        private static string Indent(int level) => new(' ', level * 4);

        private string[] Dependencies(RuleExpression expression)
        {
            var calls = expression.Descendants().OfType<CallRuleExpression>().Where(call => call.Method.Dispatch == RuleDispatch.External).ToArray();
            foreach (var call in calls)
                ResolveExternalMethod(call);

            return calls.Select(call => call.Method.Dependency).WhereNotNull().Distinct().OrderBy(type => type, StringComparer.Ordinal).ToArray();
        }

        private static bool UsesVariable(RuleExpression expression, string variable)
            => expression.Descendants().OfType<ReferenceRuleExpression>().Any(reference => reference.Variable == variable);

        private static ReferenceRuleExpression RequireReference(RuleExpression expression)
            => expression as ReferenceRuleExpression ?? throw new ArgumentException("A model field reference is required.");

        private static HashSet<string> UserNames(RulesProgram program)
        {
            var nodes = program.Descendants().ToArray();
            var variables = nodes.OfType<ForEachRuleStatement>().Select(iteration => iteration.Variable);
            var parameters = nodes.OfType<LambdaRuleExpression>().SelectMany(lambda => lambda.Parameters).Select(parameter => parameter.Name);
            return variables.Concat(parameters).ToHashSet();
        }

        private record Scope(string Name, RulesTypeReference Type, Dictionary<string, RulesTypeReference> Variables, Dictionary<string, string> Emitted, Dictionary<string, string> Dependencies, HashSet<string> Enclosing, IReadOnlySet<string> UserNames)
        {
            public static Scope Root(RulesTypeReference type, IReadOnlySet<string> userNames)
            {
                var scope = new Scope(RulesProgram.ModelVariable, type, new() { [RulesProgram.ModelVariable] = type }, new(), new(), ["rules"], userNames);
                scope.Emitted[RulesProgram.ModelVariable] = scope.Fresh("m");
                return scope;
            }

            public string Model => Emitted[Name];

            public string Fresh(string name)
            {
                var candidate = name;
                for (var index = 1; Enclosing.Contains(candidate) || UserNames.Contains(candidate) || Emitted.ContainsValue(candidate); index++)
                    candidate = name + index;

                return candidate;
            }

            public Scope Enter(params string[] names) => this with { Enclosing = [.. Enclosing, .. names] };

            public Scope Bind(string name, RulesTypeReference type)
            {
                Identifier(name);
                if (Variables.ContainsKey(name) || Enclosing.Contains(name))
                    throw new ArgumentException("A local variable shadows an existing binding.");

                return this with { Variables = new(Variables) { [name] = type }, Emitted = new(Emitted) { [name] = name }, Enclosing = [.. Enclosing, name] };
            }

            public Scope Nested(string variable, RulesTypeReference type) => Bind(variable, type) with { Name = variable, Type = type };
        }

        private record LambdaResult(string Text, string Prefix, Scope Scope, string[] Dependencies);

        private enum LambdaMode { Model, Optional, Capture }
    }
}
