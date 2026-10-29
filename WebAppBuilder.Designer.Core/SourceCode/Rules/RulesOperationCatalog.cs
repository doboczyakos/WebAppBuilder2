using System.Text.Json;
using System.Text.Json.Serialization;

namespace WebAppBuilder.Designer.Core.SourceCode.Rules
{
    internal static class RulesOperationCatalog
    {
        public static IReadOnlyList<Operation> Operations { get; } = Read<Operation>("ExpressionOperations");
        public static IReadOnlyList<SequenceOperation> Sequences { get; } = Read<SequenceOperation>("SequenceOperations");

        private static readonly ILookup<(RulesType? Owner, string Name, RuleDispatch Kind), Operation> OperationsByMethod = Operations.ToLookup(operation => ((RulesType?)operation.Owner, operation.Name, operation.Kind));

        public static Operation? Find(RuleMethodReference method)
        {
            return OperationsByMethod[(method.DeclaringType, method.Name, method.Dispatch)]
                .SingleOrDefault(operation => operation.Parameters.Select(parameter => parameter.Type).SequenceEqual(method.ParameterTypes));
        }

        private static T[] Read<T>(string name)
        {
            using var stream = typeof(RulesOperationCatalog).Assembly.GetManifestResourceStream($"WebAppBuilder.Rules.{name}.json")
                ?? throw new InvalidOperationException("The operation catalogue is missing: " + name);

            return JsonSerializer.Deserialize<T[]>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true, Converters = { new JsonStringEnumConverter() } })
                ?? throw new InvalidOperationException("The operation catalogue is invalid: " + name);
        }

        internal record Operation(string Id, RulesType Owner, string Name, RuleDispatch Kind, OperationParameter[] Parameters, RulesTypeReference ResultType)
        {
            public RuleMethodReference Method => new(Owner, Name, Kind, Parameters.Select(parameter => parameter.Type).ToArray(), []);
        }

        internal record OperationParameter(string Name, RulesTypeReference Type);
    }

    internal record SequenceOperation(string Name, SequenceArgument Argument, SequenceResult Result);

    internal enum SequenceArgument { None, Lambda, OptionalLambda, Element, Index, Sequence, Fold }

    internal enum SequenceResult { Boolean, Int32, Element, Value, Average, Sequence, List, Projection, TypeArgument, Fold }
}
