using System.Text.Json.Serialization;
using RuLeR;
using RuLeR.Definition.Enums;
using WebAppBuilder.Designer.Core.Extensions;

namespace WebAppBuilder.Designer.Core.SourceCode.Rules
{
    public record RulesProgram(RuleStatement[] Statements)
    {
        public const string ModelVariable = "model";

        public static RulesProgram Empty => new([]);

        public IEnumerable<RuleNode> Descendants() => Statements.SelectMany(statement => statement.Descendants());
    }

    public enum RulesType
    {
        Object,
        String,
        Boolean,
        Char,
        Byte,
        SByte,
        Int16,
        UInt16,
        Int32,
        UInt32,
        Int64,
        UInt64,
        Single,
        Double,
        Decimal,
        DateTime,
        DateTimeOffset,
        DateOnly,
        TimeOnly,
        TimeSpan,
        Guid,
        Math,
        Regex,
        Enumerable,
        RulerList,
        RulerListItem,
        RulerListItemBase,
        Complex,
        Enum
    }

    public enum CollectionType
    {
        Generic,
        List
    }

    public record RulesTypeReference(RulesType Type, bool IsNullable = false, CollectionType? Collection = null, bool IsElementNullable = false, string? Name = null)
    {
        [JsonIgnore]
        public RulesTypeReference Element => new(Type, IsElementNullable, Name: Name);

        public RulesTypeReference In(CollectionType collection) => new(Type, false, collection, IsNullable, Name);

        [JsonIgnore]
        public bool IsValueType => Collection == null && RulesTypeCatalog.IsValueType(Type);

        public bool Is(RulesType type) => Type == type && Collection == null;

        public bool IsSame(RulesTypeReference other) => this with { IsNullable = false } == other with { IsNullable = false };
    }

    public enum RuleBinaryOperator
    {
        Add,
        Subtract,
        Multiply,
        Divide,
        Modulo,
        And,
        Or,
        Equal,
        NotEqual,
        LessThan,
        LessThanOrEqual,
        GreaterThan,
        GreaterThanOrEqual,
        Coalesce,
        BitAnd,
        BitOr,
        Xor,
        ShiftLeft,
        ShiftRight
    }

    public enum RuleUnaryOperator
    {
        Not
    }

    public enum RuleDispatch
    {
        Static,
        Instance,
        Member,
        StaticMember,
        New,
        External,
        Sequence
    }

    public abstract record RuleNode
    {
        public IEnumerable<RuleNode> Descendants() => Children().SelectMany(child => child.Descendants()).Prepend(this);

        private IEnumerable<RuleNode> Children()
        {
            IEnumerable<RuleNode?> children = this switch
            {
                FieldRuleStatement rule => [rule.Field, .. rule.Operations],
                IfRuleStatement conditional => [conditional.Condition, .. conditional.Then, .. conditional.Else],
                ForEachRuleStatement iteration => [iteration.Collection, .. iteration.Body],
                ErrorRuleStatement error => [error.Message, .. error.Fields],
                RegexRuleOperation regex => [regex.Pattern, regex.Message],
                CompareRuleOperation comparison => [comparison.Value, comparison.Message],
                MinRuleOperation minimum => [minimum.Value, minimum.Message],
                MaxRuleOperation maximum => [maximum.Value, maximum.Message],
                RangeRuleOperation range => [range.Minimum, range.Maximum, range.Message],
                MessageRuleOperation operation => [operation.Message],
                ListRuleOperation list => [list.Value],
                SetValueRuleOperation value => [value.Value],
                BinaryRuleExpression binary => [binary.Left, binary.Right],
                UnaryRuleExpression unary => [unary.Operand],
                ConditionalRuleExpression conditional => [conditional.Condition, conditional.WhenTrue, conditional.WhenFalse],
                ConvertRuleExpression conversion => [conversion.Operand],
                MemberRuleExpression member => [member.Target],
                IndexRuleExpression index => [index.Target, index.Index],
                ArrayRuleExpression array => array.Items,
                ObjectRuleExpression creation => creation.Members.Select(member => member.Value),
                CallRuleExpression call => [call.Target, .. call.Arguments],
                LambdaRuleExpression lambda => [lambda.Body],
                _ => []
            };
            return children.WhereNotNull();
        }
    }

    [JsonPolymorphic(TypeDiscriminatorPropertyName = "statementType")]
    [JsonDerivedType(typeof(FieldRuleStatement), "fieldRule")]
    [JsonDerivedType(typeof(IfRuleStatement), "if")]
    [JsonDerivedType(typeof(ForEachRuleStatement), "forEach")]
    [JsonDerivedType(typeof(ErrorRuleStatement), "error")]
    public abstract record RuleStatement : RuleNode;

