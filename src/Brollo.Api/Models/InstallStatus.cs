namespace Brollo.Api.Models;

// Done and Total are in bytes.
public sealed record InstallStatus(bool Running, long Done, long Total, string? Error)
{
    public static readonly InstallStatus Idle = new(false, 0, 0, null);
}
