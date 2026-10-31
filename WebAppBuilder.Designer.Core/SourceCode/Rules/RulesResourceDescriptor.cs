namespace WebAppBuilder.Designer.Core.SourceCode.Rules
{
    public record RulesResourceEntry(string Key, string Text);

    public record RulesResourceDescriptor(string TypeId, RulesResourceEntry[] Entries);
}
