using System.Diagnostics;

namespace Clarion;

/// <summary>
/// All diagnostic logging goes through here. The methods are marked [Conditional("PFP_DEVTOOLS")],
/// so in a normal (non-dev) build the compiler strips every call site entirely - including the
/// argument/string construction. A shipped release therefore contains no logging code at all,
/// not merely disabled logging. There is nothing an end-user can toggle to bring it back.
/// </summary>
public static class DevLog
{
    [Conditional("PFP_DEVTOOLS")]
    public static void Info(string message)
    {
#if PFP_DEVTOOLS
        // [Conditional] strips the call sites; this also empties the body, so even a direct
        // reflection call in a release build has nothing to run.
        if (Plugin.Instance.Config.VerboseLogging)
            Plugin.Log.Information(message);
#endif
    }
}
