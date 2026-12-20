namespace Wizard.Protocol;

/// <summary>
/// The version of the protocol. Wizard and the engine compare it in <see cref="Methods.Initialize"/>.
/// </summary>
public static class ProtocolVersion
{
    /// <summary>
    /// The version that this assembly describes. A change that an older engine cannot read makes a new version.
    /// </summary>
    public const int Current = 1;
}
