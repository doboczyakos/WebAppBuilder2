using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using WebAppBuilder.ComponentModel;

namespace WebAppBuilder.Designer.Core.SourceCode.Rules
{
    public static class RulesCompilation
    {
        private static readonly Lazy<MetadataReference[]> References = new(() =>
        {
            var trusted = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))?.Split(Path.PathSeparator) ?? [typeof(object).Assembly.Location];
            return trusted.Append(typeof(ViewModel).Assembly.Location).Append(typeof(RuLeR.CustomRules<>).Assembly.Location)
                .Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(path => MetadataReference.CreateFromFile(path)).ToArray();
        });

        public static CSharpCompilation Create(IReadOnlyDictionary<string, string> sources) =>
            CSharpCompilation.Create("DesignerSource", sources.Select(source => CSharpSyntaxTree.ParseText(source.Value,
                new CSharpParseOptions(LanguageVersion.CSharp12), source.Key)).Append(CSharpSyntaxTree.ParseText(
                    "global using System; global using System.Collections.Generic; global using System.Linq; global using System.Threading.Tasks;")),
                References.Value, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
    }
}
