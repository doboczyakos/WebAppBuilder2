using System.Globalization;
using Microsoft.CodeAnalysis;
using static WebAppBuilder.Designer.Core.SourceCode.Rules.RulesCSharpNames;

namespace WebAppBuilder.Designer.Core.SourceCode.Rules
{
    public static class RulesSourceValidation
    {
        public static void Validate(string source, RulesResourceDescriptor resources, string generatedFile, IReadOnlyDictionary<string, string> modelSources)
        {
            var sources = WithResources(modelSources, resources);
            sources[generatedFile] = source;
            var errors = RulesCompilation.Create(sources).GetDiagnostics()
                .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                .Where(error => !error.Location.IsInSource || string.Equals(error.Location.SourceTree?.FilePath, generatedFile, StringComparison.OrdinalIgnoreCase))
                .Select(error => error.Id + ": " + error.GetMessage(CultureInfo.InvariantCulture))
                .ToArray();
            if (errors.Length > 0)
                throw new ArgumentException("Generated C# does not compile against the model and RuLeR API:" + Environment.NewLine + string.Join(Environment.NewLine, errors));
        }

        public static Dictionary<string, string> WithResources(IReadOnlyDictionary<string, string> sources, RulesResourceDescriptor resources)
        {
            var result = sources.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
            result[resources.TypeId + ".g.cs"] = ResourceClass(resources);
            return result;

            static string ResourceClass(RulesResourceDescriptor resources)
            {
                var dot = resources.TypeId.LastIndexOf('.');
                var members = resources.Entries.Select(entry => $"        public static string {Identifier(entry.Key)} => string.Empty;");
                var body = $"    public class {Identifier(resources.TypeId[(dot + 1)..])}\n    {{\n{string.Join("\n", members)}\n    }}\n";
                return dot < 0 ? body : $"namespace {Namespace(resources.TypeId[..dot])}\n{{\n{body}}}\n";
            }
        }
    }
}
