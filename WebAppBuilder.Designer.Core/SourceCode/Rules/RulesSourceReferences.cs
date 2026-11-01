using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace WebAppBuilder.Designer.Core.SourceCode.Rules
{
    public static class RulesSourceReferences
    {
        public static string[] Referenced(IReadOnlyDictionary<string, string> sources, string generatedFile)
        {
            var compilation = RulesCompilation.Create(sources);
            return Properties(compilation, Tree(compilation, generatedFile)).Select(property => Key(property.Symbol)).Distinct().Order(StringComparer.Ordinal).ToArray();
        }

        public static string Rename(IReadOnlyDictionary<string, string> sources, string generatedFile, IReadOnlyDictionary<string, string> renames)
        {
            var compilation = RulesCompilation.Create(sources);
            var tree = Tree(compilation, generatedFile);
            var replacements = Properties(compilation, tree)
                .Where(property => renames.ContainsKey(Key(property.Symbol)))
                .ToDictionary(property => property.Identifier, property => SyntaxFactory.Identifier(property.Identifier.LeadingTrivia, RulesCSharpNames.Identifier(renames[Key(property.Symbol)]), property.Identifier.TrailingTrivia));

            return tree.GetRoot().ReplaceTokens(replacements.Keys, (original, _) => replacements[original]).ToFullString();
        }

        private static string Key(IPropertySymbol property) => property.ContainingType.Name + "." + property.Name;

        private static SyntaxTree Tree(CSharpCompilation compilation, string generatedFile)
            => compilation.SyntaxTrees.Single(candidate => string.Equals(candidate.FilePath, generatedFile, StringComparison.OrdinalIgnoreCase));

        private static IEnumerable<(SyntaxToken Identifier, IPropertySymbol Symbol)> Properties(CSharpCompilation compilation, SyntaxTree tree)
        {
            var model = compilation.GetSemanticModel(tree);
            foreach (var name in tree.GetRoot().DescendantNodes().OfType<SimpleNameSyntax>())
            {
                if (model.GetSymbolInfo(name).Symbol is IPropertySymbol property && property.ContainingType.Locations.Any(location => location.IsInSource))
                    yield return (name.Identifier, property);
            }
        }
    }
}
