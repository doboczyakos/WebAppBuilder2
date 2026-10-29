using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using WebAppBuilder.Designer.Core.Extensions;

namespace WebAppBuilder.Designer.Core.SourceCode.Rules
{
    public static class ExternalDependencyReader
    {
        private static readonly SymbolDisplayFormat TypeFormat = new(typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces);

        public static ExternalDependencyDescriptor[] Read(IReadOnlyDictionary<string, string> sources, string rulesFolder)
        {
            var compilation = RulesCompilation.Create(sources);
            var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rulesFolder)) + Path.DirectorySeparatorChar;
            return compilation.SyntaxTrees.Where(IsInRulesFolder).SelectMany(GetDeclaredInterfaces).Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)
                .Select(MapDependency).OrderBy(dependency => dependency.Name, StringComparer.Ordinal).ToArray();

            bool IsInRulesFolder(SyntaxTree tree) => tree.FilePath.Length != 0 && Path.GetFullPath(tree.FilePath).StartsWith(folder, StringComparison.OrdinalIgnoreCase);

            IEnumerable<INamedTypeSymbol> GetDeclaredInterfaces(SyntaxTree tree)
            {
                var semanticModel = compilation.GetSemanticModel(tree);
                return tree.GetRoot().DescendantNodes().OfType<InterfaceDeclarationSyntax>().Select(declaration => semanticModel.GetDeclaredSymbol(declaration)).OfType<INamedTypeSymbol>();
            }

            static ExternalDependencyDescriptor MapDependency(INamedTypeSymbol dependency)
            {
                var methods = dependency.AllInterfaces.Prepend(dependency).SelectMany(type => type.GetMembers()).OfType<IMethodSymbol>().Where(IsSupported)
                    .Select(TryMapMethod).WhereNotNull();
                return new(GetFullName(dependency), methods.DistinctBy(method => method.Id).OrderBy(method => method.Id, StringComparer.Ordinal).ToArray());

                static bool IsSupported(IMethodSymbol method) => method.MethodKind == MethodKind.Ordinary && !method.IsStatic && !method.IsGenericMethod && !method.ReturnsVoid
                    && method.DeclaredAccessibility == Accessibility.Public && method.Parameters.All(parameter => parameter.RefKind == RefKind.None && !parameter.IsParams);
            }

            static ExternalMethodDescriptor? TryMapMethod(IMethodSymbol method)
            {
                var taskResultType = TryGetTaskResultType(method.ReturnType);
                var returnType = TryMapType(taskResultType ?? method.ReturnType);
                var parameters = method.Parameters.Select(TryMapParameter).WhereNotNull().ToArray();
                if (returnType == null || parameters.Length != method.Parameters.Length)
                    return null;

                return new(method.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat), method.Name, returnType, parameters, taskResultType != null);

                static ITypeSymbol? TryGetTaskResultType(ITypeSymbol type) => type is INamedTypeSymbol { IsGenericType: true } namedType && namedType.OriginalDefinition.MetadataName == typeof(Task<>).Name
                    && namedType.ContainingNamespace.ToDisplayString() == typeof(Task<>).Namespace ? namedType.TypeArguments[0] : null;

                static ExternalParameterDescriptor? TryMapParameter(IParameterSymbol parameter) => TryMapType(parameter.Type, true) is { } type ? new(parameter.Name, type) : null;
            }

            static RulesTypeReference? TryMapType(ITypeSymbol type, bool isParameter = false)
            {
                var isNullable = IsNullable(type, out var underlyingType);
                if (TryGetElementType(underlyingType, isParameter, out var collectionType) is not { } elementType)
                    return RulesTypeCatalog.FindByFullName(GetFullName(underlyingType)) is { } rulesType ? new(rulesType, isNullable) : null;

                var isElementNullable = IsNullable(elementType, out var underlyingElementType);
                return RulesTypeCatalog.FindByFullName(GetFullName(underlyingElementType)) is { } elementRulesType ? new(elementRulesType, isNullable, collectionType, isElementNullable) : null;

                static bool IsNullable(ITypeSymbol type, out ITypeSymbol underlyingType)
                {
                    if (type is INamedTypeSymbol namedType && namedType.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
                    {
                        underlyingType = namedType.TypeArguments[0];
                        return true;
                    }

                    underlyingType = type;
                    return type.NullableAnnotation == NullableAnnotation.Annotated || type.IsReferenceType && type.NullableAnnotation == NullableAnnotation.None;
                }

                static ITypeSymbol? TryGetElementType(ITypeSymbol type, bool isParameter, out CollectionType collectionType)
                {
                    if (type is INamedTypeSymbol { IsGenericType: true } namedType && GetFullName(namedType) == RulesTypeCatalog.FullName(CollectionType.List))
                    {
                        collectionType = CollectionType.List;
                        return namedType.TypeArguments[0];
                    }

                    collectionType = CollectionType.Generic;
                    if (isParameter)
                        return type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T } enumerableType ? enumerableType.TypeArguments[0] : null;

                    return type.AllInterfaces.Prepend(type).OfType<INamedTypeSymbol>().FirstOrDefault(candidateType => candidateType.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_ICollection_T)?.TypeArguments[0];
                }
            }

            static string GetFullName(ITypeSymbol type) => type.ToDisplayString(TypeFormat);
        }
    }
}
