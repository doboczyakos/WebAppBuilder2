using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using WebAppBuilder.Designer.Core.SourceCode.Rules;

namespace WebAppBuilder.Designer.Test
{
    [TestFixture]
    public class RulesTypeConversionsTests
    {
        private static readonly RulesType[] Numeric =
        [
            RulesType.SByte, RulesType.Byte, RulesType.Int16, RulesType.UInt16, RulesType.Int32, RulesType.UInt32,
            RulesType.Int64, RulesType.UInt64, RulesType.Single, RulesType.Double, RulesType.Decimal
        ];

        private static readonly SymbolDisplayFormat Format = SymbolDisplayFormat.FullyQualifiedFormat
            .WithGlobalNamespaceStyle(SymbolDisplayGlobalNamespaceStyle.Omitted)
            .RemoveMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.UseSpecialTypes);

        [TestCase(RuleBinaryOperator.Add, "+")]
        [TestCase(RuleBinaryOperator.Subtract, "-")]
        [TestCase(RuleBinaryOperator.Multiply, "*")]
        [TestCase(RuleBinaryOperator.Divide, "/")]
        [TestCase(RuleBinaryOperator.Modulo, "%")]
        [TestCase(RuleBinaryOperator.BitAnd, "&")]
        [TestCase(RuleBinaryOperator.BitOr, "|")]
        [TestCase(RuleBinaryOperator.Xor, "^")]
        public void GivenTwoNumericOperands_WhenTheBinaryResultIsLookedUp_ThenItShouldMatchTheCompiler(RuleBinaryOperator operation, string token)
        {
            var pairs = Numeric.SelectMany(left => Numeric.Select(right => (Left: left, Right: right))).ToArray();

            var compiled = Compile(pairs.Select(pair => $"{Value(pair.Left)} {token} {Value(pair.Right)}"));

            for (var index = 0; index < pairs.Length; index++)
            {
                var result = RulesTypeConversions.Binary(operation, new(pairs[index].Left), new(pairs[index].Right))?.Type;
                result.Should().Be(compiled[index], "{0} {1} {2} is typed by the compiler that way", pairs[index].Left, token, pairs[index].Right);
            }
        }

        [Test]
        public void GivenAnOperand_WhenThePromotionIsLookedUp_ThenItShouldMatchTheCompiler()
        {
            var operands = Numeric.Append(RulesType.TimeSpan).ToArray();

            var compiled = Compile(operands.Select(operand => $"+{Value(operand)}"));

            for (var index = 0; index < operands.Length; index++)
            {
                var result = RulesTypeConversions.Promote(new(operands[index]))?.Type;
                result.Should().Be(compiled[index], "+{0} is typed by the compiler that way", operands[index]);
            }
        }

        [Test]
        public void GivenTwoNumericTypes_WhenWideningIsLookedUp_ThenItShouldMatchTheImplicitConversionsOfTheCompiler()
        {
            var pairs = Numeric.SelectMany(from => Numeric.Where(to => to != from).Select(to => (From: from, To: to))).ToArray();

            var compiled = Compile(pairs.Select(pair => Value(pair.From)), pairs.Select(pair => $"global::{RulesTypeCatalog.FullName(pair.To)}"));

            for (var index = 0; index < pairs.Length; index++)
                RulesTypeConversions.CanWiden(new(pairs[index].From), new(pairs[index].To)).Should().Be(compiled[index] != null, "{0} converts implicitly to {1} only if the compiler accepts it", pairs[index].From, pairs[index].To);
        }

        private static string Value(RulesType type)
        {
            return $"V<global::{RulesTypeCatalog.FullName(type)}>()";
        }

        private static RulesType?[] Compile(IEnumerable<string> expressions, IEnumerable<string>? declaredTypes = null)
        {
            var values = expressions.ToArray();
            var types = declaredTypes?.ToArray();
            var statements = values.Select((expression, index) => $"{(types == null ? "var" : types[index])} v{index} = {expression};");
            var source = "class C { static T V<T>() => default!; void M() { " + string.Join(" ", statements) + " } }";
            var compilation = RulesCompilation.Create(new Dictionary<string, string> { ["Conversions.cs"] = source });
            var tree = compilation.SyntaxTrees.Single(syntaxTree => syntaxTree.FilePath == "Conversions.cs");
            var model = compilation.GetSemanticModel(tree);
            var errors = compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToArray();
            return tree.GetRoot().DescendantNodes().OfType<VariableDeclaratorSyntax>()
                .Select(declarator => errors.Any(error => declarator.Span.IntersectsWith(error.Location.SourceSpan))
                    ? null
                    : RulesTypeCatalog.FindByFullName(model.GetTypeInfo(declarator.Initializer!.Value).Type!.ToDisplayString(Format)))
                .ToArray();
        }
    }
}
