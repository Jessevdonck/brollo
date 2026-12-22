namespace Brollo.Descriptions;

internal sealed record ModelDetails(IReadOnlyList<string>? Capabilities)
{
    public bool CanSee => Has("vision");

    public bool CanThink => Has("thinking");

    private bool Has(string capability) => Capabilities?.Contains(capability) == true;
}
