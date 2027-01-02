using System.Diagnostics;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     A drive letter that names a folder (the Windows <c>subst</c> command), so that a test can put a file on another volume
///     than the working directory or the base folder of a scope without a second disk. The drive is removed when the object
///     is disposed.
/// </summary>
/// <remarks>
///     A file system path only ever decides as a path here: the tests use the drive as the second volume, and nothing
///     compares path text to decide access. The letter is chosen under a process-wide lock, so tests that run in parallel
///     do not take the same one. This file is linked into the tool tests as well.
/// </remarks>
internal sealed class SubstDrive : IDisposable
{
    /// <summary>
    ///     Serializes choosing a free letter and creating the drive, for tests that run in parallel.
    /// </summary>
    private static readonly Lock Gate = new();

    /// <summary>
    ///     The letter of the drive.
    /// </summary>
    private readonly char _letter;

    /// <summary>
    ///     Initializes a new instance of the <see cref="SubstDrive"/> class.
    /// </summary>
    /// <param name="letter">The letter of the drive that was created.</param>
    private SubstDrive(char letter) => _letter = letter;

    /// <summary>
    ///     Gets the root of the drive, such as <c>X:\</c>.
    /// </summary>
    public string Root => $"{_letter}:{Path.DirectorySeparatorChar}";

    /// <summary>
    ///     Creates a drive for a folder, or skips the test when the machine cannot: it is not Windows, <c>subst</c> is not
    ///     available, or no drive letter is free.
    /// </summary>
    /// <param name="folder">The full path of the existing folder that the drive names.</param>
    /// <returns>The drive; dispose it to remove it.</returns>
    public static SubstDrive CreateOrSkip(string folder)
    {
        if (!TryCreate(folder, out var drive, out var reason))
        {
            Assert.Skip(reason);
        }

        return drive!;
    }

    /// <summary>
    ///     Tries to create a drive for a folder.
    /// </summary>
    /// <param name="folder">The full path of the existing folder that the drive names.</param>
    /// <param name="drive">Receives the drive when it was created.</param>
    /// <param name="reason">Receives why the drive could not be created.</param>
    /// <returns><see langword="true"/> when the drive was created.</returns>
    public static bool TryCreate(string folder, out SubstDrive? drive, out string reason)
    {
        drive = null;
        if (!OperatingSystem.IsWindows())
        {
            reason = "Another volume is made with the Windows subst command; this machine is not Windows.";
            return false;
        }

        lock (Gate)
        {
            var taken = DriveInfo.GetDrives().Select(info => char.ToUpperInvariant(info.Name[0])).ToHashSet();
            var anyFree = false;
            for (var letter = 'Z'; letter >= 'D'; letter--)
            {
                if (taken.Contains(letter) || Directory.Exists($"{letter}:\\"))
                {
                    continue;
                }

                anyFree = true;
                if (RunSubst($"{letter}: \"{folder}\"", out var detail) && Directory.Exists($"{letter}:\\"))
                {
                    drive = new SubstDrive(letter);
                    reason = string.Empty;
                    return true;
                }

                // The command itself is not there, so no other letter will do better
                if (detail.Length == 0)
                {
                    reason = "The subst command is not available.";
                    return false;
                }
            }

            reason = anyFree ? "The subst command could not create a drive." : "No drive letter is free for the subst command.";
            return false;
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (Gate)
        {
            _ = RunSubst($"{_letter}: /d", out _);
        }
    }

    /// <summary>
    ///     Runs the subst command.
    /// </summary>
    /// <param name="arguments">The command line arguments.</param>
    /// <param name="detail">Receives the output of the command, or the empty string when the command did not start.</param>
    /// <returns><see langword="true"/> when the command ended with exit code 0.</returns>
    private static bool RunSubst(string arguments, out string detail)
    {
        detail = string.Empty;
        try
        {
            var startInfo = new ProcessStartInfo("subst.exe", arguments)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var process = Process.Start(startInfo);
            if (process is null)
            {
                return false;
            }

            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            process.WaitForExit();
            detail = (output.GetAwaiter().GetResult() + error.GetAwaiter().GetResult()).Trim();
            if (detail.Length == 0)
            {
                detail = $"exit code {process.ExitCode}";
            }

            return process.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }
}
