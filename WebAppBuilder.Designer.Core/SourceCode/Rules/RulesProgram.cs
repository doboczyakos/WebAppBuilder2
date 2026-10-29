using System.Text.Json.Serialization;

namespace WebAppBuilder.Designer.Core.SourceCode.Rules
{
    public record RulesProgram(RuleStatement[] Statements)
    {
        public static RulesProgram Empty => new([]);
    }

    public record RulesTypeReference(string TypeId, bool IsNullable = false);

    [JsonPolymorphic(TypeDiscriminatorPropertyName = "statementType")]
    [JsonDerivedType(typeof(FieldRuleStatement), "fieldRule")]
    [JsonDerivedType(typeof(IfRuleStatement), "if")]
    [JsonDerivedType(typeof(ForEachRuleStatement), "forEach")]
    [JsonDerivedType(typeof(ErrorRuleStatement), "error")]
    public abstract record RuleStatement;

    public record FieldRuleStatement(
        RuleExpression Field,
        RuleOperation[] Operations) : RuleStatement;

    public record IfRuleStatement(
        RuleExpression Condition,
        RuleStatement[] Then,
        RuleStatement[] Else) : RuleStatement;

    public record ForEachRuleStatement(
        string Variable,
        RuleExpression Collection,
        RuleStatement[] Body) : RuleStatement;

    public record ErrorRuleStatement(
        RuleExpression Message,
        RuleExpression[] Fields) : RuleStatement;

    [JsonPolymorphic(TypeDiscriminatorPropertyName = "ruleType")]
    [JsonDerivedType(typeof(AccessRuleOperation), "access")]
    [JsonDerivedType(typeof(MaxLengthRuleOperation), "maxLength")]
    [JsonDerivedType(typeof(RegexRuleOperation), "regex")]
    [JsonDerivedType(typeof(CompareRuleOperation), "compare")]
    [JsonDerivedType(typeof(MinRuleOperation), "min")]
    [JsonDerivedType(typeof(MaxRuleOperation), "max")]
    [JsonDerivedType(typeof(RangeRuleOperation), "range")]
    [JsonDerivedType(typeof(ListRuleOperation), "list")]
    [JsonDerivedType(typeof(SetValueRuleOperation), "setValue")]
    public abstract record RuleOperation;

    public record AccessRuleOperation(string Access) : RuleOperation;
    public record MaxLengthRuleOperation(uint Length) : RuleOperation;
    public record RegexRuleOperation(RuleExpression Pattern) : RuleOperation;
    public record CompareRuleOperation(string Operator, RuleExpression Value) : RuleOperation;
    public record MinRuleOperation(RuleExpression Value) : RuleOperation;
    public record MaxRuleOperation(RuleExpression Value) : RuleOperation;
    public record RangeRuleOperation(RuleExpression Minimum, RuleExpression Maximum) : RuleOperation;
    public record ListRuleOperation(RuleExpression Value) : RuleOperation;
    public record SetValueRuleOperation(RuleExpression Value) : RuleOperation;

    [JsonPolymorphic(TypeDiscriminatorPropertyName = "expressionType")]
    [JsonDerivedType(typeof(ConstantRuleExpression), "constant")]
    [JsonDerivedType(typeof(EnumRuleExpression), "enum")]
    [JsonDerivedType(typeof(ReferenceRuleExpression), "reference")]
    [JsonDerivedType(typeof(BinaryRuleExpression), "binary")]
    [JsonDerivedType(typeof(UnaryRuleExpression), "unary")]
    [JsonDerivedType(typeof(ConditionalRuleExpression), "conditional")]
    [JsonDerivedType(typeof(ConvertRuleExpression), "convert")]
    [JsonDerivedType(typeof(MemberRuleExpression), "member")]
    [JsonDerivedType(typeof(IndexRuleExpression), "index")]
    [JsonDerivedType(typeof(ArrayRuleExpression), "array")]
    [JsonDerivedType(typeof(ObjectRuleExpression), "object")]
    [JsonDerivedType(typeof(CallRuleExpression), "call")]
    [JsonDerivedType(typeof(LambdaRuleExpression), "lambda")]
    public abstract record RuleExpression(RulesTypeReference Type);

    public record ConstantRuleExpression(
        RulesTypeReference Type,
        string? Value) : RuleExpression(Type);

    public record EnumRuleExpression(
        RulesTypeReference Type,
        string Member) : RuleExpression(Type);

    public record ReferenceRuleExpression(
        RulesTypeReference Type,
        string Variable,
        string[] Path) : RuleExpression(Type);

    public record BinaryRuleExpression(
        RulesTypeReference Type,
        string Operator,
        RuleExpression Left,
        RuleExpression Right) : RuleExpression(Type);

    public record UnaryRuleExpression(
        RulesTypeReference Type,
        string Operator,
        RuleExpression Operand) : RuleExpression(Type);

    public record ConditionalRuleExpression(
        RulesTypeReference Type,
        RuleExpression Condition,
        RuleExpression WhenTrue,
        RuleExpression WhenFalse) : RuleExpression(Type);

    public record ConvertRuleExpression(
        RulesTypeReference Type,
        RuleExpression Operand) : RuleExpression(Type);

    public record MemberRuleExpression(
        RulesTypeReference Type,
        RuleExpression Target,
        string Name) : RuleExpression(Type);

    public record IndexRuleExpression(
        RulesTypeReference Type,
        RuleExpression Target,
        RuleExpression Index) : RuleExpression(Type);

    public record ArrayRuleExpression(
        RulesTypeReference Type,
        RulesTypeReference ElementType,
        RuleExpression[] Items) : RuleExpression(Type);

    public record ObjectRuleExpression(
        RulesTypeReference Type,
        RuleMemberAssignment[] Members) : RuleExpression(Type);

    public record RuleMemberAssignment(string Name, RuleExpression Value);

    public record RuleMethodReference(
        string DeclaringType,
        string Name,
        string Dispatch,
        RulesTypeReference[] ParameterTypes,
        RulesTypeReference[] TypeArguments);

    public record CallRuleExpression(
        RulesTypeReference Type,
        RuleMethodReference Method,
        RuleExpression? Target,
        RuleExpression[] Arguments) : RuleExpression(Type);

    public record RuleParameter(string Name, RulesTypeReference Type);

    public record LambdaRuleExpression(
        RulesTypeReference Type,
        RuleParameter[] Parameters,
        RuleExpression Body) : RuleExpression(Type);
}
