using System.Diagnostics;
using System.Text.RegularExpressions;

namespace MicBridge.Setup.Core.Native;

internal sealed record ProcessResult(int ExitCode, string StdOut, string StdErr, bool TimedOut)
{
    public string Combined
    {
        get
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(StdOut))
                parts.Add(StdOut.Trim());
            if (!string.IsNullOrWhiteSpace(StdErr))
                parts.Add(StdErr.Trim());
            return string.Join(Environment.NewLine, parts);
        }
    }

    public bool MentionsReboot =>
        Regex.IsMatch(Combined, @"\breboot\b|\brestart\b|перезагруз", RegexOptions.IgnoreCase);
}

internal static class ProcessRunner
{
    public static ProcessResult Run(string fileName, IReadOnlyList<string> args, int timeoutMs = 90000)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            foreach (string arg in args)
                psi.ArgumentList.Add(arg);

            using var process = Process.Start(psi);
            if (process is null)
                return new ProcessResult(-1, string.Empty, "failed to start process", false);

            Task<string> outTask = process.StandardOutput.ReadToEndAsync();
            Task<string> errTask = process.StandardError.ReadToEndAsync();
            bool exited = process.WaitForExit(timeoutMs);
            if (!exited)
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                return new ProcessResult(-1, SafeResult(outTask), SafeResult(errTask), true);
            }

            process.WaitForExit();
            return new ProcessResult(process.ExitCode, SafeResult(outTask), SafeResult(errTask), false);
        }
        catch (Exception ex)
        {
            return new ProcessResult(-1, string.Empty, ex.Message, false);
        }
    }

    private static string SafeResult(Task<string> task)
    {
        try
        {
            return task.Wait(2000) ? task.Result : string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    public static string PnputilPath
    {
        get
        {
            string system = Environment.SystemDirectory;
            string candidate = Path.Combine(system, "pnputil.exe");
            return File.Exists(candidate) ? candidate : "pnputil.exe";
        }
    }
}
