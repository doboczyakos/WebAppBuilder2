namespace WebAppBuilder.Designer.Core.SourceCode.Rules
{
    public record RulesDocument(
        ViewModelDescriptorForRules ViewModel,
        ExternalDependencyDescriptor[] ExternalDependencies,
        ComplexModelDescriptorForRules[] RuntimeTypes,
        RulesProgram Program,
        string Revision,
        bool HasCustomRules);

    public record SaveRulesRequest(
        int ProjectId,
        string Name,
        RulesProgram Program,
        string ExpectedRevision);

    public record SaveRulesResult(string Revision, string CommitId, bool Pushed, string? Warning);

    public class RulesSourceConflictException(string message) : Exception(message);
}