    public record FieldRuleStatement(RuleExpression Field, RuleOperation[] Operations) : RuleStatement;

    public record IfRuleStatement(RuleExpression Condition, RuleStatement[] Then, RuleStatement[] Else) : RuleStatement;

    public record ForEachRuleStatement(string Variable, RuleExpression Collection, RuleStatement[] Body) : RuleStatement;

    public record ErrorRuleStatement(RuleExpression Message, RuleExpression[] Fields) : RuleStatement;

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
    public abstract record RuleOperation : RuleNode;
    public abstract record MessageRuleOperation(RuleExpression? Message) : RuleOperation;

    public record AccessRuleOperation(Access Access, RuleExpression? Message = null) : MessageRuleOperation(Message);
    public record MaxLengthRuleOperation(uint Length, RuleExpression? Message = null) : MessageRuleOperation(Message);
    public record RegexRuleOperation(RuleExpression Pattern, RuleExpression? Message = null) : MessageRuleOperation(Message);
    public record CompareRuleOperation(CompareOperator Operator, RuleExpression Value, RuleExpression? Message = null) : MessageRuleOperation(Message);
    public record MinRuleOperation(RuleExpression Value, RuleExpression? Message = null) : MessageRuleOperation(Message);
    public record MaxRuleOperation(RuleExpression Value, RuleExpression? Message = null) : MessageRuleOperation(Message);
    public record RangeRuleOperation(RuleExpression Minimum, RuleExpression Maximum, RuleExpression? Message = null) : MessageRuleOperation(Message);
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
    [JsonDerivedType(typeof(ResourceRuleExpression), "resource")]
    public abstract record RuleExpression(RulesTypeReference? ResultType) : RuleNode
    {
        [JsonIgnore]
        public RulesTypeReference RequiredType => ResultType ?? throw new ArgumentException("The expression has no type.");
    }

    public record ConstantRuleExpression(RulesTypeReference? ResultType, string? Value) : RuleExpression(ResultType);

    public record EnumRuleExpression(RulesTypeReference ResultType, string Member) : RuleExpression(ResultType);

    public record ResourceRuleExpression(RulesTypeReference ResultType, string Key, string Text) : RuleExpression(ResultType);

    public record ReferenceRuleExpression(RulesTypeReference ResultType, string Variable, string[] Path) : RuleExpression(ResultType);

    public record BinaryRuleExpression(RulesTypeReference ResultType, RuleBinaryOperator Operator, RuleExpression Left, RuleExpression Right) : RuleExpression(ResultType);

    public record UnaryRuleExpression(RulesTypeReference ResultType, RuleUnaryOperator Operator, RuleExpression Operand) : RuleExpression(ResultType);

    public record ConditionalRuleExpression(RulesTypeReference ResultType, RuleExpression Condition, RuleExpression WhenTrue, RuleExpression WhenFalse) : RuleExpression(ResultType);

    public record ConvertRuleExpression(RulesTypeReference ResultType, RuleExpression Operand) : RuleExpression(ResultType);

    public record MemberRuleExpression(RulesTypeReference ResultType, RuleExpression Target, string Name) : RuleExpression(ResultType);

    public record IndexRuleExpression(RulesTypeReference ResultType, RuleExpression Target, RuleExpression Index) : RuleExpression(ResultType);

    public record ArrayRuleExpression(RulesTypeReference ResultType, RulesTypeReference ElementType, RuleExpression[] Items) : RuleExpression(ResultType);

    public record ObjectRuleExpression(RulesTypeReference ResultType, RuleMemberAssignment[] Members) : RuleExpression(ResultType);

    public record RuleMemberAssignment(string Name, RuleExpression Value);

    public record RuleMethodReference(RulesType? DeclaringType, string Name, RuleDispatch Dispatch, RulesTypeReference[] ParameterTypes, RulesTypeReference[] TypeArguments, string? Dependency = null);

    public record CallRuleExpression(RulesTypeReference ResultType, RuleMethodReference Method, RuleExpression? Target, RuleExpression[] Arguments) : RuleExpression(ResultType);

    public record RuleParameter(string Name, RulesTypeReference Type);

    public record LambdaRuleExpression(RuleParameter[] Parameters, RuleExpression Body) : RuleExpression((RulesTypeReference?)null);
}
