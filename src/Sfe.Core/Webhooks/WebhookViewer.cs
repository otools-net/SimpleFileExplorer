using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.RightSets;

namespace Otools.Net.Sfe.Core.Webhooks;

/// <summary>
/// What the account that made a webhook sees now, so that its messages tell nothing more: paths only where it may
/// browse, tasks' summaries only when it sees the tasks. Nothing for a webhook whose account is gone.
/// </summary>
public sealed class WebhookViewer
{
    private readonly EffectiveAccess? _access;

    /// <summary>A viewer seeing what <paramref name="access"/> allows; nothing at all when null.</summary>
    public WebhookViewer(EffectiveAccess? access) => _access = access;

    /// <summary>The account may see the tasks' history (their summaries, the connections' names).</summary>
    public bool SeesTasks => _access?.Has(Rights.ViewTasks) == true;

    /// <summary>The account may browse where <paramref name="path"/> is (and where it really is).</summary>
    public bool Sees(WebhookPath path)
    {
        if (_access is null || !_access.Has(Rights.Browse))
            return false;
        if (_access.FolderPolicy.IsUnrestricted)
            return true;
        var at = _access.At(path.Relative);
        if (path.Real is { } real)
            at = at.And(_access.At(real));
        return at.Has(Rights.Browse);
    }
}
