namespace IESEnterprise.Api.Behaviours;

/// <summary>
/// Scoped nesting counter. A handler may dispatch further commands through MediatR (e.g. CreateQuote ->
/// GenerateDocumentNumber). Only the OUTERMOST command records provenance; nested ones would otherwise
/// write extra "Transaction" rows attributed to the AI for plumbing the user never asked for.
/// </summary>
public sealed class ProvenanceCommandScope
{
    public int Depth { get; private set; }
    public void Enter() => Depth++;
    public void Exit() => Depth--;
}
