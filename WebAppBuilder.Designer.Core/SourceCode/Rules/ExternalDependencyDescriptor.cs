namespace WebAppBuilder.Designer.Core.SourceCode.Rules
{
    public record ExternalParameterDescriptor(string Name, RulesTypeReference Type);

    public record ExternalMethodDescriptor(string Id, string Name, RulesTypeReference ReturnType, ExternalParameterDescriptor[] Parameters, bool IsAsync);

    public record ExternalDependencyDescriptor(string Name, ExternalMethodDescriptor[] Methods);
}
