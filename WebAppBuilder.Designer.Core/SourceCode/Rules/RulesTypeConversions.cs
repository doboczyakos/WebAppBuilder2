using System.Text.Json;
using System.Text.Json.Serialization;

namespace WebAppBuilder.Designer.Core.SourceCode.Rules
{
    public static class RulesTypeConversions
    {
        private static readonly Table Conversions = ReadTable();

        public static bool IsNumeric(RulesTypeReference type) => type.Collection == null && Conversions.Numeric.Contains(type.Type);

        public static bool IsInteger(RulesTypeReference type) => type.Collection == null && Conversions.Integer.Contains(type.Type);

        public static bool IsOrdered(RulesTypeReference type) => IsNumeric(type) || type.Collection == null && Conversions.Ordered.Contains(type.Type);

        public static bool CanWiden(RulesTypeReference from, RulesTypeReference to)
            => from.Collection == null && to.Collection == null && Conversions.Widening.TryGetValue(from.Type, out var targets) && targets.Contains(to.Type);

        public static RulesTypeReference? Numeric(RulesTypeReference left, RulesTypeReference right)
            => left.Collection == null && right.Collection == null && Conversions.BinaryNumeric.TryGetValue(left.Type + "|" + right.Type, out var result)
                ? new(result, left.IsNullable || right.IsNullable)
                : null;

        public static RulesTypeReference? Promote(RulesTypeReference operand)
            => operand.Collection == null && Conversions.Promotion.TryGetValue(operand.Type, out var result)
                ? new(result, operand.IsNullable)
                : null;

        public static RulesTypeReference? Binary(RuleBinaryOperator operation, RulesTypeReference left, RulesTypeReference right)
        {
            var nullable = left.IsNullable || right.IsNullable;
            if (operation is RuleBinaryOperator.BitAnd or RuleBinaryOperator.BitOr or RuleBinaryOperator.Xor)
            {
                if (left.Is(RulesType.Boolean) && right.Is(RulesType.Boolean))
                    return new(RulesType.Boolean, nullable);

                return IsInteger(left) && IsInteger(right) ? Numeric(left, right) : null;
            }

            if (IsNumeric(left) && IsNumeric(right))
                return Numeric(left, right);
            if (left.Collection != null || right.Collection != null)
                return null;

            var rule = Conversions.Arithmetic.TryGetValue(operation, out var rules)
                ? rules.FirstOrDefault(candidate => (candidate.Left == null || candidate.Left == left.Type) && (candidate.Right == null || candidate.Right == right.Type))
                : null;
            return rule == null ? null : new(rule.Result, nullable);
        }

        private static Table ReadTable()
        {
            using var stream = typeof(RulesTypeConversions).Assembly.GetManifestResourceStream("WebAppBuilder.Rules.TypeConversions.json")
                ?? throw new InvalidOperationException("The type conversion table is missing.");

            return JsonSerializer.Deserialize<Table>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true, Converters = { new JsonStringEnumConverter() } })
                ?? throw new InvalidOperationException("The type conversion table is invalid.");
        }

        private record Table(RulesType[] Numeric, RulesType[] Integer, RulesType[] Ordered, Dictionary<RulesType, RulesType[]> Widening, Dictionary<string, RulesType> BinaryNumeric, Dictionary<RulesType, RulesType> Promotion, Dictionary<RuleBinaryOperator, ArithmeticRule[]> Arithmetic);

        private record ArithmeticRule(RulesType? Left, RulesType? Right, RulesType Result);
    }
}
