namespace Art14Helper;

/// <summary>
/// The Windows Firewall rule that lets a phone on the same network reach the transfer
/// page: inbound TCP for this exe only. Added when the transfer first opens (the app runs
/// with admin rights), removed on uninstall. Any network type, since a laptop on a
/// phone's hotspot usually sits on a "public" network; the transfer itself answers only
/// while its window is open and only to the secret link.
/// </summary>
internal static class TransferFirewall
{
    internal const string RuleName = "Art14 Helper phone transfer";

    /// <summary>Adds the rule unless it's there; false when it couldn't be checked or added.</summary>
    internal static bool Ensure()
    {
        if (!Privileged.IsElevated || Environment.ProcessPath is not { } exe)
            return false;
        try
        {
            if (SystemTool.Run("netsh.exe", "advfirewall", "firewall", "show", "rule", "name=" + RuleName).ExitCode == 0)
                return true;
            var added = SystemTool.Run("netsh.exe", "advfirewall", "firewall", "add", "rule", "name=" + RuleName, "dir=in", "action=allow",
                "program=" + exe, "protocol=TCP", "profile=any", "enable=yes");
            if (added.ExitCode != 0)
                Log.Error($"Phone transfer: firewall rule not added: {added.Tail()}");
            return added.ExitCode == 0;
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            Log.Error("Phone transfer: firewall rule not checked", exception);
            return false;
        }
    }

    /// <summary>Uninstall: removes the rule (nothing happens when there is none).</summary>
    internal static void Remove()
    {
        try
        {
            SystemTool.Run("netsh.exe", "advfirewall", "firewall", "delete", "rule", "name=" + RuleName);
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            Log.Error("Phone transfer: firewall rule not removed", exception);
        }
    }
}
