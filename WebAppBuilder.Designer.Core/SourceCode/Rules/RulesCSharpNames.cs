using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis.CSharp;

namespace WebAppBuilder.Designer.Core.SourceCode.Rules
{
    internal class RulesCSharpNames(string modelNamespace, string rulesNamespace, IReadOnlySet<string> qualified)
    {
        private readonly HashSet<string> _usings = new();
        private readonly Dictionary<(string Name, int Arity), HashSet<string>> _seen = new();

        public IEnumerable<string> Usings => _usings.OrderBy(name => (name + ".").StartsWith(nameof(System) + ".", StringComparison.Ordinal) ? 0 : 1).ThenBy(name => name, StringComparer.Ordinal);

        public IEnumerable<string> Conflicts => _seen.Values.Where(ids => ids.Count > 1).SelectMany(ids => ids);

        public static void ValidateType(RulesTypeReference type)
        {
            ArgumentNullException.ThrowIfNull(type);
            if (!Enum.IsDefined(type.Type) || type.Collection is { } collection && !Enum.IsDefined(collection) || type.Type is RulesType.Math or RulesType.Regex or RulesType.Enumerable || type.Collection == null && type.IsElementNullable)
                throw new ArgumentException("Invalid type.");

            if (type.Type is RulesType.Complex or RulesType.Enum)
                Identifier(type.Name ?? throw new ArgumentException("The type requires a name."));
            else if (type.Name != null)
                throw new ArgumentException("Only a model type has a name.");
        }

        public static string Identifier(string name)
        {
            if (string.IsNullOrEmpty(name) || !Regex.IsMatch(name, @"^[_\p{L}][\p{L}\p{N}_]*$"))
                throw new ArgumentException("Invalid identifier: " + name);

            return SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None ? name : "@" + name;
        }

        public static string Namespace(string name) => string.Join(".", name.Split('.').Select(Identifier));

        public void Using(string name) => _usings.Add(name);

        public void Using(Type type) => Using(type.Namespace ?? string.Empty);

        public string Type(RulesTypeReference type)
        {
            var nullable = type.IsNullable ? "?" : string.Empty;
            if (type.Collection == null)
                return Type(type.Type, type.Name) + nullable;

            var element = Type(type.Type, type.Name) + (type.IsElementNullable ? "?" : string.Empty);
            return Name(RulesTypeCatalog.FullName(type.Collection.Value), 1) + "<" + element + ">" + nullable;
        }

        public string Type(RulesType type, string? name = null)
        {
            if (type is not (RulesType.Complex or RulesType.Enum))
                return RulesTypeCatalog.Keyword(type) ?? Name(RulesTypeCatalog.FullName(type));

            ArgumentException.ThrowIfNullOrEmpty(name);
            return Name(ModelTypeName(modelNamespace, name));
        }

        public static string ModelTypeName(string modelNamespace, string name) => modelNamespace.Length == 0 ? name : modelNamespace + "." + name;

        public static string StringLiteral(string value) => SyntaxFactory.Literal(value).ToFullString();

        public string Name(Type type) => Name(RulesTypeCatalog.FullName(type), type.GetGenericArguments().Length);

        public string Name(string id, int arity = 0)
        {
            var dot = id.LastIndexOf('.');
            if (dot < 0)
                return Identifier(id);

            var containingNamespace = id[..dot];
            var name = id[(dot + 1)..];
            if (!_seen.TryGetValue((name, arity), out var ids))
                _seen[(name, arity)] = ids = new HashSet<string>();
            ids.Add(id);

            if (qualified.Contains(id))
                return Namespace(containingNamespace) + "." + Identifier(name);
            if (containingNamespace != rulesNamespace && !rulesNamespace.StartsWith(containingNamespace + ".", StringComparison.Ordinal))
                _usings.Add(containingNamespace);

            return Identifier(name);
        }
    }
}
