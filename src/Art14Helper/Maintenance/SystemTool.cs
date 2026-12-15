using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Art14Helper;

/// <summary>Runs a Windows console tool from System32 (pnputil, schtasks) without a window.</summary>
internal static partial class SystemTool
{
    /// <summary>The tool's exit code and everything it printed (output and errors).</summary>
    internal readonly record struct Outcome(int ExitCode, string Output)
    {
        /// <summary>The last few non-empty lines: enough to explain a failure in a message.</summary>
        internal string Tail(int lines = 3)
            => string.Join(' ', Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).TakeLast(lines));
    }

    internal static Outcome Run(string tool, params string[] arguments)
    {
        // No shell (the .NET default), no console window, both output pipes captured.
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, tool)) { CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        arguments.ToList().ForEach(start.ArgumentList.Add);

        using var process = Process.Start(start) ?? throw Shown(m => new InvalidOperationException(m), N("{0} didn't start."), tool);
        // Both pipes are drained at once: a tool that fills one while the other is being
        // read would wait forever (pnputil's export prints a line per driver). Read as bytes:
        // these tools write in the console code page (866 on Russian Windows), not UTF-8.
        var output = ReadAllAsync(process.StandardOutput.BaseStream);
        var errors = ReadAllAsync(process.StandardError.BaseStream);
        process.WaitForExit();
        var outcome = new Outcome(process.ExitCode, (ConsoleText(output.Result) + ConsoleText(errors.Result)).Trim());
        Log.Info($"{tool} {string.Join(' ', arguments)} → {outcome.ExitCode}");
        return outcome;
    }

    private static async Task<byte[]> ReadAllAsync(Stream stream)
    {
        using var bytes = new MemoryStream();
        await stream.CopyToAsync(bytes).ConfigureAwait(false);
        return bytes.ToArray();
    }

    /// <summary>Console tool output in the system's console (OEM) code page, as Windows' own console shows it.</summary>
    internal static unsafe string ConsoleText(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty)
            return "";
        fixed (byte* source = bytes)
        {
            var length = MultiByteToWideChar(OemCodePage, 0, source, bytes.Length, null, 0);
            if (length <= 0)
                return System.Text.Encoding.Latin1.GetString(bytes);
            var text = new char[length];
            fixed (char* target = text)
                length = MultiByteToWideChar(OemCodePage, 0, source, bytes.Length, target, length);
            return new string(text, 0, Math.Max(length, 0));
        }
    }

    private const uint OemCodePage = 1;   // CP_OEMCP

    [LibraryImport(Libraries.Kernel32)]
    private static unsafe partial int MultiByteToWideChar(uint codePage, uint flags, byte* source, int sourceLength, char* target, int targetLength);
}
